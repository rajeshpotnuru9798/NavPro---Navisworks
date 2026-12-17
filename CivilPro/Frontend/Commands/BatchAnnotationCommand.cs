using Autodesk.AutoCAD.Runtime;
using CivilPro.BatchAnnotation;
using CadApp=Autodesk.AutoCAD.ApplicationServices.Application;

namespace CivilPro.Commands
{
    public sealed class BatchAnnotationCommand
    {
        private static BatchAnnotationDialog window;
        [CommandMethod("CIVILPRO_BATCHANNOTATION",CommandFlags.Modal)]
        public void Open()
        {
            if(window!=null&&!window.IsDisposed){window.Activate();return;}
            var document=CadApp.DocumentManager.MdiActiveDocument;if(document==null)return;
            var service=new BatchAnnotationService(document);
            window=new BatchAnnotationDialog(service.Scan,service.Preview,service.Apply);
            WorkflowLauncher.Attach(window,document,()=>!window.WorkflowBusy,CivilPro.Workflows.WorkflowKind.CrossingAnnotationAssistant);
            window.FormClosed+=(s,e)=>window=null;CadApp.ShowModelessDialog(window);
        }
    }
}

