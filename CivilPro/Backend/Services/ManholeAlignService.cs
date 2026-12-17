using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.Civil;
using Autodesk.Civil.ApplicationServices;
using Autodesk.Civil.DatabaseServices;
using CadApplication=Autodesk.AutoCAD.ApplicationServices.Application;
using CivilEntity=Autodesk.Civil.DatabaseServices.Entity;
using CivilSurface=Autodesk.Civil.DatabaseServices.Surface;

namespace CivilPro.ManholeAlign
{
    public sealed class ManholeAlignService:IManholeAlignService
    {
        private readonly Document document;private readonly int uiThread=System.Threading.Thread.CurrentThread.ManagedThreadId;
        private ManholePreview lastPreview;private ObjectId lastSurface;private double lastTolerance;
        private readonly Dictionary<ObjectId,StructureGuard> guards=new Dictionary<ObjectId,StructureGuard>();
        private readonly Dictionary<ObjectId,PipeGuard> pipes=new Dictionary<ObjectId,PipeGuard>();
        private readonly Dictionary<ObjectId,HashSet<ObjectId>> networkPipes=new Dictionary<ObjectId,HashSet<ObjectId>>();
        private readonly Dictionary<ObjectId,HashSet<ObjectId>> networkStructures=new Dictionary<ObjectId,HashSet<ObjectId>>();
        private sealed class StructureGuard
        {
            public ObjectId Id,Network,Layer,Style,Family,Surface,Alignment,Rules;public string Name,SizeName;public Point3d Location;
            public double Rim,Sump,Rotation,Adjustment;public bool Auto,Override;public StructureControlSumpType SumpControl;
            public HashSet<ObjectId> Connected;
        }
        private sealed class PipeGuard
        {
            public ObjectId Id,Network,Layer,Style,StartStructure,EndStructure;public Point3d Start,End;public double Height,Width;
        }
        public ManholeAlignService(Document document){this.document=document??throw new ArgumentNullException(nameof(document));}
        private void CheckDocument()
        {
            if(System.Threading.Thread.CurrentThread.ManagedThreadId!=uiThread||CadApplication.DocumentManager.MdiActiveDocument!=document)throw new InvalidOperationException("The active drawing changed or this is not the host UI thread. Close and reopen Manhole Align.");
        }
        private static bool Valid(ObjectId id)=>!id.IsNull&&id.IsValid&&!id.IsErased;
        private static bool Ref(CivilEntity entity)=>entity.IsReferenceObject||entity.IsReferenceSubObject;
        private static string Restriction(Structure structure,Network network,Transaction tr)
        {
            if(Ref(structure)||Ref(network))return "Reference/read-only structure or network";
            if(((LayerTableRecord)tr.GetObject(structure.LayerId,OpenMode.ForRead)).IsLocked||((LayerTableRecord)tr.GetObject(network.LayerId,OpenMode.ForRead)).IsLocked)return "Locked structure/network layer";
            if(structure.PartType!=PartType.StructJunction)return "Not a junction/manhole structure";
            if(structure.GetConnectedPressurePipeIds().Count>0)return "Pressure-connected structure not supported";
            return null;
        }
        private static CivilSurface Surface(Transaction tr,ObjectId id)
        {
            if(!Valid(id))throw new InvalidOperationException("The selected grading surface no longer exists.");
            var surface=tr.GetObject(id,OpenMode.ForRead) as CivilSurface;
            if(surface==null||surface.IsVolumeSurface||(!(surface is TinSurface)&&!(surface is GridSurface)))throw new InvalidOperationException("Choose a terrain TIN or grid surface, not a volume surface or grading feature line.");
            if(surface.IsReferenceObject&&(!surface.IsReferenceValid||surface.IsReferenceStale))throw new InvalidOperationException("The grading surface reference is stale/invalid. Synchronize it before previewing.");
            return surface;
        }
        public ManholeCatalog Inspect()
        {
            CheckDocument();lastPreview=null;guards.Clear();pipes.Clear();networkPipes.Clear();networkStructures.Clear();var catalog=new ManholeCatalog();
            using(document.LockDocument())using(var tr=document.Database.TransactionManager.StartTransaction())
            {
                var civil=CivilDocument.GetCivilDocument(document.Database);
                foreach(ObjectId id in civil.GetSurfaceIds())
                {
                    if(!Valid(id))continue;var surface=tr.GetObject(id,OpenMode.ForRead) as CivilSurface;
                    if(surface!=null&&!surface.IsVolumeSurface&&(surface is TinSurface||surface is GridSurface))catalog.Surfaces.Add(new ManholeSurfaceOption{Id=id,Name=surface.Name});
                }
                foreach(ObjectId id in civil.GetPipeNetworkIds())
                {
                    var network=(Network)tr.GetObject(id,OpenMode.ForRead);
                    foreach(ObjectId part in network.GetStructureIds())
                    {
                        if(!Valid(part))continue;var structure=(Structure)tr.GetObject(part,OpenMode.ForRead);
                        catalog.Structures.Add(InspectStructure(structure,network,tr));
                    }
                }
            }
            catalog.Surfaces=catalog.Surfaces.OrderBy(s=>s.Name,StringComparer.CurrentCultureIgnoreCase).ToList();catalog.Structures=catalog.Structures.OrderBy(s=>s.Network).ThenBy(s=>s.Name).ToList();return catalog;
        }
        private static ManholeOption InspectStructure(Structure structure,Network network,Transaction tr)
        {
            var option=new ManholeOption{Id=structure.ObjectId,Name=structure.Name,Network=network.Name,Family="Unavailable"};
            // Catalog-dependent getters can throw for null/custom or unresolved families.
            // Isolate this read-only inspection per structure; never repair or swap parts.
            try
            {
                option.Restriction=Restriction(structure,network,tr);
                if(option.Restriction!=null)return option;
                option.Family=structure.PartFamilyName;
                // Preflight the same catalog metadata used by the apply guards.
                var familyId=structure.PartFamilyId;var sizeName=structure.PartSizeName;
            }
            catch(Exception ex)
            {
                option.Restriction="Part metadata unavailable: "+ex.Message+". Check this structure's part family/catalog in Civil 3D; skipped, not repaired.";
            }
            return option;
        }
        private static HashSet<ObjectId> Connections(Structure s){var result=new HashSet<ObjectId>();for(int i=0;i<s.ConnectedPipesCount;i++)result.Add(s.get_ConnectedPipe(i));return result;}
        private static StructureGuard Capture(Structure s)=>new StructureGuard{Id=s.ObjectId,Name=s.Name,Network=s.NetworkId,Layer=s.LayerId,Style=s.StyleId,Family=s.PartFamilyId,SizeName=s.PartSizeName,Surface=s.RefSurfaceId,Alignment=s.RefAlignmentId,Rules=s.RuleSetStyleId,Override=s.OverrideRuleSet,Location=s.Location,Rim=s.RimElevation,Sump=s.SumpElevation,Rotation=s.Rotation,Adjustment=s.SurfaceAdjustmentValue,Auto=s.AutomaticRimSurfaceAdjustment,SumpControl=s.ControlSumpBy,Connected=Connections(s)};
        private static PipeGuard Capture(Pipe p)=>new PipeGuard{Id=p.ObjectId,Network=p.NetworkId,Layer=p.LayerId,Style=p.StyleId,StartStructure=p.StartStructureId,EndStructure=p.EndStructureId,Start=p.StartPoint,End=p.EndPoint,Height=p.OuterHeight,Width=p.InnerDiameterOrWidth};
        private static double MinimumRim(Structure s,Transaction tr)
        {
            double min=s.SumpElevation+ManholeAlignPlanner.VerificationTolerance;
            foreach(var id in Connections(s))
            {
                var pipe=(Pipe)tr.GetObject(id,OpenMode.ForRead);double top=double.NegativeInfinity;
                if(pipe.StartStructureId==s.ObjectId)top=Math.Max(top,pipe.StartPoint.Z+pipe.OuterHeight/2);
                if(pipe.EndStructureId==s.ObjectId)top=Math.Max(top,pipe.EndPoint.Z+pipe.OuterHeight/2);
                if(double.IsNegativeInfinity(top))throw new InvalidOperationException("Structure/pipe attachment mismatch: "+s.Name);
                min=Math.Max(min,top+Math.Max(0,s.VerticalPipeClearance));
            }
            return min;
        }
        public ManholePreview Preview(ObjectId surfaceId,IList<ObjectId> ids,double tolerance,Action<string,int,int,TimeSpan> progress)
        {
            CheckDocument();lastPreview=null;guards.Clear();pipes.Clear();networkPipes.Clear();networkStructures.Clear();
            if(ids==null||ids.Count==0)throw new ArgumentException("Check at least one manhole/junction structure.");
            if(!ManholeAlignPlanner.Finite(tolerance)||tolerance<0)throw new ArgumentException("Tolerance must be finite and nonnegative.");
            var selected=ids.Distinct().ToList();var watch=Stopwatch.StartNew();var result=new ManholePreview{SurfaceId=surfaceId,Tolerance=tolerance};
            using(document.LockDocument())using(var tr=document.Database.TransactionManager.StartTransaction())
            {
                var surface=Surface(tr,surfaceId);result.SurfaceName=surface.Name;
                foreach(ObjectId id in selected)
                {
                    if(!Valid(id))throw new InvalidOperationException("A checked manhole no longer exists. Refresh the model list.");
                    var s=tr.GetObject(id,OpenMode.ForRead) as Structure;if(s==null)throw new InvalidOperationException("A selection is not a Civil 3D Structure.");
                    var network=(Network)tr.GetObject(s.NetworkId,OpenMode.ForRead);string restriction=InspectStructure(s,network,tr).Restriction;
                    var snapshot=new ManholeSnapshot{Id=id,Name=s.Name,Network=network.Name,Restriction=restriction,X=s.Location.X,Y=s.Location.Y,Rim=double.NaN,Sump=double.NaN,MinimumRim=double.NaN};double? level=null;
                    if(restriction==null)
                    {
                        var guard=Capture(s);guards.Add(id,guard);snapshot.Rim=guard.Rim;snapshot.Sump=guard.Sump;snapshot.AutomaticRim=guard.Auto;snapshot.SumpByDepth=guard.SumpControl==StructureControlSumpType.ByDepth;snapshot.MinimumRim=MinimumRim(s,tr);
                        if(!networkPipes.ContainsKey(network.ObjectId)){networkPipes.Add(network.ObjectId,new HashSet<ObjectId>(network.GetPipeIds().Cast<ObjectId>()));networkStructures.Add(network.ObjectId,new HashSet<ObjectId>(network.GetStructureIds().Cast<ObjectId>()));}
                        try{level=surface.FindElevationAtXY(snapshot.X,snapshot.Y);}catch(PointNotOnEntityException){level=null;}
                        // Verify every pipe of affected networks, not just the selected connection end.
                        foreach(ObjectId pipeId in network.GetPipeIds())if(!pipes.ContainsKey(pipeId))pipes.Add(pipeId,Capture((Pipe)tr.GetObject(pipeId,OpenMode.ForRead)));
                    }
                    result.Rows.Add(ManholeAlignPlanner.Plan(snapshot,level,tolerance));progress?.Invoke("Sampling grading surface at manhole centres",result.Rows.Count,selected.Count,watch.Elapsed);
                }
            }
            lastSurface=surfaceId;lastTolerance=tolerance;lastPreview=result;return result;
        }
        private static bool Close(double a,double b)=>ManholeAlignPlanner.Finite(a)&&ManholeAlignPlanner.Finite(b)&&Math.Abs(a-b)<=ManholeAlignPlanner.VerificationTolerance;
        private static bool SameXY(Point3d a,Point3d b)=>Close(a.X,b.X)&&Close(a.Y,b.Y);
        private static void VerifyPipe(Pipe p,PipeGuard g)
        {
            if(p.NetworkId!=g.Network||p.LayerId!=g.Layer||p.StyleId!=g.Style||p.StartStructureId!=g.StartStructure||p.EndStructureId!=g.EndStructure||!SameXY(p.StartPoint,g.Start)||!Close(p.StartPoint.Z,g.Start.Z)||!SameXY(p.EndPoint,g.End)||!Close(p.EndPoint.Z,g.End.Z)||!Close(p.OuterHeight,g.Height)||!Close(p.InnerDiameterOrWidth,g.Width))throw new InvalidOperationException("Pipe geometry, ownership or connections changed. Batch was not committed.");
        }
        private static void VerifyStructure(Structure s,StructureGuard g,double rim,bool changed)
        {
            if(s.Name!=g.Name||s.NetworkId!=g.Network||s.LayerId!=g.Layer||s.StyleId!=g.Style||s.PartFamilyId!=g.Family||s.PartSizeName!=g.SizeName||s.RefSurfaceId!=g.Surface||s.RefAlignmentId!=g.Alignment||s.RuleSetStyleId!=g.Rules||s.OverrideRuleSet!=g.Override||!SameXY(s.Location,g.Location)||!Close(s.Rotation,g.Rotation)||!Close(s.SurfaceAdjustmentValue,g.Adjustment)||!Close(s.RimElevation,rim)||!Close(s.SumpElevation,g.Sump)||!g.Connected.SetEquals(Connections(s))||s.GetConnectedPressurePipeIds().Count!=0||s.AutomaticRimSurfaceAdjustment!=(changed?false:g.Auto)||s.ControlSumpBy!=(changed?StructureControlSumpType.ByElevation:g.SumpControl))throw new InvalidOperationException("Manhole geometry/control/ownership changed unexpectedly: "+g.Name+". Batch was not committed.");
        }
        private List<ManholeProposal> Checked(ManholePreview preview)
        {
            CheckDocument();if(preview==null||!ReferenceEquals(preview,lastPreview)||preview.SurfaceId!=lastSurface||preview.Tolerance!=lastTolerance)throw new InvalidOperationException("This preview is no longer valid. Run Preview again.");
            var selected=preview.Rows.Where(r=>r.Selected).ToList();
            if(selected.Count==0||selected.Any(r=>!r.CanChange||!guards.ContainsKey(r.Snapshot.Id))||selected.Select(r=>r.Snapshot.Id).Distinct().Count()!=selected.Count)throw new InvalidOperationException("Check at least one eligible Raise/Lower row; skipped rows cannot be applied.");
            return selected;
        }
        private void VerifyNetworks(Transaction tr)
        {
            foreach(var networkId in networkPipes.Keys)
            {
                if(!Valid(networkId))throw new InvalidOperationException("An affected network no longer exists.");
                var network=(Network)tr.GetObject(networkId,OpenMode.ForRead);
                if(!networkPipes[networkId].SetEquals(network.GetPipeIds().Cast<ObjectId>())||!networkStructures[networkId].SetEquals(network.GetStructureIds().Cast<ObjectId>()))throw new InvalidOperationException("Network membership changed since preview. Refresh and preview again.");
            }
        }
        public ManholeAlignResult Apply(ManholePreview preview,bool acceptManualControls,Action<string,int,int,TimeSpan> progress)
        {
            var selected=Checked(preview);if(!acceptManualControls)throw new InvalidOperationException("Confirm the manual-rim/elevation-controlled-sump changes before Apply.");var watch=Stopwatch.StartNew();
            using(document.LockDocument())using(var tr=document.Database.TransactionManager.StartTransaction())
            {
                var surface=Surface(tr,lastSurface);progress?.Invoke("Revalidating preview and connected pipes",0,selected.Count,watch.Elapsed);
                VerifyNetworks(tr);
                foreach(var g in guards.Values)
                {
                    if(!Valid(g.Id))throw new InvalidOperationException("A preview structure was erased.");
                    var s=(Structure)tr.GetObject(g.Id,OpenMode.ForRead);VerifyStructure(s,g,g.Rim,false);
                }
                foreach(var g in pipes.Values){if(!Valid(g.Id))throw new InvalidOperationException("A network pipe was erased.");VerifyPipe((Pipe)tr.GetObject(g.Id,OpenMode.ForRead),g);}
                foreach(var row in selected)
                {
                    var g=guards[row.Snapshot.Id];var s=(Structure)tr.GetObject(g.Id,OpenMode.ForRead);var network=(Network)tr.GetObject(s.NetworkId,OpenMode.ForRead);
                    string restriction=Restriction(s,network,tr);if(restriction!=null)throw new InvalidOperationException(s.Name+": "+restriction);
                    double target=surface.FindElevationAtXY(g.Location.X,g.Location.Y);
                    if(!row.GradingLevel.HasValue||!Close(target,row.GradingLevel.Value)||Math.Abs(target-g.Rim)<=lastTolerance||target<=g.Sump+ManholeAlignPlanner.VerificationTolerance||target<MinimumRim(s,tr)-ManholeAlignPlanner.VerificationTolerance)throw new InvalidOperationException("Grading level/clearance changed since preview: "+g.Name+". Run Preview again.");
                }
                int done=0;
                foreach(var row in selected)
                {
                    var g=guards[row.Snapshot.Id];var s=(Structure)tr.GetObject(g.Id,OpenMode.ForWrite);
                    if(s.AutomaticRimSurfaceAdjustment)s.AutomaticRimSurfaceAdjustment=false;
                    if(s.ControlSumpBy!=StructureControlSumpType.ByElevation)s.ControlSumpBy=StructureControlSumpType.ByElevation;
                    if(!Close(s.SumpElevation,g.Sump))s.SumpElevation=g.Sump;
                    s.RimElevation=row.GradingLevel.Value;
                    if(!Close(s.SumpElevation,g.Sump))s.SumpElevation=g.Sump;
                    VerifyStructure(s,g,row.GradingLevel.Value,true);progress?.Invoke("Verifying "+g.Name+" rim change",++done,selected.Count,watch.Elapsed);
                }
                // Recheck the full batch after all native setters. No DoEvents/worker API calls.
                var changes=selected.ToDictionary(r=>r.Snapshot.Id,r=>r.GradingLevel.Value);
                foreach(var g in guards.Values)VerifyStructure((Structure)tr.GetObject(g.Id,OpenMode.ForRead),g,changes.ContainsKey(g.Id)?changes[g.Id]:g.Rim,changes.ContainsKey(g.Id));
                foreach(var g in pipes.Values)VerifyPipe((Pipe)tr.GetObject(g.Id,OpenMode.ForRead),g);
                VerifyNetworks(tr);
                foreach(var row in selected){var g=guards[row.Snapshot.Id];if(!Close(surface.FindElevationAtXY(g.Location.X,g.Location.Y),row.GradingLevel.Value))throw new InvalidOperationException("Grading changed during native updates. Batch was not committed.");}
                progress?.Invoke("Committing verified rim levels",selected.Count,selected.Count,watch.Elapsed);tr.Commit();
            }
            lastPreview=null;var result=new ManholeAlignResult{Changed=selected.Count,Skipped=preview.Rows.Count-selected.Count,Elapsed=watch.Elapsed};
            try{document.Editor.Regen();}catch(Exception ex){result.DisplayWarning="Changes committed, but display regeneration failed: "+ex.Message;}
            return result;
        }
        public void ReviewInDrawing(ManholePreview preview,double textHeight,IntPtr dialogHandle)
        {
            var selected=Checked(preview);if(!ManholeAlignPlanner.Finite(textHeight)||textHeight<=0)throw new ArgumentException("Annotation height must be positive in drawing units.");
            // Native interaction hides the modal form temporarily; user can pan/zoom during the prompt.
            using(document.Editor.StartUserInteraction(dialogHandle))using(var graphics=new ManholePreviewGraphics())
            {
                graphics.Show(selected,textHeight);document.Editor.UpdateScreen();
                document.Editor.WriteMessage("\n[CivilPro] Preview only — green raises, orange lowers. Temporary labels show manhole name, old rim → proposed rim and difference.\n");
                foreach(var row in selected)document.Editor.WriteMessage("\n{0}: rim {1:F4} -> {2:F4}, difference {3:+0.0000;-0.0000;0.0000}",row.Number,row.CurrentRim,row.ProposedRim,row.Difference);
                document.Editor.GetString(new Autodesk.AutoCAD.EditorInput.PromptStringOptions("\nReview marked manholes (pan/zoom as needed). Press Enter to return; no levels are changed: "){AllowSpaces=true});
            }
        }
    }
}
