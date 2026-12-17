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
  string RenameType(CadEntity e)
  {if(e is Pipe)return "Gravity pipes";if(e is Structure)return "Structures";if(e is PressurePipe)return "Pressure pipes";if(e is PressureFitting)return "Pressure fittings";if(e is PressureAppurtenance)return "Appurtenances";if(e is Network)return "Pipe networks";if(e is PressurePipeNetwork)return "Pressure pipe networks";if(e is Autodesk.Civil.DatabaseServices.Surface)return "Surfaces";return e.GetType().Name;}
  string RenameName(CadEntity e)=>e is CogoPoint point?point.PointName:((CivilEntity)e).Name;
  string RenameStyle(Transaction tr,CadEntity e)
  {try{if(e is CogoPoint point){ObjectId style=Valid(point.StyleIdOverride)?point.StyleIdOverride:point.StyleId;return Valid(style)?((Autodesk.Civil.DatabaseServices.Styles.StyleBase)tr.GetObject(style,OpenMode.ForRead)).Name:"";}return ((CivilEntity)e).StyleName??"";}catch{return "";}}
  List<RenameItem> RenameInventory(Transaction tr)
  {
   var civil=CivilDocument.GetCivilDocument(document.Database);var ids=new HashSet<ObjectId>(ModelIds(tr));foreach(var id in Networks(civil))ids.Add(id);foreach(ObjectId id in civil.GetSiteIds())ids.Add(id);foreach(ObjectId id in civil.GetAlignmentIds()){ids.Add(id);var a=(Alignment)tr.GetObject(id,OpenMode.ForRead);foreach(ObjectId profile in a.GetProfileIds())ids.Add(profile);foreach(ObjectId group in a.GetSampleLineGroupIds())ids.Add(group);}foreach(ObjectId id in civil.GetSurfaceIds())ids.Add(id);var result=new List<RenameItem>();
   foreach(var id in ids.Where(Valid)){
    var entity=tr.GetObject(id,OpenMode.ForRead) as CadEntity;if(!(entity is CivilEntity)&&!(entity is CogoPoint))continue;string name;try{name=RenameName(entity);}catch{continue;}if(string.IsNullOrEmpty(name)&&!(entity is CogoPoint)&&!(entity is FeatureLine))continue;string type=RenameType(entity),scope=type; if(entity is Part p)scope="Gravity parts:"+Key(p.NetworkId);else if(entity is PressurePart pp)scope="Pressure parts:"+Key(pp.NetworkId);else if(entity is Profile profile)scope="Profiles:"+Key(profile.AlignmentId);else if(entity is FeatureLine feature)scope="Feature lines:"+Key(feature.SiteId);string reason=null;try{Editable(tr,entity);}catch(Exception ex){reason=ex.Message;}
    // Getter-only overrides (Part/PressurePart) are displayed but never bypassed via a base-class setter.
    if(entity is Part||entity is PressurePart)reason="The installed 2024 API exposes this part name as read-only. Rename it with Civil 3D native part properties; no unsupported setter is invoked.";
    result.Add(new RenameItem{Key=Key(id),Type=type,Scope=scope,Name=name??"",Style=RenameStyle(tr,entity),ReadOnlyReason=reason});if(result.Count>20000)throw new ArgumentException("Named object inventory exceeds 20,000 objects; use a smaller drawing copy.");
   }
   return result.OrderBy(x=>x.Type,StringComparer.Ordinal).ThenBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).ThenBy(x=>x.Key,StringComparer.Ordinal).ToList();
  }
  void AddRenameCatalog(Transaction tr,WorkflowRequest request,WorkflowCatalog catalog)
  {
   var all=RenameInventory(tr);var choices=new[]{new WorkflowChoice{Key=SmartRenamePolicy.AllTypes,Name=SmartRenamePolicy.AllTypes+" ("+all.Count+")"}}.Concat(all.GroupBy(x=>x.Type).Select(g=>new WorkflowChoice{Key=g.Key,Name=g.Key+" ("+g.Count()+")"}));catalog.Fields.Insert(0,ChoiceField("ObjectType","Object type — read from drawing",choices));string type=request.Text("ObjectType",SmartRenamePolicy.AllTypes);if(type!=SmartRenamePolicy.AllTypes&&!all.Any(x=>x.Type==type))type=SmartRenamePolicy.AllTypes;catalog.Sources.AddRange(all.Where(x=>type==SmartRenamePolicy.AllTypes||x.Type==type).Select(x=>new WorkflowChoice{Key=x.Key,Name=x.Type+" | "+(x.Name.Length==0?"<unnamed>":x.Name)+" | Style: "+(x.Style.Length==0?"<unavailable>":x.Style)+(x.ReadOnlyReason==null?"":" [read-only]")+" ["+x.Key+"]"}));
  }
  void PreviewRename(Transaction tr,WorkflowPlan plan){plan.Rows.AddRange(SmartRenamePolicy.Preview(RenameInventory(tr),plan.Request));}
  void ApplyRename(Transaction tr,WorkflowPlan plan,IList<WorkflowRow> rows)
  {
   var all=RenameInventory(tr);SmartRenamePolicy.ValidateApply(all,rows);var before=all.ToDictionary(x=>x.Key);var selected=new HashSet<string>(rows.Select(x=>x.Key));
   Action<CadEntity,string> setName=(e,name)=>{if(e is CogoPoint point)point.PointName=name;else ((CivilEntity)e).Name=name;};
   foreach(var row in rows){var entity=Get<CadEntity>(tr,row.Key,OpenMode.ForWrite);Editable(tr,entity);setName(entity,"CP-TEMP-"+Guid.NewGuid().ToString("N"));}foreach(var row in rows)setName(Get<CadEntity>(tr,row.Key,OpenMode.ForWrite),row.Data["TargetName"]);
   var after=RenameInventory(tr);foreach(var item in after){if(!before.TryGetValue(item.Key,out var old))throw new InvalidOperationException("Rename created an unexpected named object; batch aborted.");string expected=selected.Contains(item.Key)?rows.Single(r=>r.Key==item.Key).Data["TargetName"]:old.Name;if(item.Name!=expected||item.Style!=old.Style)throw new InvalidOperationException("Name/style verification failed for "+item.Key+". Entire batch aborted.");}if(after.Count!=all.Count)throw new InvalidOperationException("Named object inventory changed unexpectedly; batch aborted.");
  }
 }
}

