using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using CivilPro.Models;

namespace CivilPro.Services
{
    // Capture before binding, without changing the external drawing or VISRETAIN.
    // Only newly local/converted layers may be updated; existing host layers are
    // never matched by a guessed $0$ prefix. Ambiguity aborts the outer transaction.
    internal sealed class XrefLayerVisibility
    {
        private sealed class Layer
        {
            public ObjectId Id;
            public string Name;
            public bool Dependent;
            public XrefLayerState State;
        }
        private sealed class Plan
        {
            public string QualifiedName;
            public ObjectId PreviousId;
            public XrefLayerState Source;
            public int Specificity;
        }
        private readonly Dictionary<ObjectId, Layer> before;
        private readonly Dictionary<string, Plan> plans = new Dictionary<string, Plan>(StringComparer.OrdinalIgnoreCase);
        public XrefLayerVisibility(Database database, ObjectIdCollection selected)
        {
            before = ReadLayers(database).ToDictionary(l => l.Id);
            var names = before.Values.ToDictionary(l => l.Name, StringComparer.OrdinalIgnoreCase);
            var graph = database.GetHostDwgXrefGraph(true);
            foreach (ObjectId referenceId in selected)
            {
                Database source = null;
                string prefix;
                using (var tr = database.TransactionManager.StartTransaction())
                    prefix = ((BlockTableRecord)tr.GetObject(referenceId, OpenMode.ForRead)).Name;
                for (int i = 0; i < graph.NumNodes; i++)
                {
                    var node = graph.GetXrefNode(i);
                    if (node != null && node.BlockTableRecordId == referenceId) { source = node.Database; break; }
                }
                if (source == null || ReferenceEquals(source, database)) throw new InvalidOperationException("Cannot read source layer visibility for XREF " + prefix + ". Reload the reference before binding.");
                foreach (var layer in ReadLayers(source))
                {
                    string qualified = prefix + "|" + layer.Name;
                    Layer previous;
                    Plan old;
                    if (plans.TryGetValue(qualified, out old) && old.Specificity > prefix.Length) continue;
                    plans[qualified] = new Plan { QualifiedName = qualified, Source = layer.State, Specificity = prefix.Length,
                        PreviousId = names.TryGetValue(qualified, out previous) ? previous.Id : ObjectId.Null };
                }
            }
        }
        public void Apply(Database database, Transaction transaction, XrefLayerMode mode, BindXrefResult result)
        {
            var layers = ReadLayers(database);
            foreach (var layer in layers.Where(l => !l.Dependent))
            {
                Layer original;
                if (before.TryGetValue(layer.Id, out original) && !original.Dependent)
                {
                    // Preserve the host's existing layer visibility, including
                    // any change the native bind might otherwise have made.
                    Set(transaction, layer, original.State, false, result);
                    continue;
                }
                var matches = plans.Values.Where(p => !p.PreviousId.IsNull && p.PreviousId == layer.Id && XrefLayerPolicy.MatchesBoundName(p.QualifiedName, layer.Name)).ToList();
                if (matches.Count == 0) matches = plans.Values.Where(p => XrefLayerPolicy.MatchesBoundName(p.QualifiedName, layer.Name)).ToList();
                if (matches.Count != 1) throw new InvalidOperationException("Cannot uniquely identify bound layer '" + layer.Name + "'. No bind/layer changes will be committed.");
                Set(transaction, layer, XrefLayerPolicy.Desired(mode, matches[0].Source), true, result);
            }
            result.LayerMode = mode;
        }
        private static void Set(Transaction tr, Layer layer, XrefLayerState desired, bool affected, BindXrefResult result)
        {
            var record = (LayerTableRecord)tr.GetObject(layer.Id, OpenMode.ForRead);
            bool changed = record.IsOff != desired.IsOff || record.IsFrozen != desired.IsFrozen;
            if (changed)
            {
                record.UpgradeOpen();
                // Freeze is global. Per-viewport visibility and entity-level
                // invisibility are outside these two layer-visibility modes.
                if (record.IsFrozen != desired.IsFrozen) record.IsFrozen = desired.IsFrozen;
                if (record.IsOff != desired.IsOff) record.IsOff = desired.IsOff;
            }
            if (record.IsOff != desired.IsOff || record.IsFrozen != desired.IsFrozen) throw new InvalidOperationException("Layer visibility verification failed: " + record.Name);
            if (affected) { result.LayersProcessed++; if (changed) result.LayerVisibilityChanges++; }
        }
        private static List<Layer> ReadLayers(Database db)
        {
            var result = new List<Layer>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var table = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                foreach (ObjectId id in table)
                {
                    var layer = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    result.Add(new Layer { Id = id, Name = layer.Name, Dependent = layer.IsDependent,
                        State = new XrefLayerState { IsOff = layer.IsOff, IsFrozen = layer.IsFrozen } });
                }
            }
            return result;
        }
    }
}
