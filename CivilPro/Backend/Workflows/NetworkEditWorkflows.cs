using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.Civil.ApplicationServices;
using Autodesk.Civil.DatabaseServices;
using Autodesk.Civil.DatabaseServices.Styles;
using CadEntity=Autodesk.AutoCAD.DatabaseServices.Entity;
using CivilEntity=Autodesk.Civil.DatabaseServices.Entity;
namespace CivilPro.Workflows
{
 public sealed partial class CivilWorkflowHost
 {
  ObjectId[] GravitySize(Transaction tr,WorkflowRequest request,string field,DomainType domain)
  {
   string[] keys=request.Text(field).Split('|');if(keys.Length!=2)throw new ArgumentException("Select a catalog family and size for "+field+".");var list=Get<PartsList>(tr,request.Text("PartsList"));ObjectId familyId=Id(keys[0]),sizeId=Id(keys[1]);if(!list.GetPartFamilyIdsByDomain(domain).Cast<ObjectId>().Contains(familyId))throw new ArgumentException("Selected family is not in the chosen parts list/domain.");var family=(PartFamily)tr.GetObject(familyId,OpenMode.ForRead);if(!Enumerable.Range(0,family.PartSizeCount).Select(i=>family[i]).Contains(sizeId))throw new ArgumentException("Selected size is not in this family.");return new[]{familyId,sizeId};
  }
  string ConnectionStamp(Transaction tr,CadEntity entity,bool geometry)
  {
   var g=entity as Pipe;if(g!=null)return Key(g.NetworkId)+"|"+Key(g.StartStructureId)+"|"+Key(g.EndStructureId)+(geometry?"|"+g.StartPoint+"|"+g.EndPoint:"");var s=entity as Structure;if(s!=null)return Key(s.NetworkId)+"|"+string.Join(",",Enumerable.Range(0,s.ConnectedPipesCount).Select(i=>Key(s.get_ConnectedPipe(i))).OrderBy(x=>x))+(geometry?"|"+s.Position+"|"+s.RimElevation+"|"+s.SumpElevation:"");
   var pressure=entity as PressurePart;if(pressure!=null){var parts=new List<string>{Key(pressure.NetworkId)};for(int i=0;i<pressure.ConnectionCount;i++)using(var c=pressure.GetConnectionAt(i))parts.Add(i+":"+Key(c.ConnectedId)+":"+c.ConnectedIndex+(geometry?":"+c.Position.ToString():""));return string.Join("|",parts);}throw new ArgumentException("Unsupported network part.");
  }
  Dictionary<string,string> ProtectUnselected(Transaction tr,IEnumerable<ObjectId> networkIds,HashSet<string> selected)
  {
   var result=new Dictionary<string,string>();foreach(var networkId in networkIds.Distinct())
   {
    var network=tr.GetObject(networkId,OpenMode.ForRead);IEnumerable<ObjectId> parts=network is Network g?g.GetPipeIds().Cast<ObjectId>().Concat(g.GetStructureIds().Cast<ObjectId>()):network is PressurePipeNetwork p?p.GetPipeIds().Cast<ObjectId>().Concat(p.GetFittingIds().Cast<ObjectId>()).Concat(p.GetAppurtenanceIds().Cast<ObjectId>()):throw new ArgumentException("Network is missing.");foreach(var id in parts){string key=Key(id);if(selected.Contains(key))continue;if(result.Count>20000)throw new ArgumentException("Protected network scope exceeds 20,000 parts; use a smaller network copy.");result[key]=ConnectionStamp(tr,(CadEntity)tr.GetObject(id,OpenMode.ForRead),true);}
   }
   return result;
  }
  void VerifyProtected(Transaction tr,Dictionary<string,string> original)
  {foreach(var pair in original)if(ConnectionStamp(tr,Get<CadEntity>(tr,pair.Key),true)!=pair.Value)throw new InvalidOperationException("An unselected connected part changed ("+pair.Key+"). Entire batch aborted.");}
  void PreviewLowering(Transaction tr,WorkflowPlan plan)
  {
   if(plan.Request.Sources.Count!=1)throw new ArgumentException("Select exactly one straight pipe for the lowering proposal.");OutputLayer(tr,plan.Request);var pipe=ReadPipe(tr,plan.Request.Sources[0]);var points=WorkflowMath.Lowering(pipe.Start,pipe.End,plan.Request.Number("Fraction",.5),plan.Request.Number("Length",5),plan.Request.Number("Depth",1),plan.Request.Number("Angle",45));var row=Row(Key(pipe.Id),pipe.Name,pipe.Start+" → "+pipe.End,"Separate 3D lowering proposal",details:"Creates a 3D polyline only. Existing pipe and connections remain intact. Transition angle is a horizontal-run design input; sloped source pipes need separate catalog angle verification.");row.Data["Points"]=string.Join(";",points.Select(p=>p.ToString()));row.Data["PipeStamp"]=pipe.Stamp;Locate(row,points[2],Key(pipe.Id));plan.Rows.Add(row);
  }
  void ApplyLowering(Transaction tr,WorkflowPlan plan,IList<WorkflowRow> rows)
  {
   var model=(BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(document.Database),OpenMode.ForWrite);foreach(var row in rows){var points=row.Data["Points"].Split(';').Select(WPoint.Parse).Select(P).ToArray();var poly=new Polyline3d(Poly3dType.SimplePoly,new Point3dCollection(points),false);poly.SetDatabaseDefaults(document.Database);poly.LayerId=OutputLayer(tr,plan.Request);model.AppendEntity(poly);tr.AddNewlyCreatedDBObject(poly,true);}
  }
  void PreviewSlope(Transaction tr,WorkflowPlan plan)
  {
   double slope=plan.Request.Number("Slope",-.5)/100,shift=plan.Request.Number("Shift");string mode=plan.Request.Text("Mode","Hold start");if(Math.Abs(slope)>10||!new[]{"Hold start","Hold end","Shift Z"}.Contains(mode))throw new ArgumentException("Invalid slope/mode.");foreach(string key in plan.Request.Sources)
   {
    try{var info=ReadPipe(tr,key,true);if(info.Kind!="Gravity")throw new ArgumentException("This editor changes gravity pipes only.");var pipe=Get<Pipe>(tr,key);WPoint a=info.Start,b=info.End;if(mode=="Shift Z"){a+=new WPoint(0,0,shift);b+=new WPoint(0,0,shift);}else if(mode=="Hold start")b.Z=a.Z+info.Horizontal*slope;else a.Z=b.Z-info.Horizontal*slope;var row=Row(key,info.Name,"Start Z "+info.Start.Z.ToString("F3")+"; End Z "+info.End.Z.ToString("F3"),"Start Z "+a.Z.ToString("F3")+"; End Z "+b.Z.ToString("F3"),details:"Signed Start→End slope. Existing associations retained; any unselected network movement aborts the batch. No ApplyRules.");row.Data["Start"]=a.ToString();row.Data["End"]=b.ToString();row.Data["Connection"]=ConnectionStamp(tr,pipe,false);row.Data["Network"]=Key(info.Network);row.Data["PipeStamp"]=info.Stamp;Locate(row,info.At(.5),key);plan.Rows.Add(row);}catch(Exception ex){plan.Rows.Add(Row(key,key,status:"Blocked",details:ex.Message));}
   }
  }
  void ApplySlope(Transaction tr,WorkflowPlan plan,IList<WorkflowRow> rows)
  {
   var protectedParts=ProtectUnselected(tr,rows.Select(r=>Id(r.Data["Network"])),new HashSet<string>(rows.Select(r=>r.Key)));foreach(var row in rows){var pipe=Get<Pipe>(tr,row.Key,OpenMode.ForWrite);Editable(tr,pipe);pipe.StartPoint=P(WPoint.Parse(row.Data["Start"]));pipe.EndPoint=P(WPoint.Parse(row.Data["End"]));}
   foreach(var row in rows){var pipe=Get<Pipe>(tr,row.Key);if(ConnectionStamp(tr,pipe,false)!=row.Data["Connection"]||(W(pipe.StartPoint)-WPoint.Parse(row.Data["Start"])).Length>1e-6||(W(pipe.EndPoint)-WPoint.Parse(row.Data["End"])).Length>1e-6)throw new InvalidOperationException("Slope/connection verification failed for "+row.Name);}VerifyProtected(tr,protectedParts);
  }
  void PreviewSwap(Transaction tr,WorkflowPlan plan)
  {
   var network=SwapNetwork(tr,plan.Request);string kind=plan.Request.Text("PartKind");bool pressure=network is PressurePipeNetwork;var allowed=new HashSet<ObjectId>(SwapParts(network,kind));if(!pressure)GravitySize(tr,plan.Request,"Part",kind=="Gravity structure"?DomainType.Structure:DomainType.Pipe);
   foreach(string key in plan.Request.Sources)try{
    var entity=Get<CadEntity>(tr,key);Editable(tr,entity);if(!allowed.Contains(entity.ObjectId))throw new ArgumentException("Part is outside the chosen network/type. Refresh options and select matching parts.");string description=entity is PressurePart p?p.PartDescription:((Part)entity).PartFamilyName+" / "+((Part)entity).PartSizeName;
    var row=Row(key,((CivilEntity)entity).Name,description,pressure?"Choose replacement in native dialog":plan.Request.Text("Part"),details:pressure?"Ready for native handoff, not an automatic size swap. One network only; confirm replacement in Civil 3D. Native command owns cancellation, edits and undo.":"Managed gravity catalog swap; connection associations and connected unselected geometry protected.");row.Data["Connection"]=ConnectionStamp(tr,entity,false);row.Data["Network"]=Key(network.ObjectId);row.Data["Handles"]=key;plan.Rows.Add(row);
   }catch(Exception ex){plan.Rows.Add(Row(key,key,status:"Blocked",details:ex.Message));}
  }
  void ApplySwap(Transaction tr,WorkflowPlan plan,IList<WorkflowRow> rows)
  {
   if(plan.Request.Text("NetworkType")!="Pipe Networks")throw new ArgumentException("Pressure swaps must use the separate native handoff.");SwapNetwork(tr,plan.Request);var protectedParts=ProtectUnselected(tr,rows.Select(r=>Id(r.Data["Network"])),new HashSet<string>(rows.Select(r=>r.Key)));var ids=GravitySize(tr,plan.Request,"Part",plan.Request.Text("PartKind")=="Gravity structure"?DomainType.Structure:DomainType.Pipe);
   foreach(var row in rows){var entity=Get<CadEntity>(tr,row.Key,OpenMode.ForWrite);Editable(tr,entity);((Part)entity).SwapPartFamilyAndSize(ids[0],ids[1]);}
   foreach(var row in rows)if(ConnectionStamp(tr,Get<CadEntity>(tr,row.Key),false)!=row.Data["Connection"])throw new InvalidOperationException("Part swap changed network/connection associations; batch aborted.");VerifyProtected(tr,protectedParts);
  }
  void PreviewImport(Transaction tr,WorkflowPlan plan)
  {
   if(document.Database.Insunits==UnitsValue.Undefined)throw new ArgumentException("Set the correct drawing INSUNITS first. Workbook XYZ values are in those units; no coordinate transformation is inferred.");string name=WorkflowMath.SafeName(plan.Request.Text("Name","Imported Network"));var civil=CivilDocument.GetCivilDocument(document.Database);if(Networks(civil).Any(id=>string.Equals(((CivilEntity)tr.GetObject(id,OpenMode.ForRead)).Name,name,StringComparison.OrdinalIgnoreCase)))throw new ArgumentException("Network name already exists.");GravitySize(tr,plan.Request,"PipePart",DomainType.Pipe);GravitySize(tr,plan.Request,"StructurePart",DomainType.Structure);string path=plan.Request.Text("Workbook"),stamp=IssuePackageFiles.FileStamp(path);foreach(var input in NetworkWorkbookReader.Read(path))
   {
    var row=Row(input.Row.ToString(),input.Name,input.Start+" → "+input.End,input.StartNode+" → "+input.EndNode,details:"New gravity network. XYZ are centreline coordinates. External pipe/node IDs are stored in descriptions; native part names follow drawing templates.");row.Data["Start"]=input.Start.ToString();row.Data["End"]=input.End.ToString();row.Data["StartNode"]=input.StartNode;row.Data["EndNode"]=input.EndNode;row.Data["FileStamp"]=stamp;Locate(row,input.Start,"");plan.Rows.Add(row);
   }
  }
  void ApplyImport(Transaction tr,WorkflowPlan plan,IList<WorkflowRow> rows)
  {
   if(rows.Count!=plan.Rows.Count)throw new ArgumentException("Keep all imported pipe rows checked to preserve the reviewed node graph, or edit the workbook and preview again.");var pipeSize=GravitySize(tr,plan.Request,"PipePart",DomainType.Pipe);var structureSize=GravitySize(tr,plan.Request,"StructurePart",DomainType.Structure);string name=WorkflowMath.SafeName(plan.Request.Text("Name","Imported Network"));ObjectId networkId=Network.Create(CivilDocument.GetCivilDocument(document.Database),ref name);var network=(Network)tr.GetObject(networkId,OpenMode.ForWrite);network.PartsListId=Id(plan.Request.Text("PartsList"));var nodes=new Dictionary<string,ObjectId>(StringComparer.OrdinalIgnoreCase);var imported=new List<Tuple<ObjectId,WorkflowRow>>();
   foreach(var row in rows)
   {
    foreach(var node in new[]{new{Name=row.Data["StartNode"],Point=WPoint.Parse(row.Data["Start"])},new{Name=row.Data["EndNode"],Point=WPoint.Parse(row.Data["End"])}})if(!nodes.ContainsKey(node.Name)){ObjectId id=ObjectId.Null;network.AddStructure(structureSize[0],structureSize[1],P(node.Point),0,ref id,false);var structure=(Structure)tr.GetObject(id,OpenMode.ForWrite);structure.Description="Imported node ID: "+node.Name;nodes[node.Name]=id;}
    ObjectId pipeId=ObjectId.Null;using(var line=new LineSegment3d(P(WPoint.Parse(row.Data["Start"])),P(WPoint.Parse(row.Data["End"]))))network.AddLinePipe(pipeSize[0],pipeSize[1],line,ref pipeId,false);var pipe=(Pipe)tr.GetObject(pipeId,OpenMode.ForWrite);imported.Add(Tuple.Create(pipeId,row));pipe.Description="Imported pipe ID: "+row.Name;pipe.ConnectToStructure(ConnectorPositionType.Start,nodes[row.Data["StartNode"]],false);pipe.ConnectToStructure(ConnectorPositionType.End,nodes[row.Data["EndNode"]],false);
    if(pipe.NetworkId!=networkId||pipe.StartStructureId!=nodes[row.Data["StartNode"]]||pipe.EndStructureId!=nodes[row.Data["EndNode"]]||(W(pipe.StartPoint)-WPoint.Parse(row.Data["Start"])).Length>1e-6||(W(pipe.EndPoint)-WPoint.Parse(row.Data["End"])).Length>1e-6)throw new InvalidOperationException("Imported pipe geometry or node association changed. Batch aborted.");
   }
   // Verify the entire graph after the last connection; later shared-node operations may affect earlier pipes.
   foreach(var created in imported){var pipe=(Pipe)tr.GetObject(created.Item1,OpenMode.ForRead);var row=created.Item2;if(pipe.NetworkId!=networkId||pipe.StartStructureId!=nodes[row.Data["StartNode"]]||pipe.EndStructureId!=nodes[row.Data["EndNode"]]||(W(pipe.StartPoint)-WPoint.Parse(row.Data["Start"])).Length>1e-6||(W(pipe.EndPoint)-WPoint.Parse(row.Data["End"])).Length>1e-6)throw new InvalidOperationException("Final imported graph geometry or connectivity verification failed. Batch aborted.");}
   if(network.GetPipeIds().Count!=rows.Count||network.GetStructureIds().Count!=nodes.Count)throw new InvalidOperationException("Imported network count verification failed.");
  }
 }
}





