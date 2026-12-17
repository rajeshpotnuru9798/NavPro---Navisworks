using System;
using System.Collections.Generic;
using System.Linq;
using CivilPro.Models;
using CivilPro.Services;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.Civil.DatabaseServices;
internal static class Program
{
    private static int checks;
    private static AlignmentPoint P(double x, double y=0) => new AlignmentPoint(x,y);
    private static AlignmentSegment L(double x1, double x2) => new AlignmentSegment { Kind=AlignmentSegmentKind.Line, Start=P(x1), End=P(x2), Length=Math.Abs(x2-x1) };
    private static AlignmentGeometry G(string key, params AlignmentSegment[] pieces) => new AlignmentGeometry { Key=key, Name=key, Segments=pieces.ToList() };
    private static void Check(bool condition, string label) { if (!condition) throw new Exception("FAIL: "+label); checks++; Console.WriteLine("PASS: "+label); }
    private static void Fails(Action action, string label) { try { action(); } catch (InvalidOperationException) { Check(true,label); return; } catch (ArgumentException) { Check(true,label); return; } throw new Exception("FAIL: "+label); }
    private static AlignmentMergePlan Plan(params AlignmentGeometry[] sources) => AlignmentMergePlanner.Plan(G("target",L(0,10)),sources);
    private static AlignmentMergeResult Merge(params int[] sourceIds) => new AlignmentMergeService().Merge(new Document(),new ObjectId(1),sourceIds.Select(i=>new ObjectId(i)).ToList(),(_,__,___,____,_____)=>{});
    private static void Restored(string label) => Check(DrawingStore.Alignment(1).Entities.Count==1 && DrawingStore.Alignment(2).Entities.Count==1 && !DrawingStore.Alignment(2).IsErased && DrawingStore.LockDepth==0 && DrawingStore.TransactionDepth==0,label);
    private static int Main()
    {
        try
        {
            var plan=Plan(G("last",L(20,30)),G("first",L(10,20)));
            Check(plan.Sources[0].Source.Key=="first" && plan.Sources[1].Source.Key=="last" && plan.SegmentCount==2,"Sources ordered by endpoints, not names or selection order");
            var reverse=Plan(G("reverse",L(20,15),L(15,10))).Sources.Single();
            Check(reverse.Reversed && reverse.Segments[0].Start.X==10 && reverse.Segments.Last().End.X==20,"Reversed copy reverses entity order and direction");
            var source=G("source",L(20,10)); Plan(source); Check(source.Segments[0].Start.X==20,"Planning never mutates source geometry");
            Fails(()=>Plan(),"Empty selection rejected"); Fails(()=>Plan(G("target",L(10,20))),"Destination/source identity rejected");
            Fails(()=>Plan(G("x",L(10,20)),G("x",L(20,30))),"Duplicate source IDs rejected");
            Fails(()=>Plan(G("gap",L(11,20))),"Gap rejected without bridge/snap");
            Fails(()=>Plan(G("prepend",L(-10,0))),"Start-only extension rejected");
            Fails(()=>Plan(G("a",L(10,20)),G("b",new AlignmentSegment { Kind=AlignmentSegmentKind.Line,Start=P(10),End=P(20,10),Length=Math.Sqrt(200)})),"Branching endpoint rejected");
            Fails(()=>Plan(G("dup",L(10,0))),"Already-present/reversed duplicate rejected");
            Fails(()=>Plan(G("partial",L(5,15))),"Partial collinear overlap rejected");
            Fails(()=>Plan(G("broken",L(10,20),L(21,30))),"Disconnected source subentities rejected");
            Fails(()=>Plan(G("empty")),"Empty source geometry rejected");
            Fails(()=>Plan(G("zero",L(10,10))),"Zero-length source rejected");
            var invalid=L(10,20); invalid.End=P(double.NaN); Fails(()=>Plan(G("invalid",invalid)),"Nonfinite coordinates rejected");
            var loop=G("loop",new AlignmentSegment {Kind=AlignmentSegmentKind.Line,Start=P(10),End=P(20,10),Length=Math.Sqrt(200)},new AlignmentSegment {Kind=AlignmentSegmentKind.Line,Start=P(20,10),End=P(0),Length=Math.Sqrt(500)});
            Fails(()=>Plan(loop),"Returning to destination start rejected");
            var arc=new AlignmentSegment {Kind=AlignmentSegmentKind.Arc,Start=P(10),End=P(20,10),Center=P(10,10),Radius=10,Length=5*Math.PI,Clockwise=false};
            Check(Plan(G("arc",arc)).SegmentCount==1,"Circular arc retained analytically");
            Check(AlignmentMergePlanner.SameShape(arc,arc.Reverse().Reverse()),"Arc reverse preserves center/radius/major flag");
            var a1=new AlignmentSegment {Kind=AlignmentSegmentKind.Arc,Start=P(10),End=P(0,10),Center=P(0),Radius=10,Length=5*Math.PI};
            var a2=new AlignmentSegment {Kind=AlignmentSegmentKind.Arc,Start=P(0,10),End=P(-10),Center=P(0),Radius=10,Length=5*Math.PI};
            Check(AlignmentMergePlanner.Plan(G("ta",a1),new[]{G("a2",a2)}).SegmentCount==1,"Adjacent circular arcs are not overlaps");
            Fails(()=>AlignmentMergePlanner.Plan(G("ta",a1),new[]{G("a2",a1.Reverse())}),"Reversed arc duplicate rejected");
            var spiral=new AlignmentSegment {Kind=AlignmentSegmentKind.Spiral,Start=P(10),End=P(20,5),SpiralPi=P(15),Length=12,RadiusIn=double.PositiveInfinity,RadiusOut=50,StartDirection=0,EndDirection=0.2,SpiralDefinition=0,Clockwise=false};
            Check(Plan(G("spiral",spiral)).SegmentCount==1,"Spiral metadata retained without tessellation");
            var rs=spiral.Reverse(); Check(rs.RadiusIn==50 && double.IsPositiveInfinity(rs.RadiusOut) && rs.Clockwise && AlignmentMergePlanner.SameShape(spiral,rs.Reverse()),"Spiral reverse swaps radii and reverses tangents/handedness");
            DrawingStore.Reset(); var result=Merge(3,2);
            Check(result.SourcesMerged==2 && result.SegmentsAdded==2 && DrawingStore.Alignment(1).Entities.Count==3,"Real service appends all planned sources");
            Check(new[]{2,3,4}.All(i=>!DrawingStore.Alignment(i).IsErased && DrawingStore.Alignment(i).Entities.Count==1 && !DrawingStore.Alignment(i).IsWriteEnabled),"Sources and unselected alignment retained, never opened for write");
            Check(DrawingStore.Alignment(1).StartingStation==100 && DrawingStore.Alignment(1).Entities.Items[0].EntityId==1 && DrawingStore.LockDepth==0 && DrawingStore.TransactionDepth==0,"Original destination IDs/station retained, lock/transaction released");
            Fails(()=>Merge(2),"Service rejects duplicate geometry after prior merge");
            DrawingStore.Reset(); DrawingStore.FailAdd=2; Fails(()=>Merge(2,3),"Later native add failure detected"); Restored("Earlier additions rolled back");
            DrawingStore.Reset(); DrawingStore.CorruptAdd=1; Fails(()=>Merge(2),"Native geometry mismatch detected"); Restored("Geometry mismatch rolls back");
            DrawingStore.Reset(); DrawingStore.FailUpdate=true; Fails(()=>Merge(2),"Update failure detected"); Restored("Update failure rolls back");
            DrawingStore.Reset(); DrawingStore.CorruptUpdate=true; Fails(()=>Merge(2),"Post-update destination corruption detected"); Restored("Post-update corruption rolls back");
            DrawingStore.Reset(); DrawingStore.FailCommit=true; Fails(()=>Merge(2),"Commit failure detected"); Restored("Commit failure rolls back");
            DrawingStore.Reset(); DrawingStore.Alignment(2).IsReferenceObject=true; Fails(()=>Merge(2),"Reference source rejected"); Restored("Reference guard leaves drawing unchanged");
            DrawingStore.Reset(); DrawingStore.Alignment(1).IsOffsetAlignment=true; Fails(()=>Merge(2),"Dynamic offset destination rejected");
            DrawingStore.Reset(); DrawingStore.Alignment(1).IsSiteless=false; Fails(()=>Merge(2),"Sited destination rejected to protect parcels");
            DrawingStore.Reset(); ((LayerTableRecord)DrawingStore.Objects[99]).IsLocked=true; Fails(()=>Merge(2),"Locked destination layer rejected");
            DrawingStore.Reset(); DrawingStore.FailRegen=true; Check(Merge(2).SourcesMerged==1 && DrawingStore.Alignment(1).Entities.Count==2,"Postcommit regen failure is not misreported as rollback");
            DrawingStore.Reset(); var line=(AlignmentLine)DrawingStore.Alignment(2).Entities.Items[0]; line.StartPoint=new Point2d(20,0); line.EndPoint=new Point2d(10,0);
            Check(Merge(2).SourcesReversed==1 && ((AlignmentLine)DrawingStore.Alignment(1).Entities.Items[1]).EndPoint.X==20,"Service creates reversed copy without reversing source");
            DrawingStore.Reset(); DrawingStore.Alignment(2).Entities=new AlignmentEntityCollection(); DrawingStore.Alignment(2).Entities.AddInitial(new AlignmentArc {StartPoint=new Point2d(10,0),EndPoint=new Point2d(20,10),CenterPoint=new Point2d(10,10),Radius=10,Length=5*Math.PI});
            Check(Merge(2).SegmentsAdded==1 && DrawingStore.Alignment(1).Entities.Items[1] is AlignmentArc,"Service uses fixed circular curve API");
            DrawingStore.Reset(); DrawingStore.Alignment(2).Entities=new AlignmentEntityCollection(); DrawingStore.Alignment(2).Entities.AddInitial(new Composite {Pieces=new List<AlignmentSubEntity>{new AlignmentSubEntityLine {StartPoint=new Point2d(10,0),EndPoint=new Point2d(15,0),Length=5},new AlignmentSubEntityLine {StartPoint=new Point2d(15,0),EndPoint=new Point2d(20,0),Length=5}}});
            Check(Merge(2).SegmentsAdded==2,"Composite subentities flattened in path order");
            DrawingStore.Reset(); Fails(()=>Merge(1),"Service rejects destination as source"); Fails(()=>Merge(2,2),"Service rejects duplicate source selection");
            Console.WriteLine(checks+" planner/orchestration checks passed. Autodesk native geometry, spiral creation and Undo NOT tested."); return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
