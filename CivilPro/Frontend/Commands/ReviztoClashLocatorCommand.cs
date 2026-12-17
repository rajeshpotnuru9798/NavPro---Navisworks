using System;
using System.Drawing;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.Windows;
using CivilPro.Revizto;
using CadApplication=Autodesk.AutoCAD.ApplicationServices.Application;

namespace CivilPro.Commands
{
    public sealed class ReviztoClashLocatorCommand
    {
        private static PaletteSet palette;
        private static ReviztoClashesControl control;
        private static ReviztoDrawingLocator locator;
        private static ClashLocateRequest locateRequest;
        private static ClashMapRequest mapRequest;
        [CommandMethod("CIVILPRO_REVIZTOCLASHLOCATOR",CommandFlags.Session)]
        public void ShowPalette()
        {
            try
            {
                if(palette==null)
                {
                    locator=new ReviztoDrawingLocator();control=new ReviztoClashesControl(locator.Identity,QueueLocate,QueueMap);
                    palette=new PaletteSet("Revizto Clashes",new Guid("D1878D56-694F-4E9A-8DF5-536592EB6220")){MinimumSize=new Size(660,760),Size=new Size(820,1000),Style=PaletteSetStyles.ShowAutoHideButton|PaletteSetStyles.ShowCloseButton|PaletteSetStyles.ShowPropertiesMenu,DockEnabled=DockSides.Left|DockSides.Right};
                    palette.Add("Revizto Clashes",control);
                    palette.StateChanged+=(_,__)=>{if(!palette.Visible)control.CancelPending();};
                    CadApplication.QuitWillStart+=OnQuit;CadApplication.DocumentManager.DocumentToBeDestroyed+=OnDrawingClosing;
                }
                palette.Visible=true;
            }
            catch(System.Exception ex){CadApplication.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[CivilPro] Revizto palette could not open: {0}\n",ex.Message);}
        }
        private static Document RequireDocument()
        {
            var doc=CadApplication.DocumentManager.MdiActiveDocument;if(doc==null)throw new InvalidOperationException("Open a drawing first.");
            if(locateRequest!=null||mapRequest!=null)throw new InvalidOperationException("A locate/map request is already queued. Finish the current command first.");return doc;
        }
        private static void QueueLocate(ClashLocateRequest request){var doc=RequireDocument();locateRequest=request;doc.SendStringToExecute("CIVILPRO_REVIZTOLOCATE ",true,false,false);}
        private static void QueueMap(ClashMapRequest request){var doc=RequireDocument();mapRequest=request;doc.SendStringToExecute("CIVILPRO_REVIZTOMAP ",true,false,false);}
        [CommandMethod("CIVILPRO_REVIZTOLOCATE",CommandFlags.Modal)]
        public void Locate()
        {
            var request=locateRequest;locateRequest=null;if(request==null)return;
            try{request.Completed?.Invoke(locator.Locate(request.Drawing,request.Handles,request.Point));}
            catch(System.Exception ex){request.Completed?.Invoke("Not located: "+ex.Message);}
        }
        [CommandMethod("CIVILPRO_REVIZTOMAP",CommandFlags.Modal)]
        public void Map()
        {
            var request=mapRequest;mapRequest=null;if(request==null)return;
            try{request.Completed?.Invoke(locator.PickMapping(request.Drawing,request.Side.Model,request.Side.ObjectId));}
            catch(System.Exception ex){CadApplication.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[CivilPro] Revizto mapping failed: {0}\n",ex.Message);request.Completed?.Invoke(null);}
        }
        private static void OnDrawingClosing(object sender,DocumentCollectionEventArgs e)
        {
            locator?.DrawingClosing(e.Document);var locate=locateRequest;var map=mapRequest;locateRequest=null;mapRequest=null;
            locate?.Completed?.Invoke("Drawing closed; request cancelled.");map?.Completed?.Invoke(null);
        }
        private static void OnQuit(object sender,EventArgs e)
        {
            CadApplication.QuitWillStart-=OnQuit;CadApplication.DocumentManager.DocumentToBeDestroyed-=OnDrawingClosing;control?.CancelPending();locator?.Dispose();palette?.Dispose();palette=null;control=null;locator=null;
        }
    }
}
