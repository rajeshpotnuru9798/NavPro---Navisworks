using System;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Runtime;
using CivilPro.Workflows;
using CadApp=Autodesk.AutoCAD.ApplicationServices.Application;
namespace CivilPro.Commands
{
 public sealed class AdditionalWorkflowCommands
 {
  [CommandMethod("CIVILPRO_XREFPATHMANAGER",CommandFlags.Modal)] public void Xrefs()=>WorkflowLauncher.Open(WorkflowKind.XrefPathManager);
  [CommandMethod("CIVILPRO_BATCHPROFILEBUILDER",CommandFlags.Modal)] public void Profiles()=>WorkflowLauncher.Open(WorkflowKind.BatchProfileBuilder);
  [CommandMethod("CIVILPRO_PLANPROFILESHEETASSISTANT",CommandFlags.Modal)] public void Sheets()=>WorkflowLauncher.Open(WorkflowKind.PlanProfileSheetAssistant);
  [CommandMethod("CIVILPRO_EARTHWORKZONEQUANTITIES",CommandFlags.Modal)] public void Earthwork()=>WorkflowLauncher.Open(WorkflowKind.EarthworkZoneQuantities);
  [CommandMethod("CIVILPRO_SURFACECHANGECOMPARATOR",CommandFlags.Modal)] public void Compare()=>WorkflowLauncher.Open(WorkflowKind.SurfaceChangeComparator);
  [CommandMethod("CIVILPRO_SURFACEQUALITYCHECKER",CommandFlags.Modal)] public void Quality()=>WorkflowLauncher.Open(WorkflowKind.SurfaceQualityChecker);
  [CommandMethod("CIVILPRO_SMARTRENAMER",CommandFlags.Modal)] public void SmartRename()=>WorkflowLauncher.Open(WorkflowKind.SmartNetworkRenamer);
  [CommandMethod("CIVILPRO_SMARTNETWORKRENAMER",CommandFlags.Modal)] public void Rename()=>WorkflowLauncher.Open(WorkflowKind.SmartNetworkRenamer);
  [CommandMethod("CIVILPRO_PIPELOWERINGDESIGNER",CommandFlags.Modal)] public void Lowering()=>WorkflowLauncher.Open(WorkflowKind.PipeLoweringDesigner);
  [CommandMethod("CIVILPRO_NETWORKIMPORTFROMEXCEL",CommandFlags.Modal)] public void Import()=>WorkflowLauncher.Open(WorkflowKind.NetworkImportFromExcel);
  [CommandMethod("CIVILPRO_BATCHPARTSSWAPPER",CommandFlags.Modal)] public void Swap()=>WorkflowLauncher.Open(WorkflowKind.BatchPartsSwapper);
  [CommandMethod("CIVILPRO_BATCHPIPESLOPEEDITOR",CommandFlags.Modal)] public void Slope()=>WorkflowLauncher.Open(WorkflowKind.BatchPipeSlopeEditor);
  [CommandMethod("CIVILPRO_DISCONNECTEDNETWORKFINDER",CommandFlags.Modal)] public void Disconnected()=>WorkflowLauncher.Open(WorkflowKind.DisconnectedNetworkFinder);
 }
 public static class WorkflowLauncher
 {
  public static void Open(WorkflowKind kind)
  {
   var doc=CadApp.DocumentManager.MdiActiveDocument;if(doc==null)return;try{using(var dialog=new CivilWorkflowDialog(new CivilWorkflowHost(doc),kind))CadApp.ShowModalDialog(dialog);}catch(System.Exception ex){doc.Editor.WriteMessage("\n[CivilPro] {0}: {1}\n",WorkflowDefinitions.Title(kind),ex.Message);}
  }
  public static void Attach(Form parent,Document document,Func<bool> available,params WorkflowKind[] kinds)
  {CivilWorkflowIntegration.Attach(parent,kind=>new CivilWorkflowHost(document){Available=available},kinds);}
 }
}

