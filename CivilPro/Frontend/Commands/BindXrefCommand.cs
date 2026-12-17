using System;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;
using System.Linq;
using CivilPro.Services;
namespace CivilPro.Commands
{
    public class BindXrefCommand
    {
#if AUTOCAD_HOST
        [CommandMethod("CIVILPRO_ACAD_BINDXREF", CommandFlags.Modal)]
#else
        [CommandMethod("CIVILPRO_BINDXREF", CommandFlags.Modal)]
#endif
        public void BindXref()
        {
            var doc = Application.DocumentManager.MdiActiveDocument; var ed = doc.Editor;
            try
            {
                var service = new XrefBindService(); var candidates = service.GetCandidates(doc);
                if (candidates.Count == 0) { ed.WriteMessage("\n[CivilPro] No XREFs were found in the active drawing.\n"); return; }
                using (var dialog = new XrefSelectionDialog(candidates))
                {
                    dialog.BindRequested += selected => { try { var r = service.BindSelected(doc, selected.ToList(), ed, dialog.SetBusy, dialog.LayerMode); dialog.SetBusy("Completed - drawing updated", 100); ed.WriteMessage("\n[CivilPro] Summary\n XREFs processed: {0}\n Nested references: {1}\n Successful bindings: {2}\n Skipped/failed: {3}\n Total elapsed: {4:g}\n Drawing modified successfully: {5}\n", r.XrefsProcessed, r.NestedReferencesProcessed, r.SuccessfulBindings, r.SkippedOrFailed, r.Elapsed, r.DrawingModified); ed.WriteMessage("\n[CivilPro] Layer mode: {0} | Bound layers processed: {1} | Visibility changes: {2} | Existing host layers preserved.\n", r.LayerMode, r.LayersProcessed, r.LayerVisibilityChanges); dialog.Complete(); } catch (System.Exception ex) { dialog.SetBusy("Bind failed: " + ex.Message, null); ed.WriteMessage("\n[CivilPro] Bind failed; drawing was not saved. {0}\n", ex.Message); } };
                    if (dialog.ShowDialog(new WindowWrapper(Application.MainWindow.Handle)) != System.Windows.Forms.DialogResult.OK) { ed.WriteMessage("\n[CivilPro] Cancelled; drawing was not modified.\n"); return; }
                }
            }
            catch (System.Exception ex) { ed.WriteMessage("\n[CivilPro] Bind failed; no partial save was requested. {0}\n", ex.Message); }
        }
    }

    internal sealed class WindowWrapper : System.Windows.Forms.IWin32Window { public WindowWrapper(System.IntPtr handle) { Handle = handle; } public System.IntPtr Handle { get; private set; } }
}
