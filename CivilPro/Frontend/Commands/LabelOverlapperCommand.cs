using Autodesk.AutoCAD.Runtime;
using CivilPro.LabelOverlap;
using CadApp=Autodesk.AutoCAD.ApplicationServices.Application;

namespace CivilPro.Commands
{
    public sealed class LabelOverlapperCommand
    {
        private static LabelOverlapperDialog window;
#if AUTOCAD_HOST
        [CommandMethod("CIVILPRO_ACAD_LABELOVERLAPPER",CommandFlags.Modal)]
#else
        [CommandMethod("CIVILPRO_LABELOVERLAPPER",CommandFlags.Modal)]
#endif
        public void Open()
        {
            if(window!=null&&!window.IsDisposed){window.Activate();return;}
            var doc=CadApp.DocumentManager.MdiActiveDocument;if(doc==null)return;
            LabelOverlapService service=null;LabelOverlapperDialog dialog=null;
            Autodesk.AutoCAD.ApplicationServices.DocumentCollectionEventHandler closing=null;
            try
            {
                service=new LabelOverlapService(doc);dialog=new LabelOverlapperDialog(service);window=dialog;
                dialog.Text+=" — "+System.IO.Path.GetFileName(doc.Name);
                closing=(sender,args)=>{if(args.Document==doc)dialog.Close();};
                CadApp.DocumentManager.DocumentToBeDestroyed+=closing;
                // Disposed also covers host-owned teardown/direct disposal, not only Close.
                dialog.Disposed+=(sender,args)=>{CadApp.DocumentManager.DocumentToBeDestroyed-=closing;service.Dispose();if(window==dialog)window=null;};
                CadApp.ShowModelessDialog(dialog);
            }
            catch(System.Exception ex){if(closing!=null)CadApp.DocumentManager.DocumentToBeDestroyed-=closing;dialog?.Dispose();service?.Dispose();window=null;doc.Editor.WriteMessage("\nLabel Overlapper: "+ex.Message);}
        }
    }
}
