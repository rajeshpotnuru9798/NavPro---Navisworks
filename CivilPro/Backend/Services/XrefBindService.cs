using System;
using System.IO;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using CivilPro.Models;
using System.Collections.Generic;
namespace CivilPro.Services
{
    public sealed class XrefBindService
    {
        public IList<XrefCandidate> GetCandidates(Document document)
        {
            var result = new List<XrefCandidate>();
            using (document.LockDocument())
            {
                var graph = document.Database.GetHostDwgXrefGraph(true);
                var hostFile = document.Database.Filename;
                for (short i = 0; i < graph.NumNodes; i++)
                {
                    var node = graph.GetXrefNode(i); if (node == null || node.Database == null || string.IsNullOrEmpty(node.Database.Filename) || node.BlockTableRecordId.IsNull || !node.BlockTableRecordId.IsValid) continue;
                    if (!string.IsNullOrEmpty(hostFile) && NormalizePath(node.Database.Filename).Equals(NormalizePath(hostFile), StringComparison.OrdinalIgnoreCase)) continue;
                    using (var tr = document.Database.TransactionManager.StartTransaction())
                    {
                        var btr = (BlockTableRecord)tr.GetObject(node.BlockTableRecordId, OpenMode.ForRead);
                        result.Add(new XrefCandidate { BlockTableRecordId = node.BlockTableRecordId, Name = node.Name, Path = node.Database.Filename, Type = btr.IsFromOverlayReference ? "Overlay" : "Attached", Status = node.XrefStatus.ToString(), IsNested = node.IsNested });
                        tr.Commit();
                    }
                }
            }
            return result;
        }

        public BindXrefResult BindSelected(Document document, IList<XrefCandidate> selected, Editor editor, Action<string, int?> progressCallback = null, XrefLayerMode layerMode = XrefLayerMode.KeepLayersIntact)
        {
            var result = new BindXrefResult { SelectedFile = "Selected XREF list" }; var progress = new ProgressReporter(editor, progressCallback); progress.SetWorkload(selected.Count); var ids = new ObjectIdCollection();
            using (document.LockDocument())
            {
                foreach (var item in selected)
                {
                    result.XrefsProcessed++; if (item.IsNested) result.NestedReferencesProcessed++; progress.Report("Inspecting selected XREFs", (result.XrefsProcessed * 100) / Math.Max(1, selected.Count), selected.Count, result.XrefsProcessed);
                    if (item.Status == XrefStatus.Resolved.ToString() && !item.BlockTableRecordId.IsNull && item.BlockTableRecordId.IsValid) { if (!ids.Contains(item.BlockTableRecordId)) ids.Add(item.BlockTableRecordId); } else { result.SkippedOrFailed++; editor.WriteMessage("\n[CivilPro] Skipped {0}: status={1} or invalid object id.", item.Name, item.Status); }
                }
                if (ids.Count == 0) throw new InvalidOperationException("No selected XREF is resolved. Missing or unloaded references cannot be bound.");
                progress.Report("Reading source XREF layer visibility", 20);
                var visibility = new XrefLayerVisibility(document.Database, ids);
                using (var transaction = document.Database.TransactionManager.StartTransaction())
                {
                    progress.Report("Binding selected attached/overlay XREFs");
                    document.Database.BindXrefs(ids, false);
                    progress.Report(layerMode == XrefLayerMode.KeepLayersIntact ? "Restoring source layer visibility" : "Turning on and thawing bound XREF layers", 80);
                    visibility.Apply(document.Database, transaction, layerMode, result);
                    transaction.Commit();
                }
                result.SuccessfulBindings = ids.Count; result.DrawingModified = true;
                progress.Report("Committed — drawing not saved", 100);
                try { editor.Regen(); } catch { editor.WriteMessage("\n[CivilPro] Bind committed. Use REGEN to refresh the display."); }
            }
            result.Elapsed = progress.Elapsed; progress.Report("Completed", 100); return result;
        }
        public BindXrefResult Bind(Document document, string selectedFile, Editor editor)
        {
            var result = new BindXrefResult { SelectedFile = selectedFile };
            var progress = new ProgressReporter(editor);
            if (!File.Exists(selectedFile) || !string.Equals(Path.GetExtension(selectedFile), ".dwg", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("The selected file does not exist or is not a DWG file.");
            progress.Report("Loading referenced drawing");
            using (var check = new Database(false, true)) check.ReadDwgFile(selectedFile, FileShare.Read, true, "");
            progress.Report("Inspecting XREF dependencies");
            var ids = new ObjectIdCollection();
            using (document.LockDocument())
            {
                var graph = document.Database.GetHostDwgXrefGraph(true);
                var selectedFullPath = NormalizePath(selectedFile);
                var selectedName = Path.GetFileName(selectedFile);
                var visibleReferences = 0;
                for (short i = 0; i < graph.NumNodes; i++)
                {
                    var node = graph.GetXrefNode(i); if (node == null || node.Database == null || string.IsNullOrEmpty(node.Database.Filename)) continue;
                    visibleReferences++;
                    var nodeFile = node.Database.Filename;
                    var pathMatch = NormalizePath(nodeFile).Equals(selectedFullPath, StringComparison.OrdinalIgnoreCase);
                    var fileNameMatch = Path.GetFileName(nodeFile).Equals(selectedName, StringComparison.OrdinalIgnoreCase);
                    if (!pathMatch && !fileNameMatch) continue;
                    result.XrefsProcessed++; if (node.IsNested) result.NestedReferencesProcessed++;
                    bool overlay;
                    using (var tr = document.Database.TransactionManager.StartTransaction())
                    {
                        var btr = (BlockTableRecord)tr.GetObject(node.BlockTableRecordId, OpenMode.ForRead);
                        overlay = btr.IsFromOverlayReference; tr.Commit();
                    }
                    if (node.XrefStatus == XrefStatus.Resolved && !overlay) ids.Add(node.BlockTableRecordId);
                    else { result.SkippedOrFailed++; editor.WriteMessage("\n[CivilPro] Skipped reference: status={0}, overlay={1}.", node.XrefStatus, overlay); }
                }
                if (ids.Count == 0)
                {
                    editor.WriteMessage("\n[CivilPro] Civil 3D reports {0} XREF graph node(s). The selected file did not match a resolved attachment.", visibleReferences);
                    editor.WriteMessage("\n[CivilPro] Verify that the DWG is attached to this drawing (not merely open), is not unloaded, and that its filename matches the selected file.");
                    throw new InvalidOperationException("The selected DWG is not a resolved attached XREF in the active drawing, or all matches were skipped.");
                }
                progress.Report("Preparing bind operation", 20);
                // false is Autodesk's true Bind mode; true is Insert-style binding.
                progress.Report("Binding XREF"); document.Database.BindXrefs(ids, false);
                progress.Report("Updating the active drawing", 80); result.SuccessfulBindings = ids.Count; result.DrawingModified = true;
                progress.Report("Saving/committing changes", 100);
            }
            result.Elapsed = progress.Elapsed; progress.Report("Completed", 100); return result;
        }

        private static string NormalizePath(string path)
        {
            try { return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar); }
            catch { return path ?? string.Empty; }
        }
    }
}
