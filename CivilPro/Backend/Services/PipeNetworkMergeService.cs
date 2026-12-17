using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.Civil.ApplicationServices;
using Autodesk.Civil.DatabaseServices;
using CivilPro.Models;

namespace CivilPro.Services
{
    public sealed class PipeNetworkMergeService
    {
        public IList<PipeNetworkOption> Inspect(Document document)
        {
            var options = new List<PipeNetworkOption>();
            using (document.LockDocument())
            using (var tr = document.Database.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CivilDocument.GetCivilDocument(document.Database).GetPipeNetworkIds())
                {
                    var network = (Network)tr.GetObject(id, OpenMode.ForRead);
                    options.Add(new PipeNetworkOption { Id = id, Name = network.Name, Pipes = network.GetPipeIds().Count,
                        Structures = network.GetStructureIds().Count, ReadOnly = network.IsReferenceObject });
                }
            }
            return options.OrderBy(n => n.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        private static ObjectIdCollection Parts(Network network)
        {
            var ids = new ObjectIdCollection();
            foreach (ObjectId id in network.GetPipeIds()) ids.Add(id);
            foreach (ObjectId id in network.GetStructureIds()) ids.Add(id);
            return ids;
        }
        public void Merge(Document document, ObjectId targetId, IList<ObjectId> sourceIds, Action<string, int, int, TimeSpan> progress)
        {
            var watch = Stopwatch.StartNew();
            var sources = sourceIds.Distinct().ToList();
            if (sources.Count == 0 || sources.Contains(targetId)) throw new ArgumentException("Select at least one source distinct from the destination.");
            int moved = 0, total = 0;
            using (document.LockDocument())
            using (var tr = document.Database.TransactionManager.StartTransaction())
            {
                var target = (Network)tr.GetObject(targetId, OpenMode.ForWrite);
                if (target.IsReferenceObject) throw new InvalidOperationException("The destination is a read-only reference network.");
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var expectedTargetParts = new HashSet<ObjectId>(Parts(target).Cast<ObjectId>());
                foreach (ObjectId id in expectedTargetParts) names.Add(((Part)tr.GetObject(id, OpenMode.ForRead)).Name);
                var planned = new List<Tuple<Network, ObjectIdCollection>>();
                foreach (ObjectId id in sources)
                {
                    var source = (Network)tr.GetObject(id, OpenMode.ForWrite);
                    if (source.IsReferenceObject) throw new InvalidOperationException(source.Name + " is a read-only reference network.");
                    var parts = Parts(source);
                    foreach (ObjectId partId in parts)
                    {
                        var part = (Part)tr.GetObject(partId, OpenMode.ForRead);
                        if (part.IsReferenceObject) throw new InvalidOperationException("Referenced part cannot be moved: " + part.Name);
                        if (!names.Add(part.Name)) throw new InvalidOperationException("Duplicate part name: " + part.Name + ". Rename the conflicting parts before merging; no changes committed.");
                    }
                    total += parts.Count; planned.Add(Tuple.Create(source, parts));
                    foreach (ObjectId partId in parts) expectedTargetParts.Add(partId);
                }
                if (total == 0) throw new InvalidOperationException("The selected source networks are empty.");
                foreach (var plan in planned)
                {
                    progress("Moving " + plan.Item1.Name + " — native operation", moved, total, watch.Elapsed);
                    // Autodesk MoveParts transfers existing pipes AND structures together.
                    // The call is synchronous and cannot safely be interrupted. No
                    // worker-thread API access or DoEvents inside this transaction.
                    if (plan.Item2.Count > 0) plan.Item1.MoveParts(plan.Item2, targetId);
                    foreach (ObjectId id in plan.Item2)
                        if (((Part)tr.GetObject(id, OpenMode.ForRead)).NetworkId != targetId)
                            throw new InvalidOperationException("Autodesk did not move all selected parts; transaction aborted.");
                    moved += plan.Item2.Count;
                    progress("Transferred " + plan.Item1.Name, moved, total, watch.Elapsed);
                }
                // Network erasure can cascade to its children. Erase ONLY the
                // selected, now-empty source networks after every transfer passed.
                // Keep deletion in the SAME transaction so a failure aborts both
                // movement and deletion. Never erase the destination or parts.
                foreach (var plan in planned)
                {
                    var source = plan.Item1;
                    if (source.ObjectId == targetId || Parts(source).Count != 0)
                        throw new InvalidOperationException("A source still contains parts; no source network may be deleted.");
                    progress("Deleting merged source network: " + source.Name, moved, total, watch.Elapsed);
                    source.Erase();
                    if (!source.IsErased) throw new InvalidOperationException("Source network could not be erased; transaction aborted.");
                }
                // Check after erasure as well: no original destination part or
                // transferred pipe/structure may have been erased by a cascade.
                var actualTargetParts = new HashSet<ObjectId>(Parts(target).Cast<ObjectId>());
                if (target.IsErased || !expectedTargetParts.IsSubsetOf(actualTargetParts))
                    throw new InvalidOperationException("Destination parts did not survive source deletion; transaction aborted.");
                foreach (ObjectId id in expectedTargetParts)
                    if (id.IsErased || ((Part)tr.GetObject(id, OpenMode.ForRead)).NetworkId != targetId)
                        throw new InvalidOperationException("A destination part was erased or changed ownership; transaction aborted.");
                progress("Committing changes", moved, total, watch.Elapsed);
                tr.Commit();
                try { document.Editor.WriteMessage("\n[CivilPro] Merged {0} source network(s) into {1}; {2} parts moved; {0} merged source networks deleted. Elapsed {3:g}. Drawing updated, not saved.\n", sources.Count, target.Name, moved, watch.Elapsed); } catch { }
            }
            // Refresh failures after commit must not masquerade as rollback.
            try { document.Editor.Regen(); } catch { }
        }
    }
}
