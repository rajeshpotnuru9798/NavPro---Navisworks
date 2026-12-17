using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.Civil.ApplicationServices;
using Autodesk.Civil.DatabaseServices;
using CivilPro.Models;
using CadApplication = Autodesk.AutoCAD.ApplicationServices.Application;

namespace CivilPro.Services
{
    /// <summary>
    /// Native-assisted queue: NEVER reconstructs pressure parts or pipe runs.
    /// Users confirm source and destination in Autodesk's native dialogs for
    /// each source. Native commands own their transactions and undo operations.
    /// Completed merges remain on cancellation/failure; no batch rollback claim.
    /// </summary>
    public sealed class PressureNetworkMergeService : IDisposable
    {
        private sealed class PlannedSource
        {
            public PressureNetworkOption Network;
            public HashSet<ObjectId> Parts;
        }
        private readonly Document document;
        private readonly Queue<PlannedSource> queue = new Queue<PlannedSource>();
        private readonly Stopwatch watch = new Stopwatch();
        private PressureNetworkOption destination;
        private PlannedSource pending;
        private bool running, cancel, nativeStarted, nativeFinished, inIdle;
        private string nativeFailure;
        private TimeSpan queuedAt;
        public int Completed { get; private set; }
        public int Total { get; private set; }
        public event Action<string, int, int, TimeSpan, bool> Progress;
        public event Action<string> Finished;
        public PressureNetworkMergeService(Document document) { this.document = document; }

        public IList<PressureNetworkOption> Inspect()
        {
            var result = new List<PressureNetworkOption>();
            using (document.LockDocument())
            using (var tr = document.Database.TransactionManager.StartTransaction())
            {
                var civil = CivilDocument.GetCivilDocument(document.Database);
                foreach (ObjectId id in CivilDocumentPressurePipesExtension.GetPressurePipeNetworkIds(civil))
                {
                    var network = (PressurePipeNetwork)tr.GetObject(id, OpenMode.ForRead);
                    result.Add(new PressureNetworkOption { Id = id, Name = network.Name, Pipes = network.GetPipeIds().Count,
                        Fittings = network.GetFittingIds().Count, Appurtenances = network.GetAppurtenanceIds().Count,
                        HasPipeRuns = network.HasPipeRun, ReadOnly = network.IsReferenceObject });
                }
            }
            return result.OrderBy(n => n.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        private static HashSet<ObjectId> Parts(PressurePipeNetwork network)
        {
            return new HashSet<ObjectId>(network.GetPipeIds().Cast<ObjectId>().Concat(network.GetFittingIds().Cast<ObjectId>()).Concat(network.GetAppurtenanceIds().Cast<ObjectId>()));
        }
        public void Start(PressureNetworkOption target, IList<PressureNetworkOption> sources)
        {
            if (running) throw new InvalidOperationException("A pressure merge is already running.");
            if (sources.Count == 0 || sources.Any(s => s.Id == target.Id)) throw new ArgumentException("Choose a destination and at least one different source.");
            if (sources.Select(s => s.Id).Distinct().Count() != sources.Count) throw new ArgumentException("Duplicate source selections are not allowed.");
            queue.Clear();
            using (document.LockDocument())
            using (var tr = document.Database.TransactionManager.StartTransaction())
            {
                var targetNetwork = (PressurePipeNetwork)tr.GetObject(target.Id, OpenMode.ForRead);
                if (targetNetwork.IsReferenceObject) throw new InvalidOperationException("The destination is a read-only reference.");
                foreach (var source in sources)
                {
                    var network = (PressurePipeNetwork)tr.GetObject(source.Id, OpenMode.ForRead);
                    if (network.IsReferenceObject) throw new InvalidOperationException(source.Name + " is read-only.");
                    var parts = Parts(network);
                    if (parts.Count == 0) throw new InvalidOperationException(source.Name + " is empty. Select nonempty source networks.");
                    queue.Enqueue(new PlannedSource { Network = source, Parts = parts });
                }
            }
            destination = target; Total = queue.Count; Completed = 0;
            cancel = false; running = true; watch.Restart();
            document.CommandWillStart += CommandStarted;
            document.CommandEnded += CommandEnded;
            document.CommandCancelled += CommandCancelled;
            document.CommandFailed += CommandFailed;
            CadApplication.Idle += OnIdle;
            Report("Ready — Autodesk asks for source and destination for each selected network", false);
        }
        private static bool IsNative(string name) => !string.IsNullOrEmpty(name) &&
            !name.StartsWith("CIVILPRO_", StringComparison.OrdinalIgnoreCase) && name.EndsWith("MERGEPRESSURENETWORKS", StringComparison.OrdinalIgnoreCase);
        private void CommandStarted(object sender, CommandEventArgs e) { if (pending != null && IsNative(e.GlobalCommandName)) nativeStarted = true; }
        private void CommandEnded(object sender, CommandEventArgs e) { if (pending != null && IsNative(e.GlobalCommandName)) { nativeStarted = true; nativeFinished = true; } }
        private void CommandCancelled(object sender, CommandEventArgs e) { if (pending != null && IsNative(e.GlobalCommandName)) { nativeStarted = nativeFinished = true; nativeFailure = "Native merge cancelled. Earlier verified merges remain; inspect the drawing."; } }
        private void CommandFailed(object sender, CommandEventArgs e) { if (pending != null && IsNative(e.GlobalCommandName)) { nativeStarted = nativeFinished = true; nativeFailure = "Native merge failed. Earlier verified merges and any native changes remain; inspect the drawing."; } }
        private void OnIdle(object sender, EventArgs e)
        {
            if (!running || inIdle) return;
            inIdle = true;
            try
            {
                // No database APIs on worker threads, no DoEvents, and never
                // inspect while Autodesk is still in its native merge command.
                if (!string.IsNullOrEmpty(document.CommandInProgress)) return;
                if (pending != null)
                {
                    if (!nativeFinished)
                    {
                        if (!nativeStarted && watch.Elapsed - queuedAt > TimeSpan.FromSeconds(30))
                            Finish("Native merge command did not start. Queue stopped; inspect the command line and drawing.");
                        return;
                    }
                    if (nativeFailure != null) { Finish(nativeFailure); return; }
                    VerifyPending(); Completed++; pending = null;
                    Report("Verified " + Completed + " / " + Total + " merges", false);
                }
                if (cancel || queue.Count == 0) { Finish(cancel ? "Cancelled between operations; completed merges retained." : "Completed — selected pressure networks merged. Drawing not saved."); return; }
                if (CadApplication.DocumentManager.MdiActiveDocument != document) { Finish("Active drawing changed; queue stopped. Completed merges retained."); return; }
                pending = queue.Dequeue(); nativeStarted = nativeFinished = false; nativeFailure = null; queuedAt = watch.Elapsed;
                using (document.LockDocument())
                using (var tr = document.Database.TransactionManager.StartTransaction())
                {
                    var source = (PressurePipeNetwork)tr.GetObject(pending.Network.Id, OpenMode.ForRead);
                    var target = (PressurePipeNetwork)tr.GetObject(destination.Id, OpenMode.ForRead);
                    if (source.IsReferenceObject || target.IsReferenceObject || source.Name != pending.Network.Name || target.Name != destination.Name || !Parts(source).SetEquals(pending.Parts))
                        throw new InvalidOperationException("A selected network changed since planning; reopen the tool and select again.");
                }
                Report("In Autodesk dialogs select SOURCE: " + pending.Network.Name + " → DESTINATION: " + destination.Name, true);
                // Documented native command preserves its own pressure-network
                // and pipe-run semantics. No guessed name arguments or private APIs.
                document.SendStringToExecute("_.MergePressureNetworks ", true, false, false);
            }
            catch (System.Exception ex) { Finish("Stopped: " + ex.Message + " Native changes may already be committed; no automatic rollback was requested."); }
            finally { inIdle = false; }
        }
        private void VerifyPending()
        {
            using (document.LockDocument())
            using (var tr = document.Database.TransactionManager.StartTransaction())
            {
                var target = (PressurePipeNetwork)tr.GetObject(destination.Id, OpenMode.ForRead);
                var targetParts = Parts(target);
                if (!pending.Parts.IsSubsetOf(targetParts)) throw new InvalidOperationException("The requested source/destination pair was not verified. Check that you chose " + pending.Network.Name + " and " + destination.Name + ".");
                foreach (var id in pending.Parts)
                    if (((PressurePart)tr.GetObject(id, OpenMode.ForRead)).NetworkId != destination.Id)
                        throw new InvalidOperationException("A pressure part still reports a different network.");
                var networks = CivilDocumentPressurePipesExtension.GetPressurePipeNetworkIds(CivilDocument.GetCivilDocument(document.Database));
                if (networks.Cast<ObjectId>().Contains(pending.Network.Id) && !pending.Network.Id.IsErased)
                {
                    var source = (PressurePipeNetwork)tr.GetObject(pending.Network.Id, OpenMode.ForRead);
                    if (Parts(source).Count != 0) throw new InvalidOperationException("The selected source still contains parts.");
                }
            }
        }
        public void RequestCancel() { cancel = true; Report("Cancellation requested — finish or cancel the current Autodesk dialog first", pending != null); }
        private void Report(string stage, bool native)
        {
            Progress?.Invoke(stage, Completed, Total, watch.Elapsed, native);
            try { document.Editor.WriteMessage("\n[CivilPro] " + stage + "\n"); } catch { }
        }
        private void Finish(string message)
        {
            running = false; watch.Stop(); Detach();
            string summary = message + " Verified merges: " + Completed + "/" + Total + "; elapsed " + watch.Elapsed.ToString(@"hh\:mm\:ss") + ".";
            Report(summary, false); Finished?.Invoke(summary);
        }
        private void Detach()
        {
            CadApplication.Idle -= OnIdle;
            try { document.CommandWillStart -= CommandStarted; document.CommandEnded -= CommandEnded; document.CommandCancelled -= CommandCancelled; document.CommandFailed -= CommandFailed; } catch { }
        }
        public void Dispose() { Detach(); }
    }
}
