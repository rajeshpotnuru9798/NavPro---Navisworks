// UI/planner fixture: NEVER performs native pressure operations or writes DWGs.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CivilPro.Models;
using CivilPro.Services;
namespace CivilPro.Services
{
    public sealed class PressureNetworkSplitService
    {
        public IList<PressureRunOption> Runs(Autodesk.AutoCAD.ApplicationServices.Document document,Autodesk.AutoCAD.DatabaseServices.ObjectId id)=>new List<PressureRunOption>{new PressureRunOption{Name="Supply main",Pipes=12,Length=1000}};
        public string Split(Autodesk.AutoCAD.ApplicationServices.Document document,PressureSplitOptions options,Action<string,int,int,TimeSpan,bool> progress)=>throw new InvalidOperationException("Fixture must never split a drawing");
    }
}
internal static class PressureSplitFixture
{
    private static int checks;
    private static void Check(bool condition,string message){if(!condition)throw new Exception("FAIL: "+message);checks++;}
    private static void Fails(Action action,string message){try{action();}catch(ArgumentException){Check(true,message);return;}throw new Exception("FAIL: "+message);}
    private static IEnumerable<Control> Descendants(Control root){foreach(Control c in root.Controls){yield return c;foreach(var child in Descendants(c))yield return child;}}
    public static void Verify(string folder)
    {
        Check(PressureSplitPlanner.PipeCuts(new[]{1.0,1,1,1,1,1,1},3,PressureSplitBalance.PipeCount,null).SequenceEqual(new[]{2,4}),"Count balancing");
        Check(PressureSplitPlanner.PipeCuts(new[]{10.0,1,1,1},3,PressureSplitBalance.Length,null).SequenceEqual(new[]{1,2}),"Length cuts remain nonempty");
        Check(PressureSplitPlanner.PipeCuts(new[]{1.0,1,1,1,1},3,PressureSplitBalance.Manual,"2;4").SequenceEqual(new[]{2,4}),"Manual pipe ordinals");
        Check(PressureSplitPlanner.RunCuts(90,null,3,PressureSplitBalance.Length,null).SequenceEqual(new[]{30.0,60}),"Run equal path length");
        Check(PressureSplitPlanner.RunCuts(100,new[]{100.0,20,40,60,80},3,PressureSplitBalance.PipeCount,null).SequenceEqual(new[]{20.0,60}),"Run boundaries sorted");
        Check(PressureSplitPlanner.RunCuts(100,null,3,PressureSplitBalance.Manual,"25;75").SequenceEqual(new[]{25.0,75}),"Run manual distances");
        Fails(()=>PressureSplitPlanner.PipeCuts(new[]{1.0},2,PressureSplitBalance.PipeCount,null),"Too many networks rejected");
        Fails(()=>PressureSplitPlanner.ValidateCount(1),"Count lower limit");Fails(()=>PressureSplitPlanner.ValidateCount(101),"Count upper limit");
        Fails(()=>PressureSplitPlanner.Manual("NaN",2),"NaN rejected");Fails(()=>PressureSplitPlanner.Manual("1;1",3),"Duplicate manual breaks rejected");
        Fails(()=>PressureSplitPlanner.Manual("3;2",3),"Descending manual breaks rejected");Fails(()=>PressureSplitPlanner.Manual("1",3),"Wrong manual count rejected");
        Fails(()=>PressureSplitPlanner.PipeCuts(new[]{1.0,1,1},2,PressureSplitBalance.Manual,"1.5"),"Fractional pipe ordinal rejected");
        Fails(()=>PressureSplitPlanner.RunCuts(100,null,2,PressureSplitBalance.Manual,"100"),"End break rejected");
        Fails(()=>PressureSplitPlanner.RunCuts(100,null,2,PressureSplitBalance.Manual,"0"),"Start break rejected");
        Fails(()=>PressureSplitPlanner.PipeCuts(new[]{1.0,double.PositiveInfinity},2,PressureSplitBalance.Length,null),"Infinite length rejected");
        for(int pipes=2;pipes<=25;pipes++)for(int count=2;count<=Math.Min(pipes,10);count++)
        {var cuts=PressureSplitPlanner.PipeCuts(Enumerable.Range(1,pipes).Select(i=>(double)i).ToArray(),count,PressureSplitBalance.Length,null);Check(cuts.Length==count-1&&cuts[0]>0&&cuts.Last()<pipes&&cuts.Zip(cuts.Skip(1),(a,b)=>a<b).All(v=>v),"Length-plan nonempty groups");}
        var networks=new List<PressureNetworkOption>{new PressureNetworkOption{Id=new Autodesk.AutoCAD.DatabaseServices.ObjectId{Value=1},Name="Part-based supply",Pipes=10,Fittings=9},new PressureNetworkOption{Id=new Autodesk.AutoCAD.DatabaseServices.ObjectId{Value=2},Name="Path-based distribution",Pipes=12,Fittings=5,HasPipeRuns=true},new PressureNetworkOption{Id=new Autodesk.AutoCAD.DatabaseServices.ObjectId{Value=3},Name="Reference",Pipes=4,ReadOnly=true}};
        using(var form=new CivilPro.Commands.SplitPressureNetworksDialog(new PressureNetworkSplitService(),new Autodesk.AutoCAD.ApplicationServices.Document(),networks))
        {
            form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);form.Show();form.PerformLayout();form.Update();AllToolsFixture.VerifyTheme(form);
            var controls=Descendants(form).ToList();var copy=controls.OfType<CheckBox>().Single(c=>c.Name!="CivilProPin");var start=controls.OfType<Button>().Single(b=>b.Text=="Split");
            Check(!start.Enabled&&form.ValidateSelection()!=null,"Copy confirmation required");copy.Checked=true;Check(start.Enabled&&form.ValidateSelection()==null,"Part-based settings selectable");
            var network=controls.OfType<ComboBox>().Single(c=>c.Name=="Network");var output=controls.OfType<ComboBox>().Single(c=>c.Name=="OutputMode");var run=controls.OfType<ComboBox>().Single(c=>c.Name=="PipeRun");
            network.SelectedIndex=1;Check(form.ValidateSelection()!=null,"Path-based transfer blocked");output.SelectedIndex=1;Check(run.Enabled&&run.Items.Count==1&&form.ValidateSelection()==null,"Path-based run mode available");
            network.SelectedIndex=0;Check(form.ValidateSelection()!=null,"Part-based run conversion blocked");network.SelectedIndex=2;Check(form.ValidateSelection()!=null,"References blocked");network.SelectedIndex=1;
            var balance=controls.OfType<ComboBox>().Single(c=>c.Name=="Balance");balance.SelectedIndex=2;var manual=controls.OfType<TextBox>().Single(c=>c.Name=="ManualBreaks");Check(manual.Enabled&&form.ValidateSelection()!=null,"Manual values required");manual.Text="100";Check(form.ValidateSelection()==null,"Manual input accepted");
            var bar=controls.OfType<ProgressBar>().Single();Check(bar.Width>150&&bar.Height>=12,"Status visible");
            using(var image=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(image,new Rectangle(Point.Empty,form.Size));image.Save(Path.Combine(folder,"Split-pressure-networks-dialog.png"));}
            form.Size=form.MinimumSize;form.PerformLayout();AllToolsFixture.VerifyTheme(form);
        }
        Console.WriteLine(checks+" pressure split planner/UI checks passed. Autodesk native transfer, Break, profiles and rollback NOT exercised.");
    }
}
