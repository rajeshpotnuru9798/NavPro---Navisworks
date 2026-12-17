using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.Civil.ApplicationServices;
using Autodesk.Civil.DatabaseServices;
using CivilEntity=Autodesk.Civil.DatabaseServices.Entity;
using CadEntity=Autodesk.AutoCAD.DatabaseServices.Entity;
namespace CivilPro.Workflows
{
 public sealed partial class CivilWorkflowHost
 {
  public bool CloseAfterApply {get;private set;}
  void AddSwapCatalog(Transaction tr,CivilDocument civil,WorkflowRequest request,WorkflowCatalog catalog)
  {
   var all=Networks(civil).Select(id=>(CivilEntity)tr.GetObject(id,OpenMode.ForRead)).ToList();var available=new List<WorkflowChoice>();
   foreach(string type in new[]{"Pipe Networks","Pressure Pipe Networks"}){int count=all.Count(n=>(n is PressurePipeNetwork)==(type=="Pressure Pipe Networks"));if(count>0)available.Add(new WorkflowChoice{Key=type,Name=type+" ("+count+")"});}
   var typeField=ChoiceField("NetworkType","Network type — read from drawing",available);catalog.Fields.Insert(0,typeField);if(available.Count==0){catalog.Notes="No pipe or pressure networks found.";return;}
   string chosenType=available.Any(c=>c.Key==request.Text("NetworkType"))?request.Text("NetworkType"):available[0].Key;bool pressure=chosenType=="Pressure Pipe Networks";
   var nets=all.Where(n=>(n is PressurePipeNetwork)==pressure).ToList();var netChoices=nets.Select(n=>Choice(n.ObjectId,n.Name+(n.IsReferenceObject?" [reference — protected]":""))).ToList();catalog.Fields.Add(ChoiceField("Network","Available network",netChoices));var network=nets.FirstOrDefault(n=>Key(n.ObjectId)==request.Text("Network"))??nets.First();
   string[] kinds=pressure?new[]{"Pressure pipe","Pressure fitting","Pressure appurtenance"}:new[]{"Gravity pipe","Gravity structure"};catalog.Fields.Add(WorkflowDefinitions.Choice("PartKind","Part type",kinds));string kind=kinds.Contains(request.Text("PartKind"))?request.Text("PartKind"):kinds[0];
   foreach(var id in SwapParts(network,kind)){var entity=(CivilEntity)tr.GetObject(id,OpenMode.ForRead);catalog.Sources.Add(Choice(id,entity.Name+" | "+network.Name+(entity.IsReferenceObject?" [reference]":"")));}
   if(!pressure){var options=request.Copy();options.Values["PartKind"]=kind;AddPartsCatalog(tr,civil,options,catalog);}else catalog.Notes="Pressure replacement type/family/size is selected in Civil 3D's native dialog after handoff. CivilPro queues the native command; no automatic pressure swap result is claimed.";
  }
  IEnumerable<ObjectId> SwapParts(CivilEntity network,string kind)
  {if(network is Network g)return (kind=="Gravity structure"?g.GetStructureIds():g.GetPipeIds()).Cast<ObjectId>();if(network is PressurePipeNetwork p)return (kind=="Pressure fitting"?p.GetFittingIds():kind=="Pressure appurtenance"?p.GetAppurtenanceIds():p.GetPipeIds()).Cast<ObjectId>();throw new ArgumentException("Choose an available pipe network.");}
  CivilEntity SwapNetwork(Transaction tr,WorkflowRequest request)
  {
   string type=request.Text("NetworkType"),kind=request.Text("PartKind");if(type!="Pipe Networks"&&type!="Pressure Pipe Networks")throw new ArgumentException("Read and choose a network type from the drawing.");var network=Get<CivilEntity>(tr,request.Text("Network"));bool pressure=type=="Pressure Pipe Networks";if((pressure&&!(network is PressurePipeNetwork))||(!pressure&&!(network is Network)))throw new ArgumentException("The selected network type no longer matches the drawing.");Editable(tr,network);if(!(pressure?new[]{"Pressure pipe","Pressure fitting","Pressure appurtenance"}:new[]{"Gravity pipe","Gravity structure"}).Contains(kind))throw new ArgumentException("Part type does not match the selected network type.");return network;
  }
  string QueuePressureSwap(WorkflowPlan plan,IList<WorkflowRow> rows)
  {
   ObjectId[] ids;using(document.LockDocument())using(var tr=document.Database.TransactionManager.StartTransaction()){var network=SwapNetwork(tr,plan.Request);ids=rows.Select(r=>Id(r.Key)).ToArray();var allowed=new HashSet<ObjectId>(SwapParts(network,plan.Request.Text("PartKind")));if(ids.Length==0||ids.Any(id=>!allowed.Contains(id)))throw new ArgumentException("Pressure parts must belong to the single chosen network and type.");foreach(var id in ids)Editable(tr,tr.GetObject(id,OpenMode.ForRead));}
   document.Editor.SetImpliedSelection(ids);document.Editor.WriteMessage("\n[CivilPro] Opening native Swap Pressure Network Parts for {0} highlighted parts. If Civil 3D requests selection again, select/confirm these parts from the chosen network. Choose the replacement in its dialog. Native changes are independent of CivilPro preview; use native Cancel/Undo. No automatic save or completion claim.\n",ids.Length);
   document.SendStringToExecute("_SwapPressureNetworkParts ",true,false,false);CloseAfterApply=true;return "Queued native pressure swap; choose replacement in the Civil 3D dialog. No swap result yet.";
  }
 }
}
