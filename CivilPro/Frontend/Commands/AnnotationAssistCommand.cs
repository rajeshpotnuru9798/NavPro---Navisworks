using Autodesk.AutoCAD.Runtime;
using CivilPro.Annotation;
using CadApplication = Autodesk.AutoCAD.ApplicationServices.Application;

namespace CivilPro.Commands
{
    public sealed class AnnotationAssistCommand
    {
        [CommandMethod("CIVILPRO_ANNOTATIONASSIST", CommandFlags.Modal)]
        public void Open()
        {
            var document = CadApplication.DocumentManager.MdiActiveDocument;
            if (document == null) return;
            try
            {
                var service = new AnnotationService(document);
                using (var dialog = new AnnotationAssistDialog(service.Scan, service.Apply, service.Locate))
                    CadApplication.ShowModalDialog(dialog);
            }
            catch (System.Exception ex) { document.Editor.WriteMessage("\n[CivilPro] Annotation Assist: {0}\n", ex.Message); }
        }
    }
}
