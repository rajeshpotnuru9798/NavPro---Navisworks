using System;
using System.Windows.Forms;
using Autodesk.AutoCAD.Runtime;
using CivilPro.NwcExport;
using CadApp=Autodesk.AutoCAD.ApplicationServices.Application;
namespace CivilPro.Commands
{
 public sealed class NwcExportCommand
 {
  static bool running;
  [CommandMethod("CIVILPRO_NWCEXPORT",CommandFlags.Session)]
  public async void Export()
  {
   var document=CadApp.DocumentManager.MdiActiveDocument;if(document==null){CadApp.ShowAlertDialog("Open a drawing before using NWC Export.");return;}if(running){document.Editor.WriteMessage("\n[CivilPro] An NWC export is already running.\n");return;}running=true;
   try
   {
    var service=new NwcExportService();var items=service.Inspect(document);if(items.Count==0){document.Editor.WriteMessage("\n[CivilPro] No supported model-space entities found. Proxy entities and paper-space objects are excluded.\n");return;}
    using(var dialog=new NwcExportDialog(items,document.Name,(owner,types,all)=>service.Select(document,owner,types,all)))
    {
     if(CadApp.ShowModalDialog(dialog)!=DialogResult.OK){document.Editor.WriteMessage("\n[CivilPro] NWC Export cancelled.\n");return;}
     using(var progress=new NwcExportProgressDialog()){CadApp.ShowModelessDialog(progress);progress.Refresh();await service.Export(document,dialog.SelectedItems,dialog.OutputPath,progress.SetStage);}
    }
   }
   catch(Autodesk.AutoCAD.Runtime.Exception ex){document.Editor.WriteMessage("\n[CivilPro] NWC Export stopped: {0}. Source drawing retained.\n",ex.Message);}
   catch(System.Exception ex){document.Editor.WriteMessage("\n[CivilPro] NWC Export failed: {0}\n",ex.Message);}
   finally{running=false;}
  }
 }
}

