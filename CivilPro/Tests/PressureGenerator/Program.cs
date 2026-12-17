using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CivilPro.Models;
using CivilPro.Services;
using CivilPro.Commands;
using Autodesk.AutoCAD.DatabaseServices;
class Program
{
 static int checks;
 static void Check(bool ok,string text){checks++;if(!ok)throw new Exception(text);Console.WriteLine("PASS "+text);}
 static void Reject(Action action,string text){bool rejected=false;try{action();}catch(ArgumentException){rejected=true;}Check(rejected,text);}
 static PressureRouteSegment Line(double x1,double y1,double z1,double x2,double y2,double z2)=>new PressureRouteSegment{Start=new RoutePoint(x1,y1,z1),End=new RoutePoint(x2,y2,z2)};
 static PressureRoute Route(params PressureRouteSegment[] segments)=>new PressureRoute{Source="Source",Handle="ABC",Segments=segments.ToList()};
 static void Review(PressureRoute route,double max=3)=>PressureRoutePlanner.Review(new[]{route},new PressureGeneratorSettings{MaximumDeflectionDegrees=max});
 static T Find<T>(Control root,string name) where T:Control=>root.Controls.Find(name,true).OfType<T>().Single();
 [STAThread] static int Main(){try{
  var straight=Route(Line(0,0,10,10,0,12));Review(straight);Check(straight.Error==null&&straight.BendJoints.Count==0,"Sloped straight segment preserves 3D source");Check(straight.Segments[0].End.Z==12,"Source Z retained");
  var right=Route(Line(0,0,0,10,0,0),Line(10,0,0,10,10,0));Review(right);Check(right.BendJoints.SequenceEqual(new[]{1}),"90 degree turn requests bend");
  var vertical=Route(Line(0,0,0,10,0,0),Line(10,0,0,10,0,10));Review(vertical);Check(vertical.BendJoints.Count==1,"Vertical direction change requests bend");
  double a=2*Math.PI/180;var shallow=Route(Line(0,0,0,10,0,0),Line(10,0,0,10+10*Math.Cos(a),10*Math.Sin(a),0));Review(shallow);Check(shallow.BendJoints.Count==0,"Below maximum deflection stays direct");Review(shallow,1);Check(shallow.BendJoints.Count==1,"Lower maximum deflection changes fitting placement");
  var zero=Route(Line(0,0,0,0,0,0));Review(zero);Check(zero.Error!=null,"Zero length blocked");
  var gap=Route(Line(0,0,0,10,0,0),Line(11,0,0,20,0,0));Review(gap);Check(gap.Error!=null,"Disconnected geometry blocked");
  var turn=Route(Line(0,0,0,10,0,0),Line(10,0,0,1,0,0));Review(turn);Check(turn.Error!=null,"U-turn blocked");
  var closed=Route(Line(0,0,0,10,0,0),Line(10,0,0,10,10,0),Line(10,10,0,0,0,0));Review(closed);Check(closed.Error.Contains("Closed"),"Closed route blocked");
  var arc=new PressureRouteSegment{Start=new RoutePoint(0,0,7),End=new RoutePoint(10,10,7),Bulge=Math.Tan(Math.PI/8)};var curve=Route(arc);Review(curve);Check(curve.Error==null,"Horizontal circular arc accepted");Check(Math.Abs(arc.Point(.5).Z-7)<1e-12,"Arc midpoint preserves level");Check(PressureRoutePlanner.Angle(arc.Tangent(false),new RoutePoint(1,0,0))<1e-5,"Arc start tangent");Check(PressureRoutePlanner.Angle(arc.Tangent(true),new RoutePoint(0,1,0))<1e-5,"Arc end tangent");
  var reversed=new PressureRouteSegment{Start=arc.End,End=arc.Start,Bulge=-arc.Bulge};Check(PressureRoutePlanner.GeometryKey(arc)==PressureRoutePlanner.GeometryKey(reversed),"Reversed arc detected as same geometry");
  var tangent=Route(Line(-10,0,7,0,0,7),arc);Review(tangent);Check(tangent.Error==null&&tangent.BendJoints.Count==0,"Tangent line/arc joint remains exact");
  var corner=Route(Line(0,-10,7,0,0,7),arc);Review(corner);Check(corner.Error!=null,"Bend beside curved segment rejected without changing path");
  var slopingArc=Route(new PressureRouteSegment{Start=new RoutePoint(0,0,0),End=new RoutePoint(10,10,1),Bulge=.5});Review(slopingArc);Check(slopingArc.Error!=null,"Helical approximation rejected");
  var dup1=Route(Line(0,0,0,10,0,0));var dup2=Route(Line(10,0,0,0,0,0));PressureRoutePlanner.Review(new[]{dup1,dup2},new PressureGeneratorSettings());Check(dup2.Error!=null,"Duplicate source geometry blocked");
  var nan=Route(Line(double.NaN,0,0,10,0,0));Review(nan);Check(nan.Error!=null,"Non-finite geometry rejected");
  foreach(double value in new[]{-1,16,double.NaN,double.PositiveInfinity})Reject(()=>PressureRoutePlanner.ValidateSettings(new PressureGeneratorSettings{MaximumDeflectionDegrees=value}),"Invalid deflection "+value);
  Reject(()=>PressureRoutePlanner.ValidateSettings(new PressureGeneratorSettings{NewNetworkName="bad/name"}),"Invalid network name");Reject(()=>PressureRoutePlanner.ValidateSettings(new PressureGeneratorSettings{AlignmentElevation=double.NaN}),"Invalid elevation");
  Reject(()=>PressureRoutePlanner.Review(new PressureRoute[0],new PressureGeneratorSettings()),"Empty selection");
  Reject(()=>PressureRoutePlanner.Review(new[]{Route(Enumerable.Range(0,2001).Select(i=>Line(i,0,0,i+1,0,0)).ToArray())},new PressureGeneratorSettings()),"Bounded batch size");
  var moved=Route(Line(0,0,5,10,0,7));PressureRoutePlanner.ApplyOptions(moved,new PressureGeneratorSettings{VerticalOffset=-2,ReverseDirection=true});Check(moved.Segments[0].Start.Z==5&&moved.Segments[0].End.Z==3,"Offset and reverse preserve 3D path");Check(moved.Segments[0].Start.X==10,"Reverse changes start/end order");
  var reversedCurve=Route(new PressureRouteSegment{Start=arc.Start,End=arc.End,Bulge=arc.Bulge});PressureRoutePlanner.ApplyOptions(reversedCurve,new PressureGeneratorSettings{ReverseDirection=true});Check(Math.Abs(reversedCurve.Segments[0].Bulge+arc.Bulge)<1e-12,"Reverse flips circular bulge sign");Check(PressureRoutePlanner.GeometryKey(reversedCurve.Segments[0])==PressureRoutePlanner.GeometryKey(arc),"Reversed curve remains same geometry");
  Reject(()=>PressureRoutePlanner.ValidateSettings(new PressureGeneratorSettings{VerticalOffset=double.NaN}),"Invalid vertical offset");
  var blocked=Route();blocked.Error="Original read error";Review(blocked);Check(blocked.Error=="Original read error","Read error retained");
  Application.EnableVisualStyles();var service=new PressureGeneratorService();var doc=new Autodesk.AutoCAD.ApplicationServices.Document();var catalog=new PressureGeneratorCatalog{Units="Metres"};catalog.Lists.Add(new PressureGeneratorChoice{Id=new ObjectId(1),Name="Fixture parts list"});
  using(var dialog=new PressurePipeGeneratorDialog(service,doc,catalog)){
   dialog.StartPosition=FormStartPosition.Manual;dialog.Location=new Point(-32000,-32000);dialog.Show();dialog.PerformLayout();
   Check(!Find<Button>(dialog,"Generate").Enabled,"Generate disabled before preview");
   var source=Find<ComboBox>(dialog,"SourceType");Check(source.Items.Count==3,"Three source modes listed");source.SelectedIndex=2;Check(Find<NumericUpDown>(dialog,"AlignmentElevation").Enabled,"Alignment Z enabled only in alignment mode");source.SelectedIndex=0;Check(!Find<NumericUpDown>(dialog,"AlignmentElevation").Enabled,"Polyline uses source elevation");
   Find<Button>(dialog,"SelectSources").PerformClick();Check(Find<Button>(dialog,"Preview").Enabled,"Selected sources enable preview");Find<Button>(dialog,"Preview").PerformClick();Check(Find<Button>(dialog,"Generate").Enabled,"Valid preview enables Generate");
   Find<NumericUpDown>(dialog,"MaximumDeflection").Value=2;Check(!Find<Button>(dialog,"Generate").Enabled,"Setting change invalidates preview");service.Block=true;Find<Button>(dialog,"Preview").PerformClick();Check(!Find<Button>(dialog,"Generate").Enabled,"Blocked source disables whole batch");
   Directory.CreateDirectory("Tests/Artifacts/PressureGenerator");dialog.Size=dialog.MinimumSize;dialog.PerformLayout();
   foreach(string key in new[]{"Generate","Close","Preview","SelectSources","MaximumDeflection","AlignmentElevation","PipeSize","BendFitting","VerticalOffset","ReverseDirection","SelectCreated","OutputLayer"}){var control=dialog.Controls.Find(key,true).Single();var bounds=dialog.RectangleToClient(control.RectangleToScreen(control.ClientRectangle));Check(dialog.ClientRectangle.Contains(bounds),"Minimum-size control fits: "+key);}
   using(var bmp=new Bitmap(dialog.Width,dialog.Height)){dialog.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save("Tests/Artifacts/PressureGenerator/Dialog-minimum.png");}
   Check(Find<CheckBox>(dialog,"SelectCreated").Checked,"Select created parts defaults on");Check(Find<ComboBox>(dialog,"OutputLayer").SelectedIndex==0,"Network layer defaults retained by default");
   var pin=dialog.Controls.Find("CivilProPin",true).OfType<CheckBox>().Single();pin.Checked=true;Check(dialog.TopMost,"Pin works");pin.Checked=false;
  }
  using(var stream=typeof(Program).Assembly.GetManifestResourceStream("GeneratorIcon.xaml")){var image=(System.Windows.Media.DrawingImage)System.Windows.Markup.XamlReader.Load(stream);Check(image.Width==32&&image.Height==32,"32x32 embedded vector icon loads");}
  Console.WriteLine(checks+" Pressure Generator planner/UI/icon checks passed. Autodesk service is doubled for UI; no native Civil 3D generation or rollback tested.");return 0;
 }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}}
}

