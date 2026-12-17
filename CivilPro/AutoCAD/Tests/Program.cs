using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Windows.Forms;
using CivilPro.LabelOverlap;
namespace Autodesk.AutoCAD.DatabaseServices{public struct ObjectId{public int Value;}}
namespace Autodesk.AutoCAD.Geometry{public struct Point3d{public double X,Y,Z;public Point3d(double x,double y,double z){X=x;Y=y;Z=z;}public override string ToString()=>X+", "+Y+", "+Z;}}
namespace CivilPro.LabelOverlap
{
 public sealed class LabelOverlapService
 {
  public LabelWindowContext State=new LabelWindowContext{Available=true};public bool Exact;public double X,Y;
  public LabelWindowContext WindowContext()=>State;
  public List<OverlapElement> ScanCatalog()=>OverlapCategories.All.Select((c,i)=>new OverlapElement{Key=i.ToString(),Category=c,Name="Fixture "+c,LabelCount=1}).ToList();
  public void SetScope(string c,IEnumerable<string> keys){OverlapCategories.CheckedEntries(c,keys,ScanCatalog());}
  public OverlapPlan Preview(double gap,double radius,Action<string,int,int,TimeSpan> progress,bool exactOffset=false,double offsetX=0,double offsetY=0)
  {
   Exact=exactOffset;X=offsetX;Y=offsetY;var plan=new OverlapPlan{Gap=gap,DrawingRevision=State.Revision,Summary="Detached AutoCAD fixture; no drawing modified."};
   plan.Rows.Add(new OverlapMove{Id=new Autodesk.AutoCAD.DatabaseServices.ObjectId{Value=1},Include=true,Handle="A1",Type="MText",Layer="Notes",Status="Ready",Stamp="fixture",Original=new Autodesk.AutoCAD.Geometry.Point3d(0,0,0),Target=new Autodesk.AutoCAD.Geometry.Point3d(exactOffset?X:5,exactOffset?Y:2,0)});
   double dx=exactOffset?X:5,dy=exactOffset?Y:2;plan.Envelopes.Add(new OverlapEnvelope{Handle="A1",MinX=-1,MinY=-1,MaxX=1,MaxY=1,AfterMinX=dx-1,AfterMinY=dy-1,AfterMaxX=dx+1,AfterMaxY=dy+1,Conflicting=true,Moved=true});return plan;
  }
  public int Apply(OverlapPlan p,Action<string,int,int,TimeSpan> progress)=>throw new Exception("Fixture must not execute native Apply.");
 }
}
internal static class Program
{
 static int count;static void Check(bool ok,string why){if(!ok)throw new Exception(why);count++;}
 static IEnumerable<Control> All(Control root){foreach(Control c in root.Controls){yield return c;foreach(var child in All(c))yield return child;}}
 static void Metadata(string path,string framework)
 {
  using var stream=File.OpenRead(path);using var pe=new PEReader(stream);var reader=pe.GetMetadataReader();
  var references=reader.AssemblyReferences.Select(h=>reader.GetString(reader.GetAssemblyReference(h).Name)).ToList();
  Check(!references.Any(n=>n.StartsWith("Aecc")||n.StartsWith("AecBase")),"AutoCAD DLL must not reference Civil assemblies.");
  Check(new[]{"AcMgd","AcDbMgd","AcCoreMgd"}.All(n=>references.Contains(n,StringComparer.OrdinalIgnoreCase)),"AutoCAD API references missing.");
  var commands=new List<string>();string target=null;
  foreach(var handle in reader.CustomAttributes)
  {
   var attribute=reader.GetCustomAttribute(handle);if(attribute.Constructor.Kind!=HandleKind.MemberReference)continue;
   var member=reader.GetMemberReference((MemberReferenceHandle)attribute.Constructor);if(member.Parent.Kind!=HandleKind.TypeReference)continue;
   var type=reader.GetTypeReference((TypeReferenceHandle)member.Parent);string name=reader.GetString(type.Name);
   var blob=reader.GetBlobReader(attribute.Value);if(blob.ReadUInt16()!=1)continue;
   if(name=="CommandMethodAttribute")commands.Add(blob.ReadSerializedString());
   if(name=="TargetFrameworkAttribute")target=blob.ReadSerializedString();
  }
  Check(target==framework,"Unexpected framework: "+target);
  var expected=new[]{"CIVILPRO_ACAD_BINDXREF","CIVILPRO_ACAD_EXPORTQUEUE","CIVILPRO_ACAD_DWGPDFEXPORT","CIVILPRO_ACAD_CONTACTINFO","CIVILPRO_ACAD_LABELOVERLAPPER"};
  Check(commands.OrderBy(x=>x).SequenceEqual(expected.OrderBy(x=>x)),"AutoCAD command registrations differ.");
  Check(reader.ManifestResources.Select(h=>reader.GetString(reader.GetManifestResource(h).Name)).Contains("CivilPro.Frontend.Assets.LabelOverlapper.xaml"),"Embedded overlap icon missing.");
 }
 [STAThread]static int Main(string[] args)
 {
  try
  {
   Metadata("AutoCAD/2024/bin/Release/net48/CivilPro.AutoCAD.dll",".NETFramework,Version=v4.8");
   Metadata("AutoCAD/2025/bin/Release/net8.0-windows/CivilPro.AutoCAD.dll",".NETCoreApp,Version=v8.0");
   Check(OverlapCategories.All.SequenceEqual(new[]{"Single-line text","Multiline text","Multileaders","Dimensions","Other annotation (fixed)"}),"Wrong AutoCAD categories.");
   Check(LabelOffsetSettings.Candidates(true,5,-2,25).Single().Item2==-2,"Signed offset lost.");
   Application.EnableVisualStyles();var service=new LabelOverlapService();
   using(var form=new CivilPro.Commands.LabelOverlapperDialog(service))
   {
    form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);form.ShowInTaskbar=false;form.Show();Application.DoEvents();
    var controls=All(form).ToList();var category=controls.OfType<ComboBox>().Single();var items=controls.OfType<CheckedListBox>().Single();var preview=controls.OfType<Button>().Single(b=>b.Text=="Scan / Preview");var apply=controls.OfType<Button>().Single(b=>b.Text=="Apply checked moves");
    Check(category.Items.Count==5&&!preview.Enabled&&!apply.Enabled,"Empty AutoCAD scope must disable actions.");
    items.SetItemChecked(0,true);preview.PerformClick();Check(apply.Enabled,"Checked AutoCAD annotation must preview.");
    var exact=controls.OfType<CheckBox>().Single(c=>c.Name=="ExactLabelOffset");exact.Checked=true;controls.OfType<NumericUpDown>().Single(n=>n.Name=="LabelOffsetX").Value=5;controls.OfType<NumericUpDown>().Single(n=>n.Name=="LabelOffsetY").Value=-2;preview.PerformClick();Check(service.Exact&&service.X==5&&service.Y==-2,"Exact offsets not passed to AutoCAD adapter.");
    Directory.CreateDirectory("Tests/Artifacts/AutoCAD");form.Size=form.MinimumSize;form.PerformLayout();
    foreach(var button in controls.OfType<Button>()){var p=form.PointToClient(button.PointToScreen(Point.Empty));Check(p.X>=0&&p.Y>=0&&p.X+button.Width<=form.ClientSize.Width&&p.Y+button.Height<=form.ClientSize.Height,"AutoCAD dialog action clipped.");}
    using(var bitmap=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,form.Size));bitmap.Save("Tests/Artifacts/AutoCAD/LabelOverlapper.png");}
    service.State.Revision++;form.UpdateHostContext();Check(!apply.Enabled&&items.Items.Count==0,"Edited drawing must invalidate AutoCAD preview.");form.Close();
   }
   Console.WriteLine(count+" AutoCAD metadata/policy/UI checks passed. No native AutoCAD drawing operations or integration tested.");return 0;
  }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
 }
}
