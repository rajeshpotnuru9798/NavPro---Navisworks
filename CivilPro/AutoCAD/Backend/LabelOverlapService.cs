using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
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
                if(!string.IsNullOrEmpty(document.CommandInProgress)&&!string.Equals(document.CommandInProgress,"CIVILPRO_ACAD_LABELOVERLAPPER",StringComparison.OrdinalIgnoreCase)){state.Message="Finish or cancel the active drawing command before using Refresh, Preview or Apply.";return state;}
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
        private bool InScope(CadEntity entity)=>selectedItems.Contains(entity.ObjectId)&&CanMove(entity);
        public List<OverlapElement> ScanCatalog()
        {
            Check();catalog.Clear();catalogLabels.Clear();catalogSources.Clear();selectedItems.Clear();activePlan=null;
            using(document.LockDocument())using(var tr=database.TransactionManager.StartTransaction())
            {
                foreach(var entity in Annotations(database,tr))
                {
                    string category=entity is AttributeReference||entity is AttributeDefinition?"Other annotation (fixed)":entity is DBText?"Single-line text":entity is MText?"Multiline text":entity is MLeader?"Multileaders":entity is Dimension?"Dimensions":"Other annotation (fixed)";
                    string key=entity.Handle.ToString();
                    string caption=entity is DBText t?t.TextString:entity is MText m?m.Text:entity.GetType().Name;
                    caption=(caption??"").Replace("\r"," ").Replace("\n"," ");
                    if(caption.Length>70)caption=caption.Substring(0,70)+"…";
                    catalog.Add(new OverlapElement{Key=key,Category=category,Name=caption+" ["+entity.Handle+"] — "+entity.Layer,LabelCount=1});
                    catalogLabels[key]=new List<ObjectId>{entity.ObjectId};catalogSources[entity.ObjectId]=entity.OwnerId;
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
                    var label=tr.GetObject(id,OpenMode.ForRead) as CadEntity;
                    if(label!=null&&(!catalogSources.TryGetValue(id,out var source)||source!=label.OwnerId))throw new InvalidOperationException("Label ownership changed. Refresh drawing.");
                    selectedItems.Add(id);
                }
            }
        }
        private void Check()
        {
            var context=WindowContext();if(!context.Available)throw new InvalidOperationException(context.Message);
        }
        private static bool Annotation(CadEntity e)=>e is DBText||e is MText||e is MLeader||e is Dimension||e is Leader;
        private static bool CanMove(CadEntity e)=>(e is DBText&&!(e is AttributeReference)&&!(e is AttributeDefinition))||e is MText||(e is MLeader ml&&ml.ContentType==ContentType.MTextContent)||SupportedDimension(e);
        private static bool SupportedDimension(CadEntity e)=>e is AlignedDimension||e is RotatedDimension||e is RadialDimension||e is DiametricDimension||e is LineAngularDimension2||e is Point3AngularDimension||e is OrdinateDimension||e is ArcDimension;
        private static LabelBox Bounds(CadEntity e){var b=e.GeometricExtents;return new LabelBox(b.MinPoint.X,b.MinPoint.Y,b.MaxPoint.X,b.MaxPoint.Y);}
        private static Point3d Location(CadEntity e)
        {
            if(e is DBText text)return text.Position;
            if(e is MText mtext)return mtext.Location;
            if(e is MLeader leader&&leader.ContentType==ContentType.MTextContent)return leader.TextLocation;
            if(e is Dimension dim)return dim.TextPosition;
            var b=e.GeometricExtents;return new Point3d((b.MinPoint.X+b.MaxPoint.X)/2,(b.MinPoint.Y+b.MaxPoint.Y)/2,b.MinPoint.Z);
        }
        private static void Move(CadEntity e,Point3d target)
        {
            if(e is DBText text){text.TransformBy(Matrix3d.Displacement(target-text.Position));return;}
            if(e is MText mtext){mtext.Location=target;return;}
            if(e is MLeader leader&&leader.ContentType==ContentType.MTextContent){leader.TextLocation=target;return;}
            if(e is Dimension dim){dim.TextPosition=target;dim.UsingDefaultTextPosition=false;return;}
            throw new InvalidOperationException("Unsupported annotation; it must remain fixed.");
        }
        private static string Definition(CadEntity e)
        {
            string value=e.GetType().FullName+"|"+e.LayerId+"|"+e.OwnerId;
            if(e is DBText t)return value+"|"+t.TextString+"|"+t.TextStyleId+"|"+t.Height+"|"+t.Rotation+"|"+t.Normal;
            if(e is MText m)return value+"|"+m.Contents+"|"+m.TextStyleId+"|"+m.TextHeight+"|"+m.Width+"|"+m.Rotation+"|"+m.Normal;
            if(e is MLeader ml)
            {
                value+="|"+ml.MLeaderStyle+"|"+ml.ContentType;
                if(ml.ContentType==ContentType.MTextContent)using(var text=ml.MText)value+="|"+text.Contents+"|"+text.TextStyleId;
                foreach(int leader in ml.GetLeaderIndexes())foreach(int line in ml.GetLeaderLineIndexes(leader))value+="|"+ml.GetFirstVertex(line);
                return value;
            }
            if(e is Dimension d)return value+"|"+d.DimensionStyle+"|"+d.DimensionText+"|"+d.Measurement+"|"+d.Normal+"|"+(SupportedDimension(d)?DimensionAnchors(d):"Unsupported subtype stays fixed");
            return value;
        }
        private static string DimensionAnchors(Dimension d)
        {
            if(d is AlignedDimension a)return a.XLine1Point+"|"+a.XLine2Point+"|"+a.DimLinePoint;
            if(d is RotatedDimension r)return r.XLine1Point+"|"+r.XLine2Point+"|"+r.DimLinePoint;
            if(d is RadialDimension radial)return radial.Center+"|"+radial.ChordPoint;
            if(d is DiametricDimension diameter)return diameter.ChordPoint+"|"+diameter.FarChordPoint;
            if(d is LineAngularDimension2 line)return line.XLine1Start+"|"+line.XLine1End+"|"+line.XLine2Start+"|"+line.XLine2End+"|"+line.ArcPoint;
            if(d is Point3AngularDimension point)return point.CenterPoint+"|"+point.XLine1Point+"|"+point.XLine2Point+"|"+point.ArcPoint;
            if(d is OrdinateDimension ordinate)return ordinate.Origin+"|"+ordinate.DefiningPoint+"|"+ordinate.LeaderEndPoint;
            if(d is ArcDimension arc)return arc.CenterPoint+"|"+arc.XLine1Point+"|"+arc.XLine2Point+"|"+arc.ArcPoint+"|"+arc.Leader1Point+"|"+arc.Leader2Point;
            throw new InvalidOperationException("Unsupported dimension subtype; geometry cannot be verified.");
        }
        private static string Stamp(CadEntity e)=>Location(e)+"|"+Definition(e)+"|"+(e is Dimension dim?dim.UsingDefaultTextPosition.ToString():"")+"|"+e.GeometricExtents.MinPoint+"|"+e.GeometricExtents.MaxPoint;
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
                    if((exactOffset&&e is CadEntity scoped&&InScope(scoped))||!LabelCollisionPlanner.Clear(originalBox,obstacles,gap))
                    {
                        var row=new OverlapMove{Id=e.ObjectId,Handle=e.Handle.ToString(),Type=e.GetType().Name,Layer=e.Layer,Status="Fixed obstacle: unsupported label/text type"};
                        plan.Rows.Add(row);
                        if(e is CadEntity label)
                        {
                            row.Original=row.Target=Location(label);row.Stamp=Stamp(label);
                            var layer=(LayerTableRecord)tr.GetObject(label.LayerId,OpenMode.ForRead);
                            if(!InScope(label))
                                row.Status="Fixed obstacle: not selected and source object not selected";
                            else if(!CanMove(label)||layer.IsDependent||layer.IsLocked||layer.IsOff||layer.IsFrozen)
                                row.Status="Skipped: unsupported annotation or protected layer";
                            else
                            {
                                eligible++;string originalDefinition=Definition(label);bool geometryChanged=false;label.UpgradeOpen(); bool dragged=label is Dimension originalDimension&&originalDimension.UsingDefaultTextPosition;bool found=false;
                                foreach(var offset in LabelOffsetSettings.Candidates(exactOffset,offsetX,offsetY,radius))
                                {
                                    var target=new Point3d(row.Original.X+offset.Item1,row.Original.Y+offset.Item2,row.Original.Z);
                                    try
                                    {
                                        Move(label,target);label.RecordGraphicsModified(true);
                                        if(Definition(label)!=originalDefinition){geometryChanged=true;break;}
                                        var b=Bounds(label);
                                        bool changed=Math.Abs(b.MinX-originalBox.MinX)+Math.Abs(b.MinY-originalBox.MinY)+Math.Abs(b.MaxX-originalBox.MaxX)+Math.Abs(b.MaxY-originalBox.MaxY)>1e-8;
                                        // Exact offsets are tested together after all targets are placed,
                                        // so other moving labels do not remain false starting-position obstacles.
                                        if(changed&&Location(label).DistanceTo(target)<1e-7&&(exactOffset||LabelCollisionPlanner.Clear(b,obstacles,gap)))
                                        { row.Target=target;row.Include=true;row.Status="Ready";boxes[e.ObjectId]=b;found=true;break; }
                                    }
                                    catch(Autodesk.AutoCAD.Runtime.Exception) { }
                                    catch(InvalidOperationException) { }
                                    catch(ArgumentException) { }
                                }
                                if(geometryChanged)throw new InvalidOperationException("Native annotation fit changed geometry, attachment or content. Preview aborted; review the dimension/leader text-movement settings and retry.");
                                if(!found)
                                {
                                    Move(label,row.Original);if(label is Dimension restoredDimension)restoredDimension.UsingDefaultTextPosition=dragged;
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
                var protectedLabels=all.OfType<CadEntity>().Where(l=>!movingIds.Contains(l.ObjectId)).ToDictionary(l=>l.ObjectId,l=>Stamp(l));
                foreach(var row in selected)
                {
                    var label=tr.GetObject(row.Id,OpenMode.ForRead) as CadEntity;
                    if(label==null||!InScope(label))throw new InvalidOperationException("A checked label is outside the original selection. No moves committed.");
                    if(label==null||Stamp(label)!=row.Stamp)throw new InvalidOperationException("A label changed since preview. No moves committed; scan again.");
                    var layer=(LayerTableRecord)tr.GetObject(label.LayerId,OpenMode.ForRead);
                    if(layer.IsLocked||layer.IsOff||layer.IsFrozen||layer.IsDependent||!CanMove(label))throw new InvalidOperationException("A label is now protected. Scan again.");
                    string definition=Definition(label);
                    label.UpgradeOpen();
                    Move(label,row.Target);label.RecordGraphicsModified(true);
                    if(Location(label).DistanceTo(row.Target)>1e-7)throw new InvalidOperationException("Native label placement rejected; no moves committed.");
                    if(Definition(label)!=definition)throw new InvalidOperationException("Label attachment, measurement or style changed; no moves committed.");
                    progress?.Invoke("Moving approved labels",++done,selected.Count,watch.Elapsed);
                }
                // Verify against ALL current obstacles, including unchecked preview rows.
                // Unchecking a prerequisite move can invalidate another target; fail atomically.
                var boxes=all.ToDictionary(e=>e.ObjectId,e=>Bounds(e));
                foreach(var row in selected)
                    if(!LabelCollisionPlanner.Clear(boxes[row.Id],boxes.Where(x=>x.Key!=row.Id).Select(x=>x.Value),plan.Gap))
                        throw new InvalidOperationException("Final clearance failed (possibly an unchecked move or changed annotation). No moves committed; preview again.");
                foreach(var protectedLabel in protectedLabels)
                    if(Stamp((CadEntity)tr.GetObject(protectedLabel.Key,OpenMode.ForRead))!=protectedLabel.Value)
                        throw new InvalidOperationException("An unselected label changed during placement. No moves committed.");
                tr.Commit();activePlan=null;
            }
            // Commit has succeeded; a graphics-refresh failure must not be reported as rollback.
            try{document.Editor.Regen();}catch(System.Exception ex){document.Editor.WriteMessage("\nLabels committed; graphics refresh failed. Run REGEN: "+ex.Message);}
            return selected.Count;
        }
    }
}


