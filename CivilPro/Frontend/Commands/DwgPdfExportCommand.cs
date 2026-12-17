using Autodesk.AutoCAD.Runtime;
using CadApplication = Autodesk.AutoCAD.ApplicationServices.Application;

namespace CivilPro.Commands
{
    public sealed class DwgPdfExportCommand
    {
        private static DwgPdfExportDialog dialog;
#if AUTOCAD_HOST
        [CommandMethod("CIVILPRO_ACAD_DWGPDFEXPORT", CommandFlags.Session)]
#else
        [CommandMethod("CIVILPRO_DWGPDFEXPORT", CommandFlags.Session)]
#endif
        public void ExportDrawings()
        {
            ShowExportQueue();
        }

#if AUTOCAD_HOST
        [CommandMethod("CIVILPRO_ACAD_EXPORTQUEUE", CommandFlags.Session)]
#else
        [CommandMethod("CIVILPRO_EXPORTQUEUE", CommandFlags.Session)]
#endif
        public void ExportQueueAndPreflight()
        {
            ShowExportQueue();
        }

        private static void ShowExportQueue()
        {
            var document = CadApplication.DocumentManager.MdiActiveDocument;
            if (document == null) return;
            if (dialog != null && !dialog.IsDisposed) { dialog.Show(); dialog.Activate(); return; }
            try
            {
                dialog = new DwgPdfExportDialog(document);
#if !AUTOCAD_HOST
                WorkflowLauncher.Attach(dialog,document,()=>!dialog.WorkflowBusy,CivilPro.Workflows.WorkflowKind.DrawingIssuePackageManager);
#endif
                dialog.FormClosed += (_, __) => dialog = null;
                CadApplication.ShowModelessDialog(dialog);
            }
            catch (System.Exception ex) { document.Editor.WriteMessage("\n[CivilPro] Smart DWG Export could not open: {0}\n", ex.Message); dialog = null; }
        }
    }
}

