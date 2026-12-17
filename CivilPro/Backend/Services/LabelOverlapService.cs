using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.Civil.DatabaseServices;
using Autodesk.Civil.ApplicationServices;
using CivilPro.BatchAnnotation;
using CadEntity = Autodesk.AutoCAD.DatabaseServices.Entity;
using CadApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace CivilPro.LabelOverlap
{
    // All native operations are synchronous on the host UI thread. Preview trials
    // are rolled back; no DoEvents or background-thread database access is used.
    public sealed class LabelOverlapService:IDisposable
    {
        private readonly Document document;
        private readonly Database database;
        private readonly int uiThread=System.Threading.Thread.CurrentThread.ManagedThreadId;
        private long revision,catalogRevision;
        private int ownWork;
        private bool disposed;
        private readonly HashSet<ObjectId> selectedItems;
        private readonly List<OverlapElement> catalog=new List<OverlapElement>();
        private readonly Dictionary<string,List<ObjectId>> catalogLabels=new Dictionary<string,List<ObjectId>>();
        private readonly Dictionary<ObjectId,ObjectId> catalogSources=new Dictionary<ObjectId,ObjectId>();
        private OverlapPlan activePlan;
        public int SelectedCount => selectedItems.Count;
        public LabelOverlapService(Document document)
        {
            this.document = document;
            database=document.Database;
            this.selectedItems = new HashSet<ObjectId>();
            database.ObjectModified+=OnObjectChanged;database.ObjectAppended+=OnObjectChanged;
            database.ObjectReappended+=OnObjectChanged;database.ObjectUnappended+=OnObjectChanged;
            database.ObjectErased+=OnObjectErased;
        }
        private void OnObjectChanged(object sender,ObjectEventArgs e){if(ownWork==0)System.Threading.Interlocked.Increment(ref revision);}
        private void OnObjectErased(object sender,ObjectErasedEventArgs e){if(ownWork==0)System.Threading.Interlocked.Increment(ref revision);}
        public LabelWindowContext WindowContext()
        {
            var state=new LabelWindowContext{Revision=System.Threading.Interlocked.Read(ref revision)};
            if(disposed){state.Message="This drawing session has closed.";return state;}
            if(System.Threading.Thread.CurrentThread.ManagedThreadId!=uiThread){state.Message="Drawing operations must run on the host UI thread.";return state;}
            try
            {
                if(CadApp.DocumentManager.MdiActiveDocument!=document){state.OtherDrawing=true;state.Message="Return to the drawing where Label Overlapper was opened, or close this window and reopen it in the current drawing.";return state;}
                if(!string.IsNullOrEmpty(document.CommandInProgress)&&!string.Equals(document.CommandInProgress,"CIVILPRO_LABELOVERLAPPER",StringComparison.OrdinalIgnoreCase)){state.Message="Finish or cancel the active drawing command before using Refresh, Preview or Apply.";return state;}
                if(document.IsReadOnly){state.Message="The original drawing must be writable.";return state;}
                if(!database.TileMode){state.Message="Switch to the Model tab to use Label Overlapper.";return state;}
                state.Available=true;return state;
            }
            catch(Autodesk.AutoCAD.Runtime.Exception){state.OtherDrawing=true;state.Message="Drawing is temporarily unavailable. Close and reopen Label Overlapper when the drawing is ready.";return state;}
            catch(ObjectDisposedException){state.OtherDrawing=true;state.Message="Drawing session ended. Close and reopen Label Overlapper in an active drawing.";return state;}
        }
        private IDisposable BeginOwnWork(){ownWork++;return new WorkScope(()=>ownWork--);}
        private sealed class WorkScope:IDisposable
        {
            private Action end;public WorkScope(Action end){this.end=end;}public void Dispose(){var action=end;end=null;action?.Invoke();}
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;activePlan=null;
            if(database.IsDisposed)return;
            database.ObjectModified-=OnObjectChanged;database.ObjectAppended-=OnObjectChanged;
            database.ObjectReappended-=OnObjectChanged;database.ObjectUnappended-=OnObjectChanged;
            database.ObjectErased-=OnObjectErased;
        }
        private bool InScope(Label label) => LabelMoveScope.Includes(selectedItems,label.ObjectId,label.FeatureId);
        public List<OverlapElement> ScanCatalog()
        {
            Check();catalog.Clear();catalogLabels.Clear();catalogSources.Clear();selectedItems.Clear();activePlan=null;
            using(document.LockDocument())using(var tr=document.Database.TransactionManager.StartTransaction())
            {
                var corridorSurfaces=new HashSet<ObjectId>();
                var civil=CivilDocument.GetCivilDocument(document.Database);
                foreach(ObjectId id in civil.CorridorCollection)
                {
                    var corridor=tr.GetObject(id,OpenMode.ForRead) as Corridor;
                    if(corridor!=null)foreach(CorridorSurface surface in corridor.CorridorSurfaces)
                        if(!surface.SurfaceId.IsNull)corridorSurfaces.Add(surface.SurfaceId);
                }
                foreach(var e in Annotations(document.Database,tr))
                {
                    var label=e as Label;ObjectId sourceId=e.ObjectId;string name=e.GetType().Name+" ["+e.Handle+"]";
                    Autodesk.Civil.DatabaseServices.Entity source=null;
                    if(label!=null&&!label.FeatureId.IsNull&&label.FeatureId.IsValid&&!label.FeatureId.IsErased)
                    {
                        sourceId=label.FeatureId;source=tr.GetObject(sourceId,OpenMode.ForRead) as Autodesk.Civil.DatabaseServices.Entity;
                        if(source!=null)try{name=source.Name+" ["+source.Handle+"]";}catch{name=source.GetType().Name+" ["+source.Handle+"]";}
                    }
                    string category=e is PipeLabel?"Pipe Networks":e is PressurePipeLabel?"Pressure Pipe Networks":e is StructureLabel?"Structures":e is PressureAppurtenanceLabel?"Appurtenances":e is PressureFittingLabel?"Fittings":e is GeneralSegmentLabel&&source is FeatureLine?"Grading":(e is SurfaceElevationLabel||e is SurfaceSlopeLabel)?(corridorSurfaces.Contains(sourceId)?"Corridor":"Surfaces"):label!=null?"Other Civil labels":"Other annotation / grouped labels";
                    string key=category+"|"+sourceId.Handle;
                    var entry=catalog.FirstOrDefault(x=>x.Key==key);
                    if(entry==null){entry=new OverlapElement{Key=key,Category=category,Name=name};catalog.Add(entry);catalogLabels[key]=new List<ObjectId>();}
                    catalogLabels[key].Add(e.ObjectId);entry.LabelCount++;
                    if(label!=null)catalogSources[e.ObjectId]=label.FeatureId;
                }
            }
            catalogRevision=System.Threading.Interlocked.Read(ref revision);return catalog.OrderBy(x=>x.Name).ToList();
        }
        public void SetScope(string category,IEnumerable<string> keys)
        {
            Check();activePlan=null;selectedItems.Clear();
            if(catalogRevision!=System.Threading.Interlocked.Read(ref revision))throw new InvalidOperationException("Drawing changed since the element list was loaded. Refresh drawing and preview again.");
            var entries=OverlapCategories.CheckedEntries(category,keys,catalog);
            using(document.LockDocument())using(var tr=document.Database.TransactionManager.StartTransaction())
            foreach(var entry in entries)
            {
                foreach(var id in catalogLabels[entry.Key])
                {
                    if(id.IsErased||!id.IsValid)throw new InvalidOperationException("A catalog label changed. Refresh drawing.");
                    var label=tr.GetObject(id,OpenMode.ForRead) as Label;
                    if(label!=null&&(!catalogSources.TryGetValue(id,out var source)||source!=label.FeatureId))throw new InvalidOperationException("Label ownership changed. Refresh drawing.");
                    selectedItems.Add(id);
                }
            }
        }
        private void Check()
        {
            var context=WindowContext();if(!context.Available)throw new InvalidOperationException(context.Message);
        }
        private static bool Annotation(CadEntity e) => e is LabelBase || e is DBText || e is MText || e is MLeader || e is Dimension;
        private static LabelBox Bounds(CadEntity e) { var b=e.GeometricExtents; return new LabelBox(b.MinPoint.X,b.MinPoint.Y,b.MaxPoint.X,b.MaxPoint.Y); }
        private static string Stamp(Label l) => l.LabelLocation+"|"+l.Dragged+"|"+l.Pinned+"|"+l.FeatureId+"|"+l.StyleId+"|"+l.LayerId+"|"+l.GeometricExtents.MinPoint+"|"+l.GeometricExtents.MaxPoint;
        private static List<CadEntity> Annotations(Database db, Transaction tr)
        {
            var bt=(BlockTable)tr.GetObject(db.BlockTableId,OpenMode.ForRead);
            var model=(BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace],OpenMode.ForRead);
            var result=new List<CadEntity>();
            foreach(ObjectId id in model) { var e=tr.GetObject(id,OpenMode.ForRead) as CadEntity; if(e!=null && Annotation(e)) result.Add(e); }
            return result;
        }
        public OverlapPlan Preview(double gap,double radius,Action<string,int,int,TimeSpan> progress,bool exactOffset=false,double offsetX=0,double offsetY=0)
        {
            activePlan=null;if(selectedItems.Count==0)throw new InvalidOperationException("Choose a category and check elements before previewing.");
            LabelOffsetSettings.Validate(exactOffset,offsetX,offsetY,radius);
            if(double.IsNaN(gap)||double.IsInfinity(gap)||gap<0)throw new ArgumentException("Use a finite nonnegative minimum gap.");
            Check();if(catalogRevision!=System.Threading.Interlocked.Read(ref revision))throw new InvalidOperationException("Drawing changed. Refresh drawing and preview again.");
            var watch=Stopwatch.StartNew();var plan=new OverlapPlan{Gap=gap,DrawingRevision=System.Threading.Interlocked.Read(ref revision)};
            using(BeginOwnWork())using(document.LockDocument()) using(var tr=document.Database.TransactionManager.StartTransaction())
            {
                var all=Annotations(document.Database,tr);
                if(all.Count>5000)throw new InvalidOperationException("More than 5,000 annotations found. Scan a smaller working drawing; this bounded solver does not truncate the model silently.");
                var boxes=new Dictionary<ObjectId,LabelBox>();
                foreach(var e in all) { try { boxes.Add(e.ObjectId,Bounds(e)); } catch { throw new InvalidOperationException("Annotation "+e.Handle+" has unavailable bounds. Regenerate the drawing before retrying; clearance cannot be verified."); } }
                var starting=new Dictionary<ObjectId,LabelBox>(boxes);
                int done=0,eligible=0;
                foreach(var e in all)
                {
                    var originalBox=boxes[e.ObjectId];var obstacles=boxes.Where(x=>x.Key!=e.ObjectId).Select(x=>x.Value).ToList();
                    if((exactOffset&&e is Label scoped&&InScope(scoped))||!LabelCollisionPlanner.Clear(originalBox,obstacles,gap))
                    {
                        var row=new OverlapMove{Id=e.ObjectId,Handle=e.Handle.ToString(),Type=e.GetType().Name,Layer=e.Layer,Status="Fixed obstacle: unsupported label/text type"};
                        plan.Rows.Add(row);
                        if(e is Label label)
                        {
                            row.Original=row.Target=label.LabelLocation;row.Stamp=Stamp(label);
                            var layer=(LayerTableRecord)tr.GetObject(label.LayerId,OpenMode.ForRead);
                            if(!InScope(label))
                                row.Status="Fixed obstacle: not selected and source object not selected";
                            else if(label.Pinned||!label.AllowsDragging||label.IsReferenceObject||layer.IsLocked||layer.IsOff||layer.IsFrozen)
                                row.Status="Skipped: pinned, referenced, non-draggable or protected layer";
                            else
                            {
                                eligible++;label.UpgradeOpen(); bool dragged=label.Dragged;bool found=false;
                                foreach(var offset in LabelOffsetSettings.Candidates(exactOffset,offsetX,offsetY,radius))
                                {
                                    var target=new Point3d(row.Original.X+offset.Item1,row.Original.Y+offset.Item2,row.Original.Z);
                                    try
                                    {
                                        label.LabelLocation=target;label.RecordGraphicsModified(true);var b=Bounds(label);
                                        bool changed=Math.Abs(b.MinX-originalBox.MinX)+Math.Abs(b.MinY-originalBox.MinY)+Math.Abs(b.MaxX-originalBox.MaxX)+Math.Abs(b.MaxY-originalBox.MaxY)>1e-8;
                                        // Exact offsets are tested together after all targets are placed,
                                        // so other moving labels do not remain false starting-position obstacles.
                                        if(changed&&label.LabelLocation.DistanceTo(target)<1e-7&&(exactOffset||LabelCollisionPlanner.Clear(b,obstacles,gap)))
                                        { row.Target=target;row.Include=true;row.Status="Ready";boxes[e.ObjectId]=b;found=true;break; }
                                    }
                                    catch(Autodesk.AutoCAD.Runtime.Exception) { }
                                    catch(InvalidOperationException) { }
                                    catch(ArgumentException) { }
                                }
                                if(!found)
                                {
                                    if(dragged)label.LabelLocation=row.Original;else label.ResetLocation();
                                    label.RecordGraphicsModified(true);row.Status=exactOffset?"Unresolved: requested offset rejected or native bounds stale":"Unresolved: no verified position within radius";
                                    boxes[e.ObjectId]=Bounds(label);
                                }
                            }
                        }
                    }
                    progress?.Invoke("Testing label positions (preview will roll back)",++done,all.Count,watch.Elapsed);
                }
                if(exactOffset)
                {
                    var moves=plan.Rows.Where(x=>x.Status=="Ready").ToList();
                    if(moves.Any(row=>!LabelCollisionPlanner.Clear(boxes[row.Id],boxes.Where(x=>x.Key!=row.Id).Select(x=>x.Value),gap)))
                        foreach(var row in moves)
                        {
                            row.Include=false;row.Status="Blocked: exact-offset batch overlaps; change offset or checked elements";
                            boxes[row.Id]=starting[row.Id];
                        }
                }
                foreach(var e in all)
                {
                    var b=starting[e.ObjectId];var after=boxes[e.ObjectId];
                    plan.Envelopes.Add(new OverlapEnvelope{Handle=e.Handle.ToString(),MinX=b.MinX,MinY=b.MinY,MaxX=b.MaxX,MaxY=b.MaxY,
                        AfterMinX=after.MinX,AfterMinY=after.MinY,AfterMaxX=after.MaxX,AfterMaxY=after.MaxY,
                        Conflicting=!LabelCollisionPlanner.Clear(b,starting.Where(x=>x.Key!=e.ObjectId).Select(x=>x.Value),gap),
                        Moved=plan.Rows.Any(x=>x.Id==e.ObjectId&&x.Status=="Ready")});
                }
                // Do not commit preview. Native drag/leader changes are discarded together.
                tr.Abort();
                plan.Summary=(exactOffset?"Exact offset (WCS X="+offsetX+", Y="+offsetY+"): ":"Automatic arrangement: ")+SelectedCount+" scoped labels; "+all.Count+" annotation obstacles scanned; "+eligible+" eligible; "+plan.Rows.Count(x=>x.Status=="Ready")+" proposed moves. Other labels stay fixed. Drawing unchanged.";
            }
            activePlan=plan;return plan;
        }
        public int Apply(OverlapPlan plan,Action<string,int,int,TimeSpan> progress)
        {
            Check();if(plan==null||!ReferenceEquals(plan,activePlan))throw new InvalidOperationException("Preview the current category and checked elements first.");
            if(plan.DrawingRevision!=System.Threading.Interlocked.Read(ref revision))throw new InvalidOperationException("Drawing changed after preview. Refresh and create a new preview before applying.");
            var selected=plan.Rows.Where(x=>x.Include).ToList();
            if(selected.Count==0||selected.Any(x=>x.Status!="Ready"))throw new InvalidOperationException("Check only Ready preview rows.");
            var watch=Stopwatch.StartNew();
            using(BeginOwnWork())using(document.LockDocument())using(var tr=document.Database.TransactionManager.StartTransaction())
            {
                var all=Annotations(document.Database,tr);int done=0;
                var movingIds=new HashSet<ObjectId>(selected.Select(x=>x.Id));
                var protectedLabels=all.OfType<Label>().Where(l=>!movingIds.Contains(l.ObjectId)).ToDictionary(l=>l.ObjectId,l=>Stamp(l));
                foreach(var row in selected)
                {
                    var label=tr.GetObject(row.Id,OpenMode.ForRead) as Label;
                    if(label==null||!InScope(label))throw new InvalidOperationException("A checked label is outside the original selection. No moves committed.");
                    if(label==null||Stamp(label)!=row.Stamp)throw new InvalidOperationException("A label changed since preview. No moves committed; scan again.");
                    var layer=(LayerTableRecord)tr.GetObject(label.LayerId,OpenMode.ForRead);
                    if(layer.IsLocked||layer.IsOff||layer.IsFrozen||label.IsReferenceObject||label.Pinned||!label.AllowsDragging)throw new InvalidOperationException("A label is now protected. Scan again.");
                    string definition=LabelCollisionService.Definition(label);
                    label.UpgradeOpen();
                    label.LabelLocation=row.Target;label.RecordGraphicsModified(true);
                    if(label.LabelLocation.DistanceTo(row.Target)>1e-7)throw new InvalidOperationException("Native label placement rejected; no moves committed.");
                    if(LabelCollisionService.Definition(label)!=definition)throw new InvalidOperationException("Label attachment, measurement or style changed; no moves committed.");
                    progress?.Invoke("Moving approved labels",++done,selected.Count,watch.Elapsed);
                }
                // Verify against ALL current obstacles, including unchecked preview rows.
                // Unchecking a prerequisite move can invalidate another target; fail atomically.
                var boxes=all.ToDictionary(e=>e.ObjectId,e=>Bounds(e));
                foreach(var row in selected)
                    if(!LabelCollisionPlanner.Clear(boxes[row.Id],boxes.Where(x=>x.Key!=row.Id).Select(x=>x.Value),plan.Gap))
                        throw new InvalidOperationException("Final clearance failed (possibly an unchecked move or changed annotation). No moves committed; preview again.");
                foreach(var protectedLabel in protectedLabels)
                    if(Stamp((Label)tr.GetObject(protectedLabel.Key,OpenMode.ForRead))!=protectedLabel.Value)
                        throw new InvalidOperationException("An unselected label changed during placement. No moves committed.");
                tr.Commit();activePlan=null;
            }
            // Commit has succeeded; a graphics-refresh failure must not be reported as rollback.
            try{document.Editor.Regen();}catch(System.Exception ex){document.Editor.WriteMessage("\nLabels committed; graphics refresh failed. Run REGEN: "+ex.Message);}
            return selected.Count;
        }
    }
}
