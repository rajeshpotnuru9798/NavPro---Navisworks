using System;
using System.Linq;
using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.Civil.DatabaseServices;
using CivilPro.ManholeAlign;
internal static class Program
{
 private static int tests;private static void Check(bool b,string name){if(!b)throw new Exception(name);tests++;Console.WriteLine("PASS "+name);}private static void Reject(Action a,string name){bool failed=false;try{a();}catch{failed=true;}Check(failed,name);}
 private static ObjectId Id(int id)=>new ObjectId(id);private static ObjectId[] Selected=>new[]{Id(11),Id(12)};
 private static Document Reset()
 {
  TestWorld.Grade=11;TestWorld.FailSetter=TestWorld.Locks=TestWorld.Transactions=TestWorld.Commits=TestWorld.Interactions=TestWorld.Markers=TestWorld.GraphicsDisposed=0;TestWorld.FailCommit=TestWorld.FailRegen=TestWorld.MovePipe=TestWorld.CorruptSump=false;
  var doc=new Document();Application.DocumentManager.MdiActiveDocument=doc;var n=new Network{ObjectId=Id(1),Name="Storm"};n.Pipes.Add(Id(20));n.Structures.AddRange(Selected);
  var a=new Structure{ObjectId=Id(11),Name="MH-01",NetworkId=Id(1),Location=new Point3d(0,0,10),SumpElevation=5,RefSurfaceId=Id(2)};a.Pipes.Add(Id(20));
  var b=new Structure{ObjectId=Id(12),Name="MH-02",NetworkId=Id(1),Location=new Point3d(10,0,12),SumpElevation=5,RefSurfaceId=Id(2),AutomaticRimSurfaceAdjustment=false,ControlSumpBy=StructureControlSumpType.ByElevation};b.RimElevation=12;b.Pipes.Add(Id(20));
  doc.Database.Objects=new Dictionary<int,DBObject>{{99,new LayerTableRecord{ObjectId=Id(99)}},{1,n},{2,new TinSurface{ObjectId=Id(2),Name="Finished grading"}},{11,a},{12,b},{20,new Pipe{ObjectId=Id(20),Name="P-01",NetworkId=Id(1),StartStructureId=Id(11),EndStructureId=Id(12),StartPoint=new Point3d(0,0,7),EndPoint=new Point3d(10,0,7.1)}}};return doc;
 }
 private static Structure S(Document d,int i)=>(Structure)d.Database.Objects[i];
 private static ManholePreview Preview(ManholeAlignService service)=>service.Preview(Id(2),Selected,0.001,null);
 private static int Main()
 {
  try
  {
   var snap=new ManholeSnapshot{Name="MH",Rim=10,Sump=5,MinimumRim=8,X=0,Y=0};
   Check(ManholeAlignPlanner.Plan(snap,11,0.001).Status=="Raise","Planner raise");Check(ManholeAlignPlanner.Plan(snap,9,0.001).Status=="Lower","Planner lower");Check(!ManholeAlignPlanner.Plan(snap,10.0001,0.001).CanChange,"Within tolerance no-op");Check(ManholeAlignPlanner.Plan(snap,null,0.001).Status.Contains("Outside"),"Outside-surface skipped");Check(!ManholeAlignPlanner.Plan(snap,4,0.001).CanChange,"Below sump blocked");Check(!ManholeAlignPlanner.Plan(snap,7,0.001).CanChange,"Pipe clearance blocked");Check(!ManholeAlignPlanner.Plan(snap,double.NaN,0.001).CanChange,"Invalid grading value rejected");Reject(()=>ManholeAlignPlanner.Plan(snap,11,-1),"Negative tolerance rejected");Reject(()=>ManholeAlignPlanner.Plan(snap,11,double.NaN),"Nonfinite tolerance rejected");
   var d=Reset();var service=new ManholeAlignService(d);var catalog=service.Inspect();Check(catalog.Surfaces.Count==1&&catalog.Structures.Count==2,"Model inventory");var p=Preview(service);Check(p.Rows.Count==2&&p.Rows[0].Status=="Raise"&&p.Rows[1].Status=="Lower","Preview includes exact manhole numbers and differences");Check(d.Database.Writes==0&&S(d,11).RimElevation==10,"Preview is read-only");Check(p.Rows[0].Controls.Contains("ByDepth")&&p.Rows[0].Controls.Contains("OFF"),"Control changes shown before Apply");
   service.ReviewInDrawing(p,1,IntPtr.Zero);Check(TestWorld.Markers==2&&TestWorld.GraphicsDisposed==1&&TestWorld.Interactions==1&&d.Database.Writes==0,"Drawing review delegates/cleans markers without writes (graphics double)");
   Reject(()=>service.Apply(p,false,null),"Explicit manual-control confirmation required");var result=service.Apply(p,true,null);Check(result.Changed==2&&S(d,11).RimElevation==11&&S(d,12).RimElevation==11,"Batch applies raise and lower");Check(S(d,11).SumpElevation==5&&S(d,11).ControlSumpBy==StructureControlSumpType.ByElevation&&!S(d,11).AutomaticRimSurfaceAdjustment,"Sump preserved with disclosed manual controls");Check(((Pipe)d.Database.Objects[20]).StartPoint.Z==7,"Connected pipe invert unchanged");Check(S(d,11).RefSurfaceId==Id(2)&&S(d,11).NetworkId==Id(1),"References/ownership preserved");Reject(()=>service.Apply(p,true,null),"Committed preview cannot be applied twice");
   d=Reset();service=new ManholeAlignService(d);p=Preview(service);TestWorld.Grade=11.1;Reject(()=>service.Apply(p,true,null),"Stale grading sample aborts");Check(S(d,11).RimElevation==10,"Stale preview leaves model unchanged");
   d=Reset();service=new ManholeAlignService(d);p=Preview(service);TestWorld.FailSetter=12;Reject(()=>service.Apply(p,true,null),"Second setter failure aborts batch");Check(S(d,11).RimElevation==10&&S(d,12).RimElevation==12&&!TestWorld.Commits.Equals(1),"Earlier changes roll back in transaction double");
   d=Reset();service=new ManholeAlignService(d);p=Preview(service);TestWorld.MovePipe=true;Reject(()=>service.Apply(p,true,null),"Native side-effect moving pipe aborts");Check(((Pipe)d.Database.Objects[20]).StartPoint.Z==7&&S(d,11).RimElevation==10,"Pipe side-effect rolled back by double");
   d=Reset();service=new ManholeAlignService(d);p=Preview(service);TestWorld.FailCommit=true;Reject(()=>service.Apply(p,true,null),"Commit failure reported");Check(S(d,11).RimElevation==10,"Commit failure retains original model in double");
   d=Reset();service=new ManholeAlignService(d);p=Preview(service);Reject(()=>service.Apply(p,true,(s,n,total,t)=>{if(n==1)TestWorld.Grade=11.2;}),"Surface change during native updates aborts");Check(S(d,11).RimElevation==10,"Dynamic grading change rolls back in double");
   d=Reset();service=new ManholeAlignService(d);p=Preview(service);TestWorld.FailRegen=true;result=service.Apply(p,true,null);Check(result.Changed==2&&result.DisplayWarning!=null&&S(d,11).RimElevation==11,"Post-commit regen failure not reported as rollback");
   d=Reset();S(d,11).IsReferenceObject=true;service=new ManholeAlignService(d);p=Preview(service);Check(!p.Rows[0].CanChange&&p.Rows[0].Status.Contains("Reference"),"References skipped");
   d=Reset();((LayerTableRecord)d.Database.Objects[99]).IsLocked=true;service=new ManholeAlignService(d);p=Preview(service);Check(p.Rows.All(r=>!r.CanChange),"Locked layers skipped");
   d=Reset();S(d,11).Pressure.Add(Id(300));service=new ManholeAlignService(d);p=Preview(service);Check(p.Rows[0].Status.Contains("Pressure"),"Pressure-connected structures blocked");
   d=Reset();S(d,11).PartType=PartType.StructNull;service=new ManholeAlignService(d);p=Preview(service);Check(!p.Rows[0].CanChange,"Null/non-junction structure blocked");
   d=Reset();S(d,11).Location=new Point3d(99,0,10);service=new ManholeAlignService(d);p=Preview(service);Check(p.Rows[0].Status.Contains("Outside"),"Surface hole/outside has no extrapolated level");
   d=Reset();service=new ManholeAlignService(d);p=Preview(service);((Network)d.Database.Objects[1]).Pipes.Add(Id(999));Reject(()=>service.Apply(p,true,null),"Changed network membership invalidates preview");
   d=Reset();service=new ManholeAlignService(d);p=Preview(service);S(d,11).RimElevation=10.5;Reject(()=>service.Apply(p,true,null),"Changed manhole invalidates preview");
   d=Reset();service=new ManholeAlignService(d);p=Preview(service);p.Rows[0].Selected=false;result=service.Apply(p,true,null);Check(result.Changed==1&&S(d,11).RimElevation==10&&S(d,12).RimElevation==11,"Unchecked manhole retained");
   d=Reset();service=new ManholeAlignService(d);p=Preview(service);p.Rows.ForEach(r=>r.Selected=false);Reject(()=>service.Apply(p,true,null),"No checked changes rejected");Application.DocumentManager.MdiActiveDocument=new Document();Reject(()=>service.Apply(p,true,null),"Active document switch rejected");
   d=Reset();S(d,11).InvalidFamily=true;service=new ManholeAlignService(d);catalog=service.Inspect();Check(catalog.Structures.Count==2&&catalog.Structures[0].Restriction.Contains("Part Family is invalid")&&catalog.Structures[1].Restriction==null,"Invalid family does not prevent dialog inventory; healthy structure retained");
   p=Preview(service);Check(!p.Rows[0].CanChange&&p.Rows[1].CanChange,"Invalid family cannot be selected through preview bypass");result=service.Apply(p,true,null);Check(result.Changed==1&&S(d,11).RimElevation==10&&S(d,12).RimElevation==11,"Healthy manhole applies while invalid family remains untouched");
   d=Reset();S(d,11).PartType=PartType.StructNull;S(d,11).InvalidFamily=true;catalog=new ManholeAlignService(d).Inspect();Check(catalog.Structures[0].Restriction.Contains("Not a junction"),"Null structure rejected before family getter");
   Check(TestWorld.Locks==0&&TestWorld.Transactions==0,"Locks and transactions disposed");Console.WriteLine(tests+" Manhole Align planner/service checks passed. SDK/transaction/graphics doubles only; native geometry, rollback, highlighting, labels/profiles and Undo NOT tested.");return 0;
  }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
 }
}
