using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.Civil.DatabaseServices;
using CivilEntity=Autodesk.Civil.DatabaseServices.Entity;
using CadEntity=Autodesk.AutoCAD.DatabaseServices.Entity;
namespace CivilPro.Workflows
{
 public sealed partial class CivilWorkflowHost
 {
  sealed class PipeInfo
  {
   public ObjectId Id,Network;public string Name,Kind,Stamp;public WPoint Start,End;public double Diameter,Height,Horizontal,Length,VerticalRadius;public bool Circular;
   public WPoint At(double t)=>Start+(End-Start)*t;
  }
  PipeInfo ReadPipe(Transaction tr,string key,bool writable=false)
  {
   var entity=Get<CadEntity>(tr,key);if(entity is CivilEntity referenced&&referenced.IsReferenceObject&&(!referenced.IsReferenceValid||referenced.IsReferenceStale))throw new ArgumentException("Reference pipe data is stale or unavailable.");if(writable)Editable(tr,entity);var g=entity as Pipe;var p=entity as PressurePipe;var info=new PipeInfo{Id=entity.ObjectId};
   if(g!=null)
   {
    if(g.SubEntityType!=PipeSubEntityType.Straight)throw new ArgumentException("Only straight gravity pipe segments are supported here; selected subtype: "+g.SubEntityType);
    info.Start=W(g.StartPoint);info.End=W(g.EndPoint);info.Diameter=g.OuterDiameterOrWidth;info.Height=g.OuterHeight;info.Circular=g.CrossSectionalShape==SweptShapeType.Circular;info.Network=g.NetworkId;info.Name=g.Name;info.Kind="Gravity";
   }
   else if(p!=null)
   {
    if(p.IsCurve||p.IsVerticalCurve||p.HasVerticalSegments)throw new ArgumentException("Curved/multi-vertical-segment pressure pipes are not approximated by a chord in this workflow.");if(writable&&((PressurePipeNetwork)tr.GetObject(p.NetworkId,OpenMode.ForRead)).HasPipeRun)throw new ArgumentException("Path-based pressure pipe runs are protected in this edit workflow.");
    info.Start=W(p.StartPoint);info.End=W(p.EndPoint);info.Diameter=info.Height=p.OuterDiameter;info.Circular=true;info.Network=p.NetworkId;info.Name=p.Name;info.Kind="Pressure";
   }
   else throw new ArgumentException("Select a gravity or pressure pipe, not a structure/fitting/other object.");
   info.Length=(info.End-info.Start).Length;var delta=info.End-info.Start;info.Horizontal=Math.Sqrt(delta.X*delta.X+delta.Y*delta.Y);WorkflowMath.Positive(info.Length,"Pipe length");WorkflowMath.Positive(info.Horizontal,"Horizontal pipe length");WorkflowMath.Positive(info.Height,"Outside pipe height");WorkflowMath.Positive(info.Diameter,"Outside pipe width");info.VerticalRadius=info.Height*.5*Math.Sqrt(1+Math.Pow(delta.Z/info.Horizontal,2));info.Stamp=info.Start+"|"+info.End+"|"+info.Diameter+"|"+info.Height+"|"+Key(info.Network)+"|"+entity.LayerId;return info;
  }
  List<PipeInfo> ReadPipes(Transaction tr,WorkflowPlan plan)
  {
   var result=new List<PipeInfo>();foreach(string key in plan.Request.Sources)try{result.Add(ReadPipe(tr,key));}catch(Exception ex){var row=Row("blocked:"+key,"Handle "+key,status:"Not checked",details:ex.Message);row.Data["Handles"]=key;plan.Rows.Add(row);}return result;
  }
  void PreviewCrossings(Transaction tr,WorkflowPlan plan,Action<WorkflowProgress> progress)
  {
   if(plan.Request.Sources.Count>500)throw new ArgumentException("Crossing batches are limited to 500 pipes.");var pipes=ReadPipes(tr,plan);double required=plan.Request.Number("Clearance",.3);WorkflowMath.Positive(required,"Required clearance",true);if(plan.Request.Kind==WorkflowKind.CrossingAnnotationAssistant){WorkflowMath.Positive(plan.Request.Number("TextHeight",.25),"Text height");Get<LayerTableRecord>(tr,plan.Request.Text("Layer"));}
   int count=0;for(int i=0;i<pipes.Count;i++)
   {
    for(int j=i+1;j<pipes.Count;j++)
    {
     var a=pipes[i];var b=pipes[j];double ta,tb;if(!WorkflowMath.Crossing(a.Start,a.End,b.Start,b.End,out ta,out tb))continue;var pa=a.At(ta);var pb=b.At(tb);double gap=Math.Abs(pa.Z-pb.Z)-a.VerticalRadius-b.VerticalRadius;bool label=plan.Request.Kind==WorkflowKind.CrossingAnnotationAssistant;string status=label?"Ready":gap<required?"Violation":"Pass";string description=a.Name+" ↔ "+b.Name;var row=Row(Key(a.Id)+":"+Key(b.Id),description,"Vertical clearance "+gap.ToString("F3"),label?"Create crossing MText":"Required ≥ "+required,status,"Straight-pipe vertical crossing screening. Circular vertical envelopes include pipe grade; rectangular envelopes are conservative. Fittings and endpoint bodies are not checked.");row.Quantity=gap;row.Unit=document.Database.Insunits.ToString();Locate(row,new WPoint(pa.X,pa.Y,Math.Max(pa.Z,pb.Z)),Key(a.Id)+";"+Key(b.Id));row.Data["AStamp"]=a.Stamp;row.Data["BStamp"]=b.Stamp;row.Data["Note"]=description+" | vertical clearance "+gap.ToString("F3")+" "+row.Unit+" | A CL "+pa.Z.ToString("F3")+" | B CL "+pb.Z.ToString("F3");plan.Rows.Add(row);if(++count>20000)throw new ArgumentException("Too many crossings; select a smaller batch.");
    }
    Tick(progress,"Checking XY crossings",i+1,pipes.Count,false);
   }
   if(count==0)plan.Notes+="\nNo nonparallel straight-pipe XY crossings were found. Collinear/parallel proximity and arbitrary 3D body clashes are outside this check.";
  }
  void ApplyCrossingNotes(Transaction tr,WorkflowPlan plan,IList<WorkflowRow> rows)
  {
   ObjectId layer=Id(plan.Request.Text("Layer"));var record=(LayerTableRecord)tr.GetObject(layer,OpenMode.ForRead);if(record.IsLocked||record.IsDependent)throw new ArgumentException("Output layer is not editable.");var model=(BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(document.Database),OpenMode.ForWrite);var existing=new HashSet<string>();foreach(ObjectId id in model){if(id.ObjectClass.DxfName!="MTEXT")continue;var text=(MText)tr.GetObject(id,OpenMode.ForRead);using(var data=text.GetXDataForApplication("CIVILPRO_CROSSING")){if(data!=null)foreach(TypedValue value in data)if(value.TypeCode==1000)existing.Add(value.Value as string);}}
   var apps=(RegAppTable)tr.GetObject(document.Database.RegAppTableId,OpenMode.ForRead);if(!apps.Has("CIVILPRO_CROSSING")){apps.UpgradeOpen();var app=new RegAppTableRecord{Name="CIVILPRO_CROSSING"};apps.Add(app);tr.AddNewlyCreatedDBObject(app,true);}
   foreach(var row in rows)
   {
    string mark=row.Key+"|"+WorkflowMath.N(row.X.Value)+"|"+WorkflowMath.N(row.Y.Value);if(existing.Contains(mark))throw new InvalidOperationException("A crossing note already exists for "+row.Name+". Existing notes are not duplicated or overwritten.");
    var text=new MText();text.SetDatabaseDefaults(document.Database);text.LayerId=layer;text.TextStyleId=document.Database.Textstyle;text.TextHeight=plan.Request.Number("TextHeight",.25);text.Location=new Point3d(row.X.Value+plan.Request.Number("OffsetX",1),row.Y.Value+plan.Request.Number("OffsetY",1),row.Z??0);text.Contents=row.Data["Note"].Replace("\\","\\\\").Replace("{","\\{").Replace("}","\\}");model.AppendEntity(text);tr.AddNewlyCreatedDBObject(text,true);using(var data=new ResultBuffer(new TypedValue(1001,"CIVILPRO_CROSSING"),new TypedValue(1000,mark)))text.XData=data;existing.Add(mark);
   }
  }
  void PreviewCoverTrench(Transaction tr,WorkflowPlan plan,Action<WorkflowProgress> progress)
  {
   if(document.Database.Insunits==UnitsValue.Undefined)throw new ArgumentException("Define drawing INSUNITS before reporting dimensional quantities.");var surface=Surface(tr,plan.Request.Text("Surface"));double spacing=plan.Request.Number("Spacing",2);WorkflowMath.Positive(spacing,"Sampling interval");var pipes=ReadPipes(tr,plan);int totalSamples=0,index=0;bool trench=plan.Request.Kind==WorkflowKind.TrenchQuantityCalculator;
   foreach(var pipe in pipes)
   {
    try
    {
     if(trench&&!pipe.Circular)throw new ArgumentException("Trench quantities currently require circular pipes; noncircular displacement is not guessed.");int intervals=Math.Max(1,(int)Math.Ceiling(pipe.Horizontal/spacing));if(intervals>1000||totalSamples+intervals+1>50000)throw new ArgumentException("Sampling exceeds 1,001 points per pipe or 50,000 per batch. Increase interval.");totalSamples+=intervals+1;var areas=new List<double>();double minimum=double.PositiveInfinity,allowance=plan.Request.Number("Allowance",.3),bedding=plan.Request.Number("Bedding",.15),surround=plan.Request.Number("Surround",.3),sides=plan.Request.Number("SideSlope",0);foreach(var value in new[]{allowance,bedding,surround,sides})WorkflowMath.Positive(value,"Trench input",true);double width=pipe.Diameter+2*allowance;
     for(int sample=0;sample<=intervals;sample++){var p=pipe.At((double)sample/intervals);double ground=surface.FindElevationAtXY(p.X,p.Y);if(!WorkflowMath.Finite(ground))throw new ArgumentException("A surface sample is not finite.");double cover=ground-p.Z-pipe.VerticalRadius;minimum=Math.Min(minimum,cover);if(trench){double depth=ground-(p.Z-pipe.VerticalRadius-bedding);if(depth<bedding+2*pipe.VerticalRadius+surround)throw new ArgumentException("Ground cover is insufficient for the requested surround at a sampled section.");areas.Add(WorkflowMath.TrenchArea(depth,width,sides));}}
     if(!trench){double required=plan.Request.Number("Cover",.9);WorkflowMath.Positive(required,"Required cover",true);var row=Row(Key(pipe.Id),pipe.Name,"Sampled minimum cover "+minimum.ToString("F3"),"Suggested whole-pipe lowering ≥ "+Math.Max(0,required-minimum).ToString("F3"),minimum<required?"Violation":"Pass","No geometry changed. Lowering is a proposal only; check connected networks, profiles and cover between samples.");row.Quantity=minimum;row.Unit=document.Database.Insunits.ToString();Locate(row,pipe.At(.5),Key(pipe.Id));row.Data["PipeStamp"]=pipe.Stamp;plan.Rows.Add(row);}
     else
     {
      double excavation=WorkflowMath.Integrate(areas,pipe.Horizontal),bedVolume=WorkflowMath.TrenchArea(bedding,width,sides)*pipe.Horizontal,pipeVolume=Math.PI*pipe.Diameter*pipe.Diameter/4*pipe.Length,top=bedding+2*pipe.VerticalRadius+surround,surroundVolume=(WorkflowMath.TrenchArea(top,width,sides)-WorkflowMath.TrenchArea(bedding,width,sides))*pipe.Horizontal-pipeVolume,backfill=excavation-bedVolume-surroundVolume-pipeVolume;if(surroundVolume<-.000001||backfill<-.000001)throw new ArgumentException("Section quantities are inconsistent; review trench dimensions.");
      foreach(var part in new[]{new{Name="Excavation",Value=excavation},new{Name="Bedding",Value=bedVolume},new{Name="Surround excluding pipe",Value=Math.Max(0,surroundVolume)},new{Name="Backfill",Value=Math.Max(0,backfill)},new{Name="Pipe displacement",Value=pipeVolume}}){var row=Row(Key(pipe.Id)+":"+part.Name,pipe.Name+" / "+part.Name,status:"Calculated",details:"Sampled centreline trench sections; no crossfall, shared-trench union, structures, bulking or waste allowance. Components must not all be added together as excavation.");row.Quantity=part.Value;row.Unit=document.Database.Insunits+"³";Locate(row,pipe.At(.5),Key(pipe.Id));row.Data["PipeStamp"]=pipe.Stamp;plan.Rows.Add(row);}
     }
    }catch(Exception ex){var row=Row("blocked:"+Key(pipe.Id),pipe.Name,status:"Not checked",details:ex.Message);Locate(row,pipe.At(.5),Key(pipe.Id));plan.Rows.Add(row);}Tick(progress,trench?"Calculating trench sections":"Sampling pipe cover",++index,pipes.Count);
   }
  }
  void PreviewPressureAudit(Transaction tr,WorkflowPlan plan,Action<WorkflowProgress> progress)
  {
   int n=0;foreach(string networkKey in plan.Request.Sources)
   {
    var network=Get<PressurePipeNetwork>(tr,networkKey);var parts=network.GetFittingIds().Cast<ObjectId>().Concat(network.GetAppurtenanceIds().Cast<ObjectId>()).ToList();if(parts.Count>10000)throw new ArgumentException("Select a smaller pressure network audit batch.");
    foreach(ObjectId id in parts)
    {
     var part=(PressurePart)tr.GetObject(id,OpenMode.ForRead);for(int port=0;port<part.ConnectionCount;port++)
     {
      string key=Key(id)+":"+port;try
      {
       using(var a=part.GetConnectionAt(port))
       {
        var row=Row(key,network.Name+" / "+part.Name+" port "+port,status:"Pass",details:"Connection screening only; run native pressure Design Check too.");Locate(row,W(a.Position),Key(id));if(a.Open||!Valid(a.ConnectedId)){row.Status="Review";row.Details="Open pressure port; may be intentional at a design boundary.";}
        else
        {
         var connected=tr.GetObject(a.ConnectedId,OpenMode.ForRead) as PressurePart;if(connected==null||connected.NetworkId!=network.ObjectId){row.Status="Violation";row.Details="Connected part is missing or belongs to a different network.";}
         else using(var b=connected.GetConnectionAt(a.ConnectedIndex))
         {
          if(b.ConnectedId!=part.ObjectId||b.ConnectedIndex!=port){row.Status="Violation";row.Details="Connection is not reciprocal.";}
          else if(!WorkflowMath.Finite(a.NominalDiameter)||!WorkflowMath.Finite(b.NominalDiameter)||a.NominalDiameter<=0||b.NominalDiameter<=0){row.Status="Not checked";row.Details="Nominal connection diameter is unavailable.";}
          else if(!string.Equals(a.NominalDiameterUnit,b.NominalDiameterUnit,StringComparison.OrdinalIgnoreCase)||Math.Abs(a.NominalDiameter-b.NominalDiameter)>1e-6){row.Status="Violation";row.Details="Nominal connection diameters/units differ.";}
          else{double angle=Math.Abs(Math.PI-a.Direction.GetAngleTo(b.Direction))*180/Math.PI,limit=a.Deflection;string unit=(a.DeflectionUnit??"").ToLowerInvariant();if(unit.Contains("rad"))limit*=180/Math.PI;else if(!unit.Contains("deg")&&unit!="°"){row.Status="Not checked";row.Details="Unknown catalog angular unit: "+a.DeflectionUnit;}if(row.Status=="Pass"&&angle>limit+.0001){row.Status="Violation";row.Details="Connected port deflection exceeds this port's catalog value.";}row.Quantity=angle;row.Unit="degrees";}
         }
        }
        row.Include=false;plan.Rows.Add(row);
       }
      }catch(Exception ex){plan.Rows.Add(Row(key,part.Name+" port "+port,status:"Not checked",details:ex.Message));}
     }
     if(plan.Rows.Count>20000)throw new ArgumentException("Too many audit rows; narrow selection.");
    }
    Tick(progress,"Auditing pressure fittings / appurtenances",++n,plan.Request.Sources.Count);
   }
  }
  void PreviewDisconnected(Transaction tr,WorkflowPlan plan,Action<WorkflowProgress> progress)
  {
   int n=0;foreach(string key in plan.Request.Sources)
   {
    var value=Get<CivilEntity>(tr,key);if(value is Network gravity)
    {
     foreach(ObjectId id in gravity.GetPipeIds()){var pipe=(Pipe)tr.GetObject(id,OpenMode.ForRead);foreach(var end in new[]{new{Port="Start",Id=pipe.StartStructureId,Point=pipe.StartPoint},new{Port="End",Id=pipe.EndStructureId,Point=pipe.EndPoint}})if(!Valid(end.Id)){var row=Row(Key(id)+":"+end.Port,gravity.Name+" / "+pipe.Name+" / "+end.Port,status:"Review",details:"No valid connected structure. Could be an intentional outfall/open end.");Locate(row,W(end.Point),Key(id));plan.Rows.Add(row);}}
     foreach(ObjectId id in gravity.GetStructureIds()){var structure=(Structure)tr.GetObject(id,OpenMode.ForRead);if(structure.ConnectedPipesCount==0){var row=Row(Key(id)+":isolated",gravity.Name+" / "+structure.Name,status:"Review",details:"Isolated gravity structure; pressure associations are not treated as gravity pipe connections.");Locate(row,W(structure.Position),Key(id));plan.Rows.Add(row);}}
    }
    else if(value is PressurePipeNetwork pressure)
    {
     foreach(ObjectId id in pressure.GetPipeIds().Cast<ObjectId>().Concat(pressure.GetFittingIds().Cast<ObjectId>()).Concat(pressure.GetAppurtenanceIds().Cast<ObjectId>())){var part=(PressurePart)tr.GetObject(id,OpenMode.ForRead);for(int port=0;port<part.ConnectionCount;port++)using(var connection=part.GetConnectionAt(port)){if(connection.Open||!Valid(connection.ConnectedId)){var row=Row(Key(id)+":"+port,pressure.Name+" / "+part.Name+" / port "+port,status:"Review",details:"Open pressure connection; review intended network boundary before repairing.");Locate(row,W(connection.Position),Key(id));plan.Rows.Add(row);}}if(plan.Rows.Count>20000)throw new ArgumentException("Too many open connections; narrow selection.");}
    }
    else throw new ArgumentException("Select network containers from the list.");Tick(progress,"Finding open / isolated connections",++n,plan.Request.Sources.Count);
   }
   if(plan.Rows.Count==0)plan.Notes+="\nNo open/isolated connections found in the checked connection fields. This does not certify network hydraulic connectivity, tiny gaps with misleading associations, or external references.";
  }
 }
}



