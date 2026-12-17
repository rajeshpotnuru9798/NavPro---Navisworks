using System;
using System.Collections.Generic;
using CivilPro.Revizto;
class Program
{
 static int checks;
 static void Check(bool ok){checks++;if(!ok)throw new Exception("Check "+checks+" failed");}
 static void Reject(Action action){bool rejected=false;try{action();}catch(ArgumentException){rejected=true;}catch(InvalidOperationException){rejected=true;}catch(FormatException){rejected=true;}Check(rejected);}
 [STAThread] static int Main(){try{
  Check(ClashMatchPolicy.ObjectKey("9223372036854775807")=="9223372036854775807");
  Check(ClashMatchPolicy.ObjectKey("-9223372036854775808")=="-9223372036854775808");
  Reject(()=>ClashMatchPolicy.ObjectKey("9223372036854775808"));
  Reject(()=>ClashMatchPolicy.ObjectKey("AF12"));
  var row=ReviztoJson.Parse("{\"number\":1,\"sourceA\":\"Pipes\",\"objectAReviztoId\":\"9007199254740993\",\"objectBReviztoId\":null,\"coordinates\":{\"x\":0,\"y\":0,\"z\":0}}");
  var clash=ReviztoJson.Clash(row,"test");Check(clash.A.ObjectId=="9007199254740993");Check(clash.B.ObjectId=="");Check(clash.Coordinates!=null&&clash.Coordinates.X==0);
  row["objectAReviztoId"]=9007199254740993L;Reject(()=>ReviztoJson.Clash(row,"test"));
  var alignment=new CoordinateAlignment{Scale=.3048};Reject(()=>alignment.Transform(new ClashPoint()));alignment.Confirmed=true;
  Check(Math.Abs(alignment.Transform(new ClashPoint{X=10}).X-3.048)<1e-10);
  alignment.RotationDegrees=90;alignment.OffsetX=100;Check(Math.Abs(alignment.Transform(new ClashPoint{X=10}).Y-3.048)<1e-10);
  alignment.Scale=double.NaN;Reject(()=>alignment.Transform(new ClashPoint()));
  string project=Guid.NewGuid().ToString(), fingerprint=Guid.NewGuid().ToString(),version=Guid.NewGuid().ToString();
  var entry=new ClashMappingEntry{Model="Pipes",ReviztoObjectId="9007199254740993",Handle="ABC",DrawingVersion=version};
  var map=new ClashMapping{ProjectUuid=project,DrawingFingerprint=fingerprint,Entries=new List<ClashMappingEntry>{entry}};
  var drawing=new DrawingIdentity{Fingerprint=fingerprint,Version=version};ClashMatchPolicy.Validate(map);
  Check(ClashMatchPolicy.Match(map,project,drawing,clash.A)==entry);
  Check(ClashMatchPolicy.Match(map,project,drawing,new ClashSide{Model="Other",ObjectId=clash.A.ObjectId})==null);
  Reject(()=>ClashMatchPolicy.Match(map,Guid.NewGuid().ToString(),drawing,clash.A));
  drawing.Version=Guid.NewGuid().ToString();Reject(()=>ClashMatchPolicy.Match(map,project,drawing,clash.A));
  map.Entries.Add(entry);Reject(()=>ClashMatchPolicy.Validate(map));
  Check(ReviztoOAuthSession.Challenge("dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk")=="E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM");
  Check(ReviztoOAuthSession.RandomValue().Length==43);
  System.Windows.Forms.Application.EnableVisualStyles();
  using(var host=new System.Windows.Forms.Form{ClientSize=new System.Drawing.Size(800,950)})
  using(var ui=new CivilPro.Commands.ReviztoClashesControl(()=>new DrawingIdentity{Name="TEST ONLY",Fingerprint=fingerprint,Version=version,Units="Metres",FeetToDrawingUnits=.3048},r=>{},r=>{})){
   host.Controls.Add(ui);host.StartPosition=System.Windows.Forms.FormStartPosition.Manual;host.Location=new System.Drawing.Point(-32000,-32000);host.Show();host.PerformLayout();ui.PerformLayout();
   using(var bitmap=new System.Drawing.Bitmap(800,950)){host.DrawToBitmap(bitmap,new System.Drawing.Rectangle(0,0,800,950));System.IO.Directory.CreateDirectory("Tests/Artifacts/Revizto");bitmap.Save("Tests/Artifacts/Revizto/Palette.png");}
   Check(ui.Controls.Count>0);
  }
  using(var stream=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("ReviztoIcon.xaml")){
   var icon=System.Windows.Markup.XamlReader.Load(stream) as System.Windows.Media.DrawingImage;Check(icon!=null&&icon.Width>0);
  }
  Console.WriteLine(checks+" Revizto policy/JSON/PKCE/UI/icon checks passed. No live Revizto or Autodesk integration executed.");return 0;
 }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}}
}
