using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.Civil.ApplicationServices;
using Autodesk.Civil.DatabaseServices;
using Autodesk.Civil.DatabaseServices.Styles;
using CadApp=Autodesk.AutoCAD.ApplicationServices.Application;
using CivilEntity=Autodesk.Civil.DatabaseServices.Entity;
using CadEntity=Autodesk.AutoCAD.DatabaseServices.Entity;
using Surface=Autodesk.Civil.DatabaseServices.Surface;

namespace CivilPro.BatchAnnotation
{
    /// <summary>All Autodesk calls are synchronous on the host UI thread. Never pump DoEvents in a transaction.</summary>
    public sealed class BatchAnnotationService
    {
        private readonly Document document;private readonly int thread=System.Threading.Thread.CurrentThread.ManagedThreadId;
        private readonly Dictionary<string,ObjectId> objects=new Dictionary<string,ObjectId>();
        private readonly Dictionary<string,string> styleGroups=new Dictionary<string,string>();
        private sealed class Anchor {public double Ratio;public Point2d Location;}
        private readonly Dictionary<string,List<Anchor>> anchors=new Dictionary<string,List<Anchor>>();
        private readonly Dictionary<string,List<Anchor>> terrainAnchors=new Dictionary<string,List<Anchor>>();
        private bool terrainScanned;
        private void ClearAnchors(){anchors.Clear();terrainAnchors.Clear();terrainScanned=false;}
        private BatchPlan activePlan;private ObjectId previewLayer;
        public BatchAnnotationService(Document document){this.document=document;}
        private void Check(){if(CadApp.DocumentManager.MdiActiveDocument!=document||thread!=System.Threading.Thread.CurrentThread.ManagedThreadId)throw new InvalidOperationException("Return to the original drawing, then refresh this tool.");if(!string.IsNullOrEmpty(document.CommandInProgress)&&!string.Equals(document.CommandInProgress,"CIVILPRO_BATCHANNOTATION",StringComparison.OrdinalIgnoreCase)&&!string.Equals(document.CommandInProgress,"MYTOOLS_BATCHANNOTATION",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Finish the active drawing command first.");if(!document.Database.TileMode)throw new InvalidOperationException("Switch to the Model tab before using Batch Annotation.");}
        private static bool Valid(ObjectId id)=>!id.IsNull&&id.IsValid&&!id.IsErased;
        private string Key(ObjectId id){if(!Valid(id))throw new InvalidOperationException("Invalid object ID.");string key=id.Handle.ToString();objects[key]=id;return key;}
        private ObjectId Id(string key){if(string.IsNullOrEmpty(key)||!objects.TryGetValue(key,out var id)||!Valid(id))throw new InvalidOperationException("Object/style changed; refresh and preview again.");return id;}
        private static string Block(CivilEntity entity,Transaction tr)
        {
            if(entity.IsReferenceObject||entity.IsReferenceSubObject)return "Referenced objects excluded";
            if(((LayerTableRecord)tr.GetObject(entity.LayerId,OpenMode.ForRead)).IsLocked)return "Source layer locked";
            if(entity is Structure s&&s.PartType==PartType.StructNull)return "Non-physical null structure";
            if(entity is Surface surface&&surface.IsVolumeSurface)return "Volume surfaces excluded";
            return null;
        }
        public BatchCatalog Scan()
        {
            Check();activePlan=null;objects.Clear();styleGroups.Clear();var c=new BatchCatalog();
            using(document.LockDocument())using(var tr=document.Database.TransactionManager.StartTransaction())
            {
                var civil=CivilDocument.GetCivilDocument(document.Database);var root=civil.Styles.LabelStyles;
                var layers=(LayerTable)tr.GetObject(document.Database.LayerTableId,OpenMode.ForRead);foreach(ObjectId id in layers){var layer=(LayerTableRecord)tr.GetObject(id,OpenMode.ForRead);if(!layer.IsLocked&&!layer.IsOff&&!layer.IsFrozen&&!layer.IsDependent)c.Layers.Add(layer.Name);}
                Action<string,StyleCollectionBase> addStyles=(group,styles)=>{try{for(int i=0;i<styles.Count;i++)AddStyle(c,group,styles[i],tr,new HashSet<ObjectId>());}catch(Exception ex){c.Notes.Add(group+" styles: "+ex.Message);}};
                addStyles("Pipe Networks",root.PipeLabelStyles.PlanProfileLabelStyles);addStyles("Structures",root.StructureLabelStyles.LabelStyles);
                addStyles("Pressure Pipe Networks",root.GetPressurePipeLabelStyles().PlanProfileLabelStyles);addStyles("Fittings",root.GetPressureFittingLabelStyles().LabelStyles);addStyles("Appurtenances",root.GetPressureAppurtenanceLabelStyles().LabelStyles);
                addStyles("Grading",root.GeneralLineLabelStyles);addStyles("Grading curve",root.GeneralCurveLabelStyles);addStyles("Spot elevation",root.SurfaceLabelStyles.SpotElevationLabelStyles);addStyles("Slope",root.SurfaceLabelStyles.SlopeLabelStyles);addStyles("Marker",civil.Styles.MarkerStyles);
                Action<ObjectId,string,string> add=(id,type,parent)=>{try{var e=(CivilEntity)tr.GetObject(id,OpenMode.ForRead);string key=Key(id);if(!c.Elements.Any(x=>x.Key==key&&x.Type==type))c.Elements.Add(new BatchElement{Key=key,Name=e.Name,Type=type,Parent=parent,Problem=Block(e,tr)});}catch(Exception ex){c.Notes.Add(type+" object inventory: "+ex.Message);}};
                foreach(ObjectId id in civil.GetPipeNetworkIds())try{var n=(Network)tr.GetObject(id,OpenMode.ForRead);foreach(ObjectId p in n.GetPipeIds())add(p,"Pipe Networks",n.Name);foreach(ObjectId s in n.GetStructureIds())add(s,"Structures",n.Name);}catch(Exception ex){c.Notes.Add("Gravity network: "+ex.Message);}
                foreach(ObjectId id in civil.GetPressurePipeNetworkIds())try{var n=(PressurePipeNetwork)tr.GetObject(id,OpenMode.ForRead);foreach(ObjectId p in n.GetPipeIds())add(p,"Pressure Pipe Networks",n.Name);foreach(ObjectId p in n.GetFittingIds())add(p,"Fittings",n.Name);foreach(ObjectId p in n.GetAppurtenanceIds())add(p,"Appurtenances",n.Name);}catch(Exception ex){c.Notes.Add("Pressure network: "+ex.Message);}
                foreach(ObjectId id in civil.GetSurfaceIds())add(id,"Surfaces","Terrain surface");
                foreach(ObjectId id in civil.CorridorCollection)try{var corridor=(Corridor)tr.GetObject(id,OpenMode.ForRead);foreach(CorridorSurface s in corridor.CorridorSurfaces)if(Valid(s.SurfaceId))add(s.SurfaceId,"Corridor",corridor.Name+" / "+s.Name);}catch(Exception ex){c.Notes.Add("Corridor surfaces: "+ex.Message);}
                var bt=(BlockTable)tr.GetObject(document.Database.BlockTableId,OpenMode.ForRead);var model=(BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace],OpenMode.ForRead);
                foreach(ObjectId id in model)try{if(tr.GetObject(id,OpenMode.ForRead) is FeatureLine)add(id,"Grading","Feature line: user identifies grading purpose");}catch(Exception ex){c.Notes.Add("Feature line inventory: "+ex.Message);}
            }
            c.Notes.Add("Plan/model-space labels only. Grading = selected feature-line segments, not grading-face labels. Corridor = existing corridor surface labels, not code-point/link labels. Styles come from this DWG; no universal standard is assumed.");
            return c;
        }
        private void AddStyle(BatchCatalog c,string group,ObjectId id,Transaction tr,HashSet<ObjectId> seen)
        {
            if(!seen.Add(id))throw new InvalidOperationException("Circular style hierarchy");var style=(StyleBase)tr.GetObject(id,OpenMode.ForRead);string key=Key(id);styleGroups[key]=group;if(!c.Styles.Any(s=>s.Key==key&&s.Group==group))c.Styles.Add(new BatchStyle{Key=key,Group=group,Name=style.Name});
            if(style is LabelStyle l)for(int i=0;i<l.ChildrenCount;i++)AddStyle(c,group,l[i],tr,seen);
        }
        private static string Stamp(CivilEntity e)
        {
            var b=e.GeometricExtents;var values=new List<double>{b.MinPoint.X,b.MinPoint.Y,b.MinPoint.Z,b.MaxPoint.X,b.MaxPoint.Y,b.MaxPoint.Z};
            if(e is Pipe p){values.AddRange(new[]{p.StartPoint.X,p.StartPoint.Y,p.StartPoint.Z,p.EndPoint.X,p.EndPoint.Y,p.EndPoint.Z,p.Length3D});}
            if(e is PressurePipe q){values.AddRange(new[]{q.StartPoint.X,q.StartPoint.Y,q.StartPoint.Z,q.EndPoint.X,q.EndPoint.Y,q.EndPoint.Z,q.Length3DCenterToCenter});}
            if(e is FeatureLine f){foreach(Point3d pt in f.GetPoints(Autodesk.Civil.FeatureLinePointType.AllPoints))values.AddRange(new[]{pt.X,pt.Y,pt.Z});for(int i=0;i<f.PIPointsCount-(f.Closed?0:1);i++)values.Add(f.GetBulge(i));}
            return e.LayerId.Handle+"|"+e.StyleId.Handle+"|"+string.Join(";",values.Select(v=>v.ToString("R",CultureInfo.InvariantCulture)));
        }
        public BatchPlan Preview(BatchOptions options)
        {
            Check();options.Validate();activePlan=null;ClearAnchors();var plan=new BatchPlan{Options=options};
            using(document.LockDocument())using(var tr=document.Database.TransactionManager.StartTransaction())
            {
                ValidateStyles(options,tr);previewLayer=ValidateLayer(options,tr);
                foreach(string key in options.Elements)
                {
                    var e=(CivilEntity)tr.GetObject(Id(key),OpenMode.ForRead);string problem=Block(e,tr);if(!Matches(e,options.Type))throw new InvalidOperationException("Selected type changed; refresh.");
                    if(problem!=null){plan.Rows.Add(new BatchPlacement{Element=key,Name=e.Name,Type=options.Type,Status=problem});continue;}
                    string stamp=Stamp(e);
                    if(BatchTypes.Terrain(options.Type))
                    {
                        var s=(Surface)e;var b=s.GeometricExtents;foreach(var xy in BatchPlanner.Grid(b.MinPoint.X,b.MinPoint.Y,b.MaxPoint.X,b.MaxPoint.Y,options.Spacing,options.Limit))
                        {
                            var row=new BatchPlacement{Element=key,Name=e.Name,Type=options.Type,X=xy.Item1,Y=xy.Item2,GeometryStamp=stamp};
                            try{row.Z=s.FindElevationAtXY(row.X,row.Y);row.Status=Existing(e,row,options,tr)?"Existing label skipped":"Ready";}catch(Autodesk.Civil.PointNotOnEntityException){row.Status="Outside terrain / surface hole";}
                            row.Include=row.Status=="Ready";plan.Rows.Add(row);GuardLimit(plan);
                        }
                    }
                    else
                    {
                        int count=e is FeatureLine f?f.PIPointsCount-(f.Closed?0:1):1;
                        for(int i=0;i<count;i++)
                        {
                            var b=e.GeometricExtents;var row=new BatchPlacement{Element=key,Name=e.Name,Type=options.Type,Ratio=i+options.Ratio,X=(b.MinPoint.X+b.MaxPoint.X)/2,Y=(b.MinPoint.Y+b.MaxPoint.Y)/2,Z=(b.MinPoint.Z+b.MaxPoint.Z)/2,GeometryStamp=stamp};
                            if(e is Structure s){row.X=s.Position.X+options.OffsetX;row.Y=s.Position.Y+options.OffsetY;row.Z=s.Position.Z;}
                            row.Status=Existing(e,row,options,tr)?"Existing label skipped":"Ready";row.Include=row.Status=="Ready";plan.Rows.Add(row);GuardLimit(plan);
                        }
                    }
                }
            }
            if(options.AvoidOverlaps&&options.ArrangeExisting)
            using(document.LockDocument())using(var tr=document.Database.TransactionManager.StartTransaction())
            {
                var chosen=new HashSet<ObjectId>(options.Elements.Select(Id));var bt=(BlockTable)tr.GetObject(document.Database.BlockTableId,OpenMode.ForRead);var model=(BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace],OpenMode.ForRead);
                foreach(ObjectId id in model)
                {
                    var label=tr.GetObject(id,OpenMode.ForRead) as Label;if(label==null||!chosen.Contains(label.FeatureId)||!LabelType(label,options))continue;
                    var source=(CivilEntity)tr.GetObject(label.FeatureId,OpenMode.ForRead);var position=label.LabelLocation;string blocked=Block(source,tr)??Block(label,tr);
                    var row=new BatchPlacement{Element=Key(source.ObjectId),Name=source.Name,Type=options.Type,ExistingLabel=Key(id),ExistingStamp=LabelStamp(label),GeometryStamp=Stamp(source),X=position.X,Y=position.Y,Z=position.Z};
                    row.Status=blocked??(label.Pinned?"Existing label pinned":!label.AllowsDragging?"Existing label not draggable":"Ready");row.Include=row.Status=="Ready";plan.Rows.Add(row);GuardLimit(plan);
                }
            }
            activePlan=plan;return plan;
        }
        private static bool LabelType(Label l,BatchOptions o)=>o.Type=="Pipe Networks"?l is PipeLabel:o.Type=="Pressure Pipe Networks"?l is PressurePipeLabel:o.Type=="Structures"?l is StructureLabel:o.Type=="Fittings"?l is PressureFittingLabel:o.Type=="Appurtenances"?l is PressureAppurtenanceLabel:o.Type=="Grading"?l is GeneralSegmentLabel:o.Mode=="Slope"?l is SurfaceSlopeLabel:l is SurfaceElevationLabel;
        private static string LabelStamp(Label l)=>l.FeatureId.Handle+"|"+l.StyleId.Handle+"|"+l.LayerId.Handle+"|"+l.Pinned+"|"+l.LabelLocation.ToString()+"|"+l.DraggedOffset.ToString();
        private static void GuardLimit(BatchPlan plan){if(plan.Rows.Count>plan.Options.Limit)throw new InvalidOperationException("Preview exceeds the total batch limit. Select fewer objects or increase terrain spacing.");}
        private static bool Matches(CivilEntity e,string type)=>type=="Pipe Networks"?e is Pipe:type=="Pressure Pipe Networks"?e is PressurePipe:type=="Structures"?e is Structure:type=="Appurtenances"?e is PressureAppurtenance:type=="Fittings"?e is PressureFitting:type=="Grading"?e is FeatureLine:e is Surface;
        private void ValidateStyles(BatchOptions o,Transaction tr)
        {
            Action<string,string> category=(key,expected)=>{if(!styleGroups.TryGetValue(key??"",out var group)||group!=expected)throw new InvalidOperationException("Choose a compatible "+expected+" style, then preview again.");};
            category(o.Style,BatchTypes.StyleGroup(o.Type,o.Mode));if(o.Type=="Grading")category(o.CurveStyle,"Grading curve");if(BatchTypes.Terrain(o.Type)&&o.Mode=="Spot elevation")category(o.Marker,"Marker");
            foreach(var key in new[]{o.Style,o.CurveStyle,o.Marker}.Where(k=>!string.IsNullOrEmpty(k)))if(!(tr.GetObject(Id(key),OpenMode.ForRead) is StyleBase))throw new InvalidOperationException("Invalid style.");
        }
        private ObjectId ValidateLayer(BatchOptions o,Transaction tr)
        {
            var lt=(LayerTable)tr.GetObject(document.Database.LayerTableId,OpenMode.ForRead);string name=string.IsNullOrWhiteSpace(o.Layer)?((LayerTableRecord)tr.GetObject(document.Database.Clayer,OpenMode.ForRead)).Name:o.Layer;
            if(!lt.Has(name))throw new InvalidOperationException("Choose an existing label layer.");var l=(LayerTableRecord)tr.GetObject(lt[name],OpenMode.ForRead);if(l.IsLocked||l.IsOff||l.IsFrozen||l.IsDependent)throw new InvalidOperationException("Output layer must be local, unlocked, on and thawed.");return l.ObjectId;
        }
        private static ObjectIdCollection Labels(CivilEntity e)=>e is Pipe?PipeLabel.GetAvailableLabelIds(e.ObjectId):e is Structure?StructureLabel.GetAvailableLabelIds(e.ObjectId):e is PressurePipe?PressurePipeLabel.GetAvailableLabelIds(e.ObjectId):e is PressureFitting?PressureFittingLabel.GetAvailableLabelIds(e.ObjectId):e is PressureAppurtenance?PressureAppurtenanceLabel.GetAvailableLabelIds(e.ObjectId):e is FeatureLine?GeneralSegmentLabel.GetAvailableLabelIds(e.ObjectId):SurfaceElevationLabel.GetAvailableSurfaceElevationLabelIds(e.ObjectId);
        private bool Existing(CivilEntity e,BatchPlacement row,BatchOptions o,Transaction tr)
        {
            if(!o.SkipExisting)return false;
            if(e is Surface)
            {
                // One model-space scan per preview/apply, not once per grid point.
                if(!terrainScanned)
                {
                    var bt=(BlockTable)tr.GetObject(document.Database.BlockTableId,OpenMode.ForRead);var model=(BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace],OpenMode.ForRead);
                    foreach(ObjectId id in model)
                    {
                        var label=tr.GetObject(id,OpenMode.ForRead) as Label;if(!(label is SurfaceSlopeLabel)&&!(label is SurfaceElevationLabel))continue;
                        string key=label.FeatureId.Handle+"|"+(label is SurfaceSlopeLabel?"Slope":"Spot elevation");if(!terrainAnchors.TryGetValue(key,out var list))terrainAnchors[key]=list=new List<Anchor>();
                        list.Add(new Anchor{Location=label is SurfaceSlopeLabel slope?slope.Location:((SurfaceElevationLabel)label).Location});
                    }
                    terrainScanned=true;
                }
                return terrainAnchors.TryGetValue(e.Handle+"|"+o.Mode,out var locations)&&locations.Any(p=>p.Location.GetDistanceTo(new Point2d(row.X,row.Y))<=o.DuplicateTolerance);
            }
            string feature=e.Handle.ToString();if(!anchors.TryGetValue(feature,out var existing))
            {
                anchors[feature]=existing=new List<Anchor>();foreach(ObjectId id in Labels(e))
                {
                    var l=(Label)tr.GetObject(id,OpenMode.ForRead);double ratio=e is Structure?0:l is PipeLabel a?a.Ratio:l is PressurePipeLabel b?b.Ratio:l is PressureFittingLabel c?c.Ratio:l is PressureAppurtenanceLabel d?d.Ratio:((GeneralSegmentLabel)l).Ratio;
                    existing.Add(new Anchor{Ratio=ratio});
                }
            }
            return e is Structure?existing.Count>0:existing.Any(a=>Math.Abs(a.Ratio-row.Ratio)<=1e-6);
        }
        public int Apply(BatchPlan plan,IList<BatchPlacement> selected,Action<string,int,int,TimeSpan> progress)
        {
            Check();if(!ReferenceEquals(plan,activePlan))throw new InvalidOperationException("This preview is stale or already applied. Preview again.");BatchPlanner.ValidateChecked(plan,selected);ClearAnchors();var watch=Stopwatch.StartNew();int count=0;
            using(document.LockDocument())using(var tr=document.Database.TransactionManager.StartTransaction())
            {
                ValidateStyles(plan.Options,tr);var layer=ValidateLayer(plan.Options,tr);if(layer!=previewLayer)throw new InvalidOperationException("The current output layer changed after preview. Preview again.");var o=plan.Options;
                // Validate the entire checked batch before the first native Create.
                foreach(var row in selected){var e=(CivilEntity)tr.GetObject(Id(row.Element),OpenMode.ForRead);if(Block(e,tr)!=null||!Matches(e,o.Type)||Stamp(e)!=row.GeometryStamp||(string.IsNullOrEmpty(row.ExistingLabel)&&Existing(e,row,o,tr)))throw new InvalidOperationException("Object/layer/labels changed since preview: "+row.Name+". Preview again.");if(!string.IsNullOrEmpty(row.ExistingLabel)){var l=(Label)tr.GetObject(Id(row.ExistingLabel),OpenMode.ForRead);if(!o.AvoidOverlaps||!o.ArrangeExisting||Block(l,tr)!=null||l.Pinned||!l.AllowsDragging||LabelStamp(l)!=row.ExistingStamp)throw new InvalidOperationException("Existing label changed or is protected. Preview again.");}else if(e is Surface s&&Math.Abs(s.FindElevationAtXY(row.X,row.Y)-row.Z)>1e-8)throw new InvalidOperationException("Surface elevation changed. Preview again.");}
                var created=new List<Tuple<ObjectId,BatchPlacement>>();
                var existing=selected.Where(r=>!string.IsNullOrEmpty(r.ExistingLabel)).Select(r=>Tuple.Create(Id(r.ExistingLabel),r)).ToList();
                var existingState=existing.ToDictionary(x=>x.Item1,x=>{var l=(Label)tr.GetObject(x.Item1,OpenMode.ForRead);return Tuple.Create(l.FeatureId,l.StyleId,l.LayerId);});
                foreach(var row in selected)
                {
                    if(!string.IsNullOrEmpty(row.ExistingLabel))continue;
                    var e=(CivilEntity)tr.GetObject(Id(row.Element),OpenMode.ForRead);ObjectId style=Id(o.Style),labelId;var direction=new Vector3d(Math.Cos(o.DirectionDegrees*Math.PI/180),Math.Sin(o.DirectionDegrees*Math.PI/180),0);
                    if(e is Pipe)labelId=PipeLabel.Create(e.ObjectId,row.Ratio,style);
                    else if(e is PressurePipe)labelId=PressurePipeLabel.Create(e.ObjectId,row.Ratio,style);
                    else if(e is Structure)labelId=StructureLabel.Create(e.ObjectId,style,new Point3d(row.X,row.Y,row.Z));
                    else if(e is PressureFitting)labelId=PressureFittingLabel.Create(e.ObjectId,style,row.Ratio,direction);
                    else if(e is PressureAppurtenance)labelId=PressureAppurtenanceLabel.Create(e.ObjectId,style,row.Ratio,direction);
                    else if(e is FeatureLine)labelId=GeneralSegmentLabel.Create(e.ObjectId,row.Ratio,style,Id(o.CurveStyle));
                    else if(o.Mode=="Slope")labelId=SurfaceSlopeLabel.Create(e.ObjectId,new Point2d(row.X,row.Y),style);
                    else labelId=SurfaceElevationLabel.Create(e.ObjectId,new Point2d(row.X,row.Y),style,Id(o.Marker));
                    if(!Valid(labelId))throw new InvalidOperationException("Autodesk returned an invalid label ID.");var l=(Label)tr.GetObject(labelId,OpenMode.ForWrite);l.LayerId=layer;created.Add(Tuple.Create(labelId,row));progress?.Invoke("Creating native labels — cancellation unavailable inside transaction",++count,selected.Count,watch.Elapsed);
                }
                LabelCollisionService.Arrange(document.Database,tr,created.Concat(existing).ToList(),plan,progress,watch);
                foreach(var item in existingState){var l=(Label)tr.GetObject(item.Key,OpenMode.ForRead);if(l.FeatureId!=item.Value.Item1||l.StyleId!=item.Value.Item2||l.LayerId!=item.Value.Item3||l.Pinned)throw new InvalidOperationException("Existing label identity/style/layer/pin changed; batch aborted.");}
                progress?.Invoke("Verifying labels and source geometry; committing batch",count,selected.Count,watch.Elapsed);
                foreach(var item in created){var l=(Label)tr.GetObject(item.Item1,OpenMode.ForRead);if(l.FeatureId!=Id(item.Item2.Element)||l.LayerId!=layer)throw new InvalidOperationException("Created label ownership/layer verification failed.");if(l is GeneralSegmentLabel seg){if(seg.LineLabelStyleId!=Id(o.Style)||seg.CurveLabelStyleId!=Id(o.CurveStyle))throw new InvalidOperationException("Feature-line label style verification failed.");}else if(l.StyleId!=Id(o.Style))throw new InvalidOperationException("Created label style verification failed.");}
                foreach(var row in selected){var e=(CivilEntity)tr.GetObject(Id(row.Element),OpenMode.ForRead);if(Stamp(e)!=row.GeometryStamp)throw new InvalidOperationException("Source geometry/settings changed during label creation; batch aborted.");}
                tr.Commit();activePlan=null;
            }
            try{document.Editor.Regen();}catch(Exception ex){document.Editor.WriteMessage("\n[CivilPro] Labels committed; refresh display: "+ex.Message);}
            return count; // Drawing is deliberately not saved.
        }
    }
}
