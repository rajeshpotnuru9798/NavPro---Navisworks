using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.Civil.ApplicationServices;
using Autodesk.Civil.DatabaseServices;
using Autodesk.Civil.DatabaseServices.Styles;
namespace CivilPro.Workflows
{
 public sealed partial class CivilWorkflowHost
 {
  ObjectId OutputLayer(Transaction tr,WorkflowRequest request)
  {ObjectId id=Id(request.Text("Layer"));var layer=(LayerTableRecord)tr.GetObject(id,OpenMode.ForRead);if(layer.IsLocked||layer.IsDependent)throw new ArgumentException("Output layer is locked or dependent.");return id;}
  void PreviewProfiles(Transaction tr,WorkflowPlan plan)
  {
   var surface=Surface(tr,plan.Request.Text("Surface"));Get<ProfileStyle>(tr,plan.Request.Text("ProfileStyle"));Get<ProfileLabelSetStyle>(tr,plan.Request.Text("ProfileLabels"));OutputLayer(tr,plan.Request);
   foreach(string key in plan.Request.Sources)
   {
    try{var alignment=Get<Alignment>(tr,key);Editable(tr,alignment);string name=WorkflowMath.SafeName(plan.Request.Text("Prefix","EG - ")+surface.Name+plan.Request.Text("Suffix"));bool exists=alignment.GetProfileIds().Cast<ObjectId>().Any(id=>string.Equals(((Profile)tr.GetObject(id,OpenMode.ForRead)).Name,name,StringComparison.OrdinalIgnoreCase));var row=Row(key,alignment.Name,"Surface: "+surface.Name,name,exists?"Skipped":"Ready",exists?"A profile with this name already exists; it will not be replaced.":"Create a full-range native surface profile; source surface/alignment retained.");row.Data["Handles"]=key;row.Data["ProfileName"]=name;plan.Rows.Add(row);}catch(Exception ex){plan.Rows.Add(Row(key,key,status:"Blocked",details:ex.Message));}
   }
  }
  void ApplyProfiles(Transaction tr,WorkflowPlan plan,IList<WorkflowRow> rows)
  {
   foreach(var row in rows){ObjectId id=Profile.CreateFromSurface(row.Data["ProfileName"],Id(row.Key),Id(plan.Request.Text("Surface")),OutputLayer(tr,plan.Request),Id(plan.Request.Text("ProfileStyle")),Id(plan.Request.Text("ProfileLabels")));var profile=(Profile)tr.GetObject(id,OpenMode.ForRead);if(profile.AlignmentId!=Id(row.Key)||profile.Name!=row.Data["ProfileName"])throw new InvalidOperationException("Created profile verification failed.");}
  }
  void PreviewSheets(Transaction tr,WorkflowPlan plan)
  {
   double width=plan.Request.Number("PaperWidth",841),height=plan.Request.Number("PaperHeight",594),margin=plan.Request.Number("Margin",20);WorkflowMath.Positive(width,"Sheet width");WorkflowMath.Positive(height,"Sheet height");if(margin<0||width<=2*margin+10||height<=2*margin+20)throw new ArgumentException("Sheet dimensions do not leave room for two viewports.");WorkflowMath.Positive(plan.Request.Number("Padding",1.1),"Viewport padding");Get<Layout>(tr,plan.Request.Text("Layout"));var dictionary=(DBDictionary)tr.GetObject(document.Database.LayoutDictionaryId,OpenMode.ForRead);int i=0;
   foreach(string key in plan.Request.Sources)
   {
    try{var view=Get<ProfileView>(tr,key);var alignment=(Alignment)tr.GetObject(view.AlignmentId,OpenMode.ForRead);string name=WorkflowMath.SafeName(plan.Request.Text("Prefix","PP-")+(++i).ToString("D3"));if(dictionary.Contains(name))throw new ArgumentException("Layout name already exists: "+name);var profileBounds=view.GeometricExtents;var planBounds=alignment.GeometricExtents;var row=Row(key,view.Name,"Plan: "+alignment.Name,name,details:"Two fitted overview viewports. Not station-based view frames; sheet dimensions must match the intended plot setup.");row.Data["Alignment"]=Key(alignment.ObjectId);row.Data["LayoutName"]=name;row.Data["PlanMin"]=W(planBounds.MinPoint).ToString();row.Data["PlanMax"]=W(planBounds.MaxPoint).ToString();row.Data["ProfileMin"]=W(profileBounds.MinPoint).ToString();row.Data["ProfileMax"]=W(profileBounds.MaxPoint).ToString();row.Data["Handles"]=key;plan.Rows.Add(row);}catch(Exception ex){plan.Rows.Add(Row(key,key,status:"Blocked",details:ex.Message));}
   }
  }
  void ApplySheets(Transaction tr,WorkflowPlan plan,IList<WorkflowRow> rows)
  {
   WorkflowMath.Positive(plan.Request.Number("Padding",1.1),"Viewport padding");var template=Get<Layout>(tr,plan.Request.Text("Layout"));double width=plan.Request.Number("PaperWidth",841),height=plan.Request.Number("PaperHeight",594),margin=plan.Request.Number("Margin",20),padding=plan.Request.Number("Padding",1.1),vpWidth=width-2*margin,vpHeight=(height-3*margin)/2;var layers=(LayerTable)tr.GetObject(document.Database.LayerTableId,OpenMode.ForRead);ObjectId layerId;string layerName="CivilPro-Viewports";
   if(layers.Has(layerName)){layerId=layers[layerName];var layer=(LayerTableRecord)tr.GetObject(layerId,OpenMode.ForRead);if(layer.IsLocked||layer.IsDependent||layer.IsPlottable)layerName+="-"+Guid.NewGuid().ToString("N").Substring(0,8);}
   if(layers.Has(layerName))layerId=layers[layerName];else{layers.UpgradeOpen();var layer=new LayerTableRecord{Name=layerName,IsPlottable=false};layerId=layers.Add(layer);tr.AddNewlyCreatedDBObject(layer,true);}
   foreach(var row in rows)
   {
    ObjectId layoutId=LayoutManager.Current.CreateLayout(row.Data["LayoutName"]);var layout=(Layout)tr.GetObject(layoutId,OpenMode.ForWrite);using(var settings=new PlotSettings(false)){settings.CopyFrom(template);layout.CopyFrom(settings);}var space=(BlockTableRecord)tr.GetObject(layout.BlockTableRecordId,OpenMode.ForWrite);
    foreach(var frame in new[]{new{Min=WPoint.Parse(row.Data["PlanMin"]),Max=WPoint.Parse(row.Data["PlanMax"]),Y=height-margin-vpHeight/2},new{Min=WPoint.Parse(row.Data["ProfileMin"]),Max=WPoint.Parse(row.Data["ProfileMax"]),Y=margin+vpHeight/2}})
    {
     var viewport=new Viewport{CenterPoint=new Point3d(width/2,frame.Y,0),Width=vpWidth,Height=vpHeight,LayerId=layerId};space.AppendEntity(viewport);tr.AddNewlyCreatedDBObject(viewport,true);viewport.ViewDirection=Vector3d.ZAxis;viewport.ViewTarget=Point3d.Origin;viewport.TwistAngle=0;viewport.ViewCenter=new Point2d((frame.Min.X+frame.Max.X)/2,(frame.Min.Y+frame.Max.Y)/2);viewport.ViewHeight=Math.Max(.01,Math.Max(frame.Max.Y-frame.Min.Y,(frame.Max.X-frame.Min.X)*vpHeight/vpWidth))*padding;viewport.On=true;viewport.Locked=true;
    }
   }
  }
  void PreviewEarthwork(Transaction tr,WorkflowPlan plan)
  {
   var surface=Get<TinVolumeSurface>(tr,plan.Request.Text("VolumeSurface"));var properties=surface.GetVolumeProperties();plan.Notes+="\nBase: "+properties.BaseSurface+"; comparison: "+properties.ComparisonSurface+". Native bounded values are over available surface coverage; inspect holes and overlapping zones. Cut/fill factors are applied separately.";
   foreach(string key in plan.Request.Sources)
   {
    try{var polygon=Polygon(tr,key);foreach(var vertex in polygon)surface.FindElevationAtXY(vertex.X,vertex.Y);using(var points=new Point3dCollection(polygon.Concat(new[]{polygon[0]}).Select(P).ToArray())){var info=surface.GetBoundedVolumes(points);foreach(var item in new[]{new{Name="Cut",Quantity=info.Cut*surface.CutFactor},new{Name="Fill",Quantity=info.Fill*surface.FillFactor}}){var row=Row(key+":"+item.Name,"Zone "+key+" / "+item.Name,status:"Calculated",details:"Native bounded volume × selected surface's corresponding cut/fill factor. Verify full zone coverage and native sign conventions in the drawing.");if(!WorkflowMath.Finite(item.Quantity))throw new ArgumentException("Native bounded volume returned a non-finite quantity.");row.Quantity=item.Quantity;row.Unit=document.Database.Insunits+"³";Locate(row,polygon[0],key);plan.Rows.Add(row);}}}catch(Exception ex){plan.Rows.Add(Row(key,key,status:"Not checked",details:ex.Message));}
   }
  }
  void PreviewSurfaceComparison(Transaction tr,WorkflowPlan plan,Action<WorkflowProgress> progress)
  {
   if(plan.Request.Sources.Count!=1)throw new ArgumentException("Select exactly one comparison boundary.");if(plan.Request.Text("Surface")==plan.Request.Text("Surface2"))throw new ArgumentException("Choose two different surfaces.");var before=Surface(tr,plan.Request.Text("Surface"));var after=Surface(tr,plan.Request.Text("Surface2"));var polygon=Polygon(tr,plan.Request.Sources[0]);double spacing=plan.Request.Number("Spacing",5),threshold=plan.Request.Number("Threshold",.05);WorkflowMath.Positive(spacing,"Grid spacing");WorkflowMath.Positive(threshold,"Change threshold",true);double minX=polygon.Min(p=>p.X),minY=polygon.Min(p=>p.Y),maxX=polygon.Max(p=>p.X),maxY=polygon.Max(p=>p.Y);double countX=Math.Ceiling((maxX-minX)/spacing),countY=Math.Ceiling((maxY-minY)/spacing);if(!WorkflowMath.Finite(countX)||!WorkflowMath.Finite(countY)||countX>20000||countY>20000)throw new ArgumentException("Grid is too large. Increase spacing.");int nx=(int)countX,ny=(int)countY;if((long)nx*ny>20000)throw new ArgumentException("Grid exceeds 20,000 cells. Increase spacing or select a smaller boundary.");int done=0;
   for(int y=0;y<ny;y++)for(int x=0;x<nx;x++)
   {
    double px=minX+(x+.5)*spacing,py=minY+(y+.5)*spacing;if(!WorkflowMath.Inside(polygon,px,py))continue;var row=Row(x+":"+y,"Grid "+x+","+y);row.X=px;row.Y=py;
    try{double a=before.FindElevationAtXY(px,py),b=after.FindElevationAtXY(px,py),delta=b-a;if(!WorkflowMath.Finite(a)||!WorkflowMath.Finite(b)||!WorkflowMath.Finite(delta))throw new ArgumentException("Non-finite surface elevation.");row.Before=a.ToString("F3");row.After=b.ToString("F3");row.Quantity=delta;row.Unit=document.Database.Insunits.ToString();row.Z=b;row.Status=Math.Abs(delta)>threshold?"Changed":"Within tolerance";row.Details="Current minus base at sample centre; not a continuous surface-difference or volume certification.";row.Data["BaseZ"]=WorkflowMath.N(a);row.Data["CurrentZ"]=WorkflowMath.N(b);}catch(Exception ex){row.Status="Not checked";row.Details="Missing/outside surface coverage: "+ex.Message;}row.Include=false;plan.Rows.Add(row);if(++done%100==0)Tick(progress,"Comparing surface samples",done,nx*ny);
   }
   if(done==0)throw new ArgumentException("No grid centres lie inside this boundary. Reduce spacing.");
  }
  void PreviewSurfaceQuality(Transaction tr,WorkflowPlan plan,Action<WorkflowProgress> progress)
  {
   double edgeLimit=plan.Request.Number("Edge",50),slopeLimit=plan.Request.Number("Slope",100),areaLimit=plan.Request.Number("Area",.000001);WorkflowMath.Positive(edgeLimit,"Edge limit");WorkflowMath.Positive(slopeLimit,"Slope limit",true);WorkflowMath.Positive(areaLimit,"Area limit");foreach(string key in plan.Request.Sources)
   {
    var surface=Get<TinSurface>(tr,key);int n=0,flags=0;foreach(TinSurfaceTriangle triangle in surface.GetTriangles(false))
    {
     if(++n>250000)throw new ArgumentException("Surface exceeds the 250,000-visible-triangle screening cap. Review a smaller surface copy/region.");var a=W(triangle.Vertex1.Location);var b=W(triangle.Vertex2.Location);var c=W(triangle.Vertex3.Location);var u=b-a;var v=c-a;double cx=u.Y*v.Z-u.Z*v.Y,cy=u.Z*v.X-u.X*v.Z,cz=u.X*v.Y-u.Y*v.X,area=Math.Abs(cz)/2,longest=Math.Max((a-b).Length,Math.Max((b-c).Length,(c-a).Length)),slope=Math.Abs(cz)>1e-12?Math.Sqrt(cx*cx+cy*cy)/Math.Abs(cz)*100:double.PositiveInfinity;var messages=new List<string>();if(longest>edgeLimit)messages.Add("Long edge");if(area<areaLimit)messages.Add("Near-zero XY area");if(slope>slopeLimit)messages.Add("Steep triangle");
     if(messages.Count>0){var row=Row(key+":"+n,surface.Name+" / triangle "+n,status:"Review",details:string.Join("; ",messages)+". Edge "+longest.ToString("F3")+", slope "+slope.ToString("F3")+"%, XY area "+area.ToString("F6")+". This can be valid project geometry.");row.Quantity=longest;row.Unit=document.Database.Insunits.ToString();Locate(row,(a+b+c)*(1.0/3),key);plan.Rows.Add(row);flags++;if(plan.Rows.Count>20000)throw new ArgumentException("Too many flagged triangles. Adjust thresholds or select a smaller surface.");}if(n%1000==0)Tick(progress,"Screening visible TIN triangles",n,0,true);
    }
    plan.Rows.Add(Row(key+":summary",surface.Name,status:flags==0?"No flags":"Summary",details:n+" visible triangles screened; "+flags+" flagged. Invisible triangles, topology, holes and breakline crossings are not certified."));
   }
  }
 }
}


