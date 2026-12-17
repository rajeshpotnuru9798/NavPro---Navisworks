using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Autodesk.Civil.ApplicationServices;
using Autodesk.Civil.DatabaseServices;
using Autodesk.Civil.DatabaseServices.Styles;
using CivilPro.NetworkInsights;
using DBObject=Autodesk.AutoCAD.DatabaseServices.DBObject;
using CadApp=Autodesk.AutoCAD.ApplicationServices.Application;
using CadEntity=Autodesk.AutoCAD.DatabaseServices.Entity;
using CivilEntity=Autodesk.Civil.DatabaseServices.Entity;
using CivilSurface=Autodesk.Civil.DatabaseServices.Surface;
namespace CivilPro.Workflows
{
 public sealed partial class CivilWorkflowHost:IWorkflowHost,INativeWorkflowHandoff
 {
  readonly Document document;long revision;bool ownWrite;readonly int thread=Thread.CurrentThread.ManagedThreadId;readonly Stopwatch watch=new Stopwatch();
  public CivilWorkflowHost(Document document)
  {
   this.document=document??throw new ArgumentNullException(nameof(document));document.Database.ObjectModified+=Changed;document.Database.ObjectAppended+=Changed;document.Database.ObjectErased+=Erased;
  }
  void Changed(object sender,ObjectEventArgs args){if(!ownWrite)revision++;}
  void Erased(object sender,ObjectErasedEventArgs args){if(!ownWrite)revision++;}
  public void Dispose(){try{document.Database.ObjectModified-=Changed;document.Database.ObjectAppended-=Changed;document.Database.ObjectErased-=Erased;}catch{}}
  public Func<bool> Available{get;set;}
  void Ensure()
  {
   if(Thread.CurrentThread.ManagedThreadId!=thread||CadApp.DocumentManager.MdiActiveDocument!=document)throw new InvalidOperationException("The active drawing changed. Reopen this tool in the intended drawing.");
   if(Available!=null&&!Available())throw new InvalidOperationException("The parent tool is processing. Wait for it to finish before using this workflow.");
   string command=document.CommandInProgress??"";if(command.Length>0&&!command.StartsWith("CIVILPRO_",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Finish the active drawing command before using this tool.");
  }
  string DrawingStamp=>document.Database.FingerprintGuid+"|"+document.Database.VersionGuid+"|"+document.Name+"|"+revision;
  static bool Valid(ObjectId id)=>!id.IsNull&&id.IsValid&&!id.IsErased;
  static string Key(ObjectId id)=>Valid(id)?id.Handle.ToString():"";
  ObjectId Id(string key)
  {long handle;ObjectId id;if(!long.TryParse(key,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out handle)||handle<=0||!document.Database.TryGetObjectId(new Handle(handle),out id)||!Valid(id))throw new ArgumentException("Drawing object is missing or changed: "+key);return id;}
  static WPoint W(Point3d p)=>new WPoint(p.X,p.Y,p.Z);static Point3d P(WPoint p)=>new Point3d(p.X,p.Y,p.Z);
  static void Editable(Transaction tr,DBObject value)
  {
   if(value.IsErased)throw new ArgumentException("Object is not editable.");
   var civil=value as CivilEntity;if(civil!=null&&(civil.IsReferenceObject||civil.IsReferenceSubObject))throw new ArgumentException("Reference objects are read-only in this workflow.");var entity=value as CadEntity;if(entity!=null){var layer=(LayerTableRecord)tr.GetObject(entity.LayerId,OpenMode.ForRead);if(layer.IsLocked||layer.IsDependent)throw new ArgumentException("Object is on a locked/dependent layer: "+layer.Name);}
  }
  static WorkflowChoice Choice(ObjectId id,string name)=>new WorkflowChoice{Key=Key(id),Name=name+" ["+Key(id)+"]"};
  static WorkflowField ChoiceField(string key,string label,IEnumerable<WorkflowChoice> choices)=>new WorkflowField{Key=key,Label=label,Type=WorkflowFieldType.Choice,Choices=choices.ToList()};
  List<ObjectId> Networks(CivilDocument civil)=>civil.GetPipeNetworkIds().Cast<ObjectId>().Concat(CivilDocumentPressurePipesExtension.GetPressurePipeNetworkIds(civil).Cast<ObjectId>()).ToList();
  IEnumerable<ObjectId> ModelIds(Transaction tr)=>((BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(document.Database),OpenMode.ForRead)).Cast<ObjectId>();
  public WorkflowCatalog Catalog(WorkflowRequest request)
  {
   Ensure();var def=WorkflowDefinitions.Get(request.Kind);var result=new WorkflowCatalog{Drawing=document.Name,Units=document.Database.Insunits.ToString(),Notes="Project limits are user inputs, not approved standards. Native changes are not saved automatically."};result.Fields.AddRange(def.Fields);
   using(document.LockDocument())using(var tr=document.Database.TransactionManager.StartTransaction())
   {
    var civil=CivilDocument.GetCivilDocument(document.Database);var surfaces=civil.GetSurfaceIds().Cast<ObjectId>().Select(id=>new{Id=id,Surface=tr.GetObject(id,OpenMode.ForRead) as CivilSurface}).Where(x=>x.Surface!=null).ToList();
    var ground=surfaces.Where(x=>!x.Surface.IsVolumeSurface).Select(x=>Choice(x.Id,x.Surface.Name)).ToList();var layers=((LayerTable)tr.GetObject(document.Database.LayerTableId,OpenMode.ForRead)).Cast<ObjectId>().Select(id=>new{Id=id,Layer=(LayerTableRecord)tr.GetObject(id,OpenMode.ForRead)}).Where(x=>!x.Layer.IsLocked&&!x.Layer.IsDependent).Select(x=>Choice(x.Id,x.Layer.Name)).ToList();
    switch(request.Kind)
    {
     case WorkflowKind.XrefPathManager:
      foreach(ObjectId id in (BlockTable)tr.GetObject(document.Database.BlockTableId,OpenMode.ForRead)){var block=(BlockTableRecord)tr.GetObject(id,OpenMode.ForRead);if(block.IsFromExternalReference&&!block.IsDependent)result.Sources.Add(Choice(id,block.Name+" | "+block.XrefStatus+" | "+block.PathName));}break;
     case WorkflowKind.PressureFittingAuditor:case WorkflowKind.DisconnectedNetworkFinder:
      foreach(var id in Networks(civil)){var value=(CivilEntity)tr.GetObject(id,OpenMode.ForRead);if(request.Kind==WorkflowKind.PressureFittingAuditor&&!(value is PressurePipeNetwork))continue;result.Sources.Add(Choice(id,(value is Network?"Gravity / ":"Pressure / ")+value.Name+(value.IsReferenceObject?" [reference]":"")));}break;
     case WorkflowKind.SmartNetworkRenamer:AddRenameCatalog(tr,request,result);break;
     case WorkflowKind.SurfaceQualityChecker:
      result.Sources.AddRange(surfaces.Where(x=>x.Surface is TinSurface&&!x.Surface.IsVolumeSurface).Select(x=>Choice(x.Id,x.Surface.Name)));break;
     case WorkflowKind.BatchProfileBuilder:
      foreach(ObjectId id in civil.GetAlignmentIds()){var a=(Alignment)tr.GetObject(id,OpenMode.ForRead);result.Sources.Add(Choice(id,a.Name));}
      result.Fields.Add(ChoiceField("Surface","Source surface",ground));result.Fields.Add(ChoiceField("ProfileStyle","Profile style",civil.Styles.ProfileStyles.Cast<ObjectId>().Select(id=>Choice(id,((ProfileStyle)tr.GetObject(id,OpenMode.ForRead)).Name))));result.Fields.Add(ChoiceField("ProfileLabels","Profile label set",civil.Styles.LabelSetStyles.ProfileLabelSetStyles.Cast<ObjectId>().Select(id=>Choice(id,((ProfileLabelSetStyle)tr.GetObject(id,OpenMode.ForRead)).Name))));result.Fields.Add(ChoiceField("Layer","Profile output layer",layers));break;
     case WorkflowKind.PlanProfileSheetAssistant:
      foreach(var id in ModelIds(tr)){if(!id.ObjectClass.IsDerivedFrom(RXObject.GetClass(typeof(ProfileView))))continue;var view=(ProfileView)tr.GetObject(id,OpenMode.ForRead);result.Sources.Add(Choice(id,view.Name));}var layouts=(DBDictionary)tr.GetObject(document.Database.LayoutDictionaryId,OpenMode.ForRead);result.Fields.Add(ChoiceField("Layout","Copy plot settings from layout",layouts.Cast<DBDictionaryEntry>().Select(e=>new{Id=e.Value,Layout=(Layout)tr.GetObject(e.Value,OpenMode.ForRead)}).Where(e=>!e.Layout.ModelType).Select(e=>Choice(e.Id,e.Layout.LayoutName))));break;
     case WorkflowKind.EarthworkZoneQuantities:result.Fields.Add(ChoiceField("VolumeSurface","Existing TIN volume surface",surfaces.Where(x=>x.Surface is TinVolumeSurface).Select(x=>Choice(x.Id,x.Surface.Name))));break;
     case WorkflowKind.SurfaceChangeComparator:result.Fields.Add(ChoiceField("Surface","Previous / base surface",ground));result.Fields.Add(ChoiceField("Surface2","Current / comparison surface",ground));break;
     case WorkflowKind.PipeCoverManager:case WorkflowKind.TrenchQuantityCalculator:result.Fields.Add(ChoiceField("Surface","Ground surface",ground));break;
     case WorkflowKind.CrossingAnnotationAssistant:case WorkflowKind.PipeLoweringDesigner:result.Fields.Add(ChoiceField("Layer","New annotation / proposal layer",layers));break;
     case WorkflowKind.NetworkImportFromExcel:AddPartsCatalog(tr,civil,request,result);break;
     case WorkflowKind.BatchPartsSwapper:AddSwapCatalog(tr,civil,request,result);break;
    }
   }
   result.Sources=result.Sources.OrderBy(s=>s.Name).ToList();return result;
  }
  void AddPartsCatalog(Transaction tr,CivilDocument civil,WorkflowRequest request,WorkflowCatalog catalog)
  {
   bool pressure=request.Kind==WorkflowKind.BatchPartsSwapper&&request.Text("PartKind").StartsWith("Pressure",StringComparison.Ordinal);var lists=pressure?PressurePartList.GetAvailablePartLists(document.Database).Cast<ObjectId>().Select(id=>Choice(id,((PressurePartList)tr.GetObject(id,OpenMode.ForRead)).Name)).ToList():civil.Styles.PartsListSet.Cast<ObjectId>().Select(id=>Choice(id,((PartsList)tr.GetObject(id,OpenMode.ForRead)).Name)).ToList();catalog.Fields.Add(ChoiceField("PartsList","Available parts list",lists));string chosen=lists.Any(l=>l.Key==request.Text("PartsList"))?request.Text("PartsList"):lists.FirstOrDefault()?.Key;if(chosen==null)return;
   if(pressure)
   {
    var list=(PressurePartList)tr.GetObject(Id(chosen),OpenMode.ForRead);var domain=request.Text("PartKind")=="Pressure fitting"?PressurePartDomainType.Fitting:request.Text("PartKind")=="Pressure appurtenance"?PressurePartDomainType.Appurtenance:PressurePartDomainType.Pipe;catalog.Fields.Add(ChoiceField("Part","Pressure catalog size",list.GetParts(domain).Where(p=>p.IsValid).Select(p=>new WorkflowChoice{Key=p.PartSizeGuid,Name=p.Description+" ["+p.PartSizeGuid+"]"})));return;
   }
   var gravity=(PartsList)tr.GetObject(Id(chosen),OpenMode.ForRead);
   Func<DomainType,List<WorkflowChoice>> sizes=domain=>{var values=new List<WorkflowChoice>();foreach(ObjectId familyId in gravity.GetPartFamilyIdsByDomain(domain)){var family=(PartFamily)tr.GetObject(familyId,OpenMode.ForRead);for(int i=0;i<family.PartSizeCount;i++){ObjectId sizeId=family[i];var size=(PartSize)tr.GetObject(sizeId,OpenMode.ForRead);values.Add(new WorkflowChoice{Key=Key(familyId)+"|"+Key(sizeId),Name=family.Name+" / "+size.Name});}}return values;};
   if(request.Kind==WorkflowKind.NetworkImportFromExcel){catalog.Fields.Add(ChoiceField("PipePart","Imported pipe family / size",sizes(DomainType.Pipe)));catalog.Fields.Add(ChoiceField("StructurePart","Imported structure family / size",sizes(DomainType.Structure)));}
   else catalog.Fields.Add(ChoiceField("Part","Replacement family / size",sizes(request.Text("PartKind")=="Gravity structure"?DomainType.Structure:DomainType.Pipe)));
  }
  public IList<string> Pick(IntPtr owner,WorkflowKind kind)
  {Ensure();using(document.Editor.StartUserInteraction(owner)){var selection=document.Editor.GetSelection(new PromptSelectionOptions{MessageForAdding="\n"+WorkflowDefinitions.Title(kind)+" — select source objects, then Enter: "});return selection.Status==PromptStatus.OK?selection.Value.GetObjectIds().Select(Key).Distinct().ToList():null;}}
  void Tick(Action<WorkflowProgress> progress,string stage,int done,int total,bool native=true)=>progress?.Invoke(new WorkflowProgress{Stage=stage,Done=done,Total=total,Elapsed=watch.Elapsed,Native=native});
  public WorkflowPlan Preview(WorkflowRequest request,Action<WorkflowProgress> progress)
  {
   Ensure();if(request==null)throw new ArgumentNullException(nameof(request));if(request.Sources.Count>2000||request.Sources.Distinct().Count()!=request.Sources.Count)throw new ArgumentException("Select at most 2,000 distinct sources.");var def=WorkflowDefinitions.Get(request.Kind);if(def.UsesSources&&request.Sources.Count==0)throw new ArgumentException("Select sources first.");watch.Restart();var plan=new WorkflowPlan{Request=request.Copy(),DrawingStamp=DrawingStamp,Notes=def.Help+"\nDrawing units: "+document.Database.Insunits+". Report findings are not full design certification."};
   using(document.LockDocument())using(var tr=document.Database.TransactionManager.StartTransaction())
   {
    switch(request.Kind)
    {
     case WorkflowKind.XrefPathManager:PreviewXrefs(tr,plan);break;case WorkflowKind.DrawingIssuePackageManager:PreviewIssue(plan);break;
     case WorkflowKind.TrenchQuantityCalculator:case WorkflowKind.PipeCoverManager:PreviewCoverTrench(tr,plan,progress);break;
     case WorkflowKind.CrossingAnnotationAssistant:case WorkflowKind.UtilityClearanceChecker:PreviewCrossings(tr,plan,progress);break;
     case WorkflowKind.PressureFittingAuditor:PreviewPressureAudit(tr,plan,progress);break;case WorkflowKind.DisconnectedNetworkFinder:PreviewDisconnected(tr,plan,progress);break;
     case WorkflowKind.BatchProfileBuilder:PreviewProfiles(tr,plan);break;case WorkflowKind.PlanProfileSheetAssistant:PreviewSheets(tr,plan);break;case WorkflowKind.EarthworkZoneQuantities:PreviewEarthwork(tr,plan);break;case WorkflowKind.SurfaceChangeComparator:PreviewSurfaceComparison(tr,plan,progress);break;case WorkflowKind.SurfaceQualityChecker:PreviewSurfaceQuality(tr,plan,progress);break;
     case WorkflowKind.SmartNetworkRenamer:PreviewRename(tr,plan);break;case WorkflowKind.PipeLoweringDesigner:PreviewLowering(tr,plan);break;case WorkflowKind.NetworkImportFromExcel:PreviewImport(tr,plan);break;case WorkflowKind.BatchPartsSwapper:PreviewSwap(tr,plan);break;case WorkflowKind.BatchPipeSlopeEditor:PreviewSlope(tr,plan);break;
     default:throw new ArgumentException("Unknown workflow.");
    }
   }
   if(plan.Rows.Count>20000)throw new ArgumentException("Results exceed 20,000 rows. Narrow the input or increase the sampling interval.");if(plan.Rows.Select(r=>r.Key).Distinct().Count()!=plan.Rows.Count)throw new InvalidOperationException("Duplicate preview row identities; no changes permitted.");plan.Summary=plan.Rows.Count+" rows | "+plan.Rows.Count(r=>r.Ready)+" ready | "+plan.Rows.Count(r=>!r.Ready)+" review / blocked. Drawing unchanged by preview.";return plan;
  }
  public string Apply(WorkflowPlan plan,IList<string> checkedKeys,Action<WorkflowProgress> progress)
  {
   Ensure();WorkflowMath.ValidateSelection(plan,checkedKeys);if(!WorkflowDefinitions.Get(plan.Request.Kind).CanApply)throw new ArgumentException("This workflow is read-only. Export or review its findings.");var fresh=Preview(plan.Request,progress);if(fresh.Signature!=plan.Signature)throw new InvalidOperationException("Drawing, files or preview inputs changed. Run Preview again.");var rows=fresh.Rows.Where(r=>checkedKeys.Contains(r.Key)).ToList();watch.Restart();
   if(plan.Request.Kind==WorkflowKind.DrawingIssuePackageManager)return ApplyIssue(fresh,rows,progress);
   if(plan.Request.Kind==WorkflowKind.BatchPartsSwapper&&plan.Request.Text("NetworkType")=="Pressure Pipe Networks")return QueuePressureSwap(fresh,rows);
   ownWrite=true;try{
   using(document.LockDocument())using(var tr=document.Database.TransactionManager.StartTransaction())
   {
    switch(plan.Request.Kind){case WorkflowKind.XrefPathManager:ApplyXrefs(tr,fresh,rows);break;case WorkflowKind.CrossingAnnotationAssistant:ApplyCrossingNotes(tr,fresh,rows);break;case WorkflowKind.BatchProfileBuilder:ApplyProfiles(tr,fresh,rows);break;case WorkflowKind.PlanProfileSheetAssistant:ApplySheets(tr,fresh,rows);break;case WorkflowKind.SmartNetworkRenamer:ApplyRename(tr,fresh,rows);break;case WorkflowKind.PipeLoweringDesigner:ApplyLowering(tr,fresh,rows);break;case WorkflowKind.NetworkImportFromExcel:ApplyImport(tr,fresh,rows);break;case WorkflowKind.BatchPartsSwapper:ApplySwap(tr,fresh,rows);break;case WorkflowKind.BatchPipeSlopeEditor:ApplySlope(tr,fresh,rows);break;default:throw new ArgumentException("No drawing modification applies to this workflow.");}
    Tick(progress,"Verifying / committing selected changes",rows.Count,rows.Count);tr.Commit();
   }
   }finally{ownWrite=false;revision++;}
   return "Completed: "+rows.Count+" checked rows applied. Drawing modified; NOT saved.";
  }
  public void Zoom(WorkflowRow row)
  {
   Ensure();Point3d? center=null;var ids=new List<ObjectId>();using(var tr=document.Database.TransactionManager.StartTransaction())
   {
    string handles;if(row.Data.TryGetValue("Handles",out handles))foreach(string handle in handles.Split(';'))try{var id=Id(handle);var entity=tr.GetObject(id,OpenMode.ForRead) as CadEntity;if(entity!=null){ids.Add(id);if(!center.HasValue){var bounds=entity.GeometricExtents;center=new Point3d((bounds.MinPoint.X+bounds.MaxPoint.X)/2,(bounds.MinPoint.Y+bounds.MaxPoint.Y)/2,(bounds.MinPoint.Z+bounds.MaxPoint.Z)/2);}}}catch{ }
   }
   if(row.X.HasValue&&row.Y.HasValue)center=new Point3d(row.X.Value,row.Y.Value,row.Z??0);if(!center.HasValue)throw new ArgumentException("This result has no drawing location.");using(var view=document.Editor.GetCurrentView()){var matrix=Matrix3d.PlaneToWorld(view.ViewDirection);matrix=Matrix3d.Displacement(view.Target-Point3d.Origin)*matrix;matrix=Matrix3d.Rotation(-view.ViewTwist,view.ViewDirection,view.Target)*matrix;var p=center.Value.TransformBy(matrix.Inverse());view.CenterPoint=new Point2d(p.X,p.Y);view.Height=Math.Min(Math.Max(view.Height,.1),50);view.Width=view.Height*1.5;document.Editor.SetCurrentView(view);}document.Editor.SetImpliedSelection(ids.ToArray());
  }
  public string Export(WorkflowPlan plan,string path)
  {
   if(plan==null)throw new ArgumentException("Preview first.");var sheet=new InsightSheet{Name="Results",Headers=new[]{"Item","Status","Before / actual","After / proposed","Quantity","Unit","Details","X","Y","Z"},Widths=new double[]{32,20,40,40,18,18,90,20,20,20}};foreach(var row in plan.Rows)sheet.Rows.Add(new object[]{row.Name,row.Status,row.Before,row.After,row.Quantity,row.Unit,row.Details,row.X,row.Y,row.Z});var scope=new InsightSheet{Name="Scope",Headers=new[]{"Field","Value"},Widths=new[]{28.0,110.0}};scope.Rows.Add(new object[]{"Tool",WorkflowDefinitions.Title(plan.Request.Kind)});scope.Rows.Add(new object[]{"Drawing",document.Name});scope.Rows.Add(new object[]{"Scope",plan.Notes});scope.Rows.Add(new object[]{"Summary",plan.Summary});FormattedWorkbookWriter.Write(path,new[]{sheet,scope},CancellationToken.None);return path;
  }
  public void Template(string path){var sheet=new InsightSheet{Name="Pipes",Headers=NetworkWorkbookReader.Headers,Widths=Enumerable.Repeat(22.0,9).ToArray()};sheet.Rows.Add(new object[]{"EXAMPLE-REPLACE","N001","N002",0.0,0.0,10.0,10.0,0.0,9.9});FormattedWorkbookWriter.Write(path,new[]{sheet},CancellationToken.None);}
  static WorkflowRow Row(string key,string name,string before="",string after="",string status="Ready",string details="")=>new WorkflowRow{Key=key,Name=name,Before=before,After=after,Status=status,Details=details,Include=status=="Ready"};
  static void Locate(WorkflowRow row,WPoint p,string handles){row.X=p.X;row.Y=p.Y;row.Z=p.Z;row.Data["Handles"]=handles;}
  static void Data(WorkflowRow row,string key,double value)=>row.Data[key]=WorkflowMath.N(value);
  T Get<T>(Transaction tr,string key,OpenMode mode=OpenMode.ForRead) where T:DBObject=>tr.GetObject(Id(key),mode) as T??throw new ArgumentException("Unexpected object type for "+typeof(T).Name+": "+key);
  CivilSurface Surface(Transaction tr,string key,bool volume=false){var s=Get<CivilSurface>(tr,key);if(s.IsVolumeSurface!=volume||(s.IsReferenceObject&&(!s.IsReferenceValid||s.IsReferenceStale)))throw new ArgumentException("Surface is stale, invalid or of the wrong type.");return s;}
  List<WPoint> Polygon(Transaction tr,string key)
  {
   var p=Get<Polyline>(tr,key);if(!p.Closed||p.NumberOfVertices<3||p.NumberOfVertices>2000||Math.Abs(p.Normal.Z-1)>1e-9)throw new ArgumentException("Use a closed WCS lightweight polyline with 3–2,000 vertices.");var values=new List<WPoint>();for(int i=0;i<p.NumberOfVertices;i++){if(Math.Abs(p.GetBulgeAt(i))>1e-12)throw new ArgumentException("Boundary curves are unsupported; use a deliberate straight-segment boundary.");values.Add(W(p.GetPoint3dAt(i)));}if(p.Area<=1e-10)throw new ArgumentException("Boundary has zero area.");return values;
  }
 }
}







