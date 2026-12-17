// Offscreen previews of test-owned windows only. No host/drawing automation.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CivilPro.Models;
namespace CivilPro.Services
{
    public sealed class PipeNetworkMergeService
    {
        public IList<PipeNetworkOption> Inspect(Autodesk.AutoCAD.ApplicationServices.Document document) => new List<PipeNetworkOption> {
            new PipeNetworkOption {Id=new Autodesk.AutoCAD.DatabaseServices.ObjectId {Value=1},Name="Storm main",Pipes=12,Structures=8},
            new PipeNetworkOption {Id=new Autodesk.AutoCAD.DatabaseServices.ObjectId {Value=2},Name="Storm extension",Pipes=6,Structures=4},
            new PipeNetworkOption {Id=new Autodesk.AutoCAD.DatabaseServices.ObjectId {Value=3},Name="Referenced drainage",Pipes=5,ReadOnly=true} };
        public void Merge(Autodesk.AutoCAD.ApplicationServices.Document document,Autodesk.AutoCAD.DatabaseServices.ObjectId target,IList<Autodesk.AutoCAD.DatabaseServices.ObjectId> sources,Action<string,int,int,TimeSpan> progress)
        { throw new InvalidOperationException("UI fixture must not merge drawings"); }
    }
}
internal static class AllToolsFixture
{
    private static IEnumerable<Control> Descendants(Control root)
    { foreach(Control child in root.Controls) { yield return child; foreach(var nested in Descendants(child)) yield return nested; } }
    private static List<Control> Controls(Form form) => Descendants(form).ToList();
    public static void VerifyTheme(Form form)
    {
        if(CivilPro.Ui.DialogTheme.Brand!=Color.FromArgb(165,0,164) || CivilPro.Ui.DialogTheme.Canvas!=Color.FromArgb(250,247,250)) throw new Exception("NavPro palette mismatch");
        var controls=Controls(form); var header=controls.Single(c=>c.Name=="CivilProHeader");
        if(header.Height<70 || header.Width<300 || string.IsNullOrEmpty(header.AccessibleName)) throw new Exception("Theme header missing/inaccessible/clipped: "+form.Text);
        var shell=controls.Single(c=>c.Name=="CivilProShell");
        var pin=controls.OfType<CheckBox>().Single(c=>c.Name=="CivilProPin");bool wasPinned=form.TopMost;
        pin.Checked=true;if(!form.TopMost)throw new Exception("Pin toggle failed: "+form.Text);
        pin.Checked=false;if(form.TopMost)throw new Exception("Unpin toggle failed: "+form.Text);pin.Checked=wasPinned;
        if(shell.Dock!=DockStyle.Fill) throw new Exception("Theme shell must fill dialog.");
        foreach(var c in controls.Where(c=>c is Button||c is TextBox||c is ListBox||c is ComboBox))
            if(c.Font.FontFamily.Name!=CivilPro.Ui.DialogTheme.FontFamilyName)throw new Exception("Shared font missing: "+form.Text+" / "+c.Name);
        foreach(var button in controls.OfType<Button>())
            if(button.Bottom>button.Parent.ClientSize.Height || button.Right>button.Parent.ClientSize.Width) throw new Exception("Action clipped: "+form.Text+" / "+button.Text+" "+button.Bounds+" parent "+button.Parent.ClientSize);
    }
    private static void Show(Form form)
    { form.ShowInTaskbar=false; form.StartPosition=FormStartPosition.Manual; form.Location=new Point(-20000,-20000); form.Show(); form.PerformLayout(); form.Update(); VerifyTheme(form); }
    private static void Render(Form form,string folder,string name)
    { using(var bitmap=new Bitmap(form.Width,form.Height)) { form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,form.Size)); bitmap.Save(Path.Combine(folder,name+".png")); } }
    public static void Verify(string folder)
    {
        using(var form=new CivilPro.Commands.XrefSelectionDialog(new List<XrefCandidate> {new XrefCandidate {Name="Site base",Path="C:/Example/Site.dwg",Type="Attached",Status="Resolved"},new XrefCandidate {Name="Utilities",Path="C:/Example/Utilities.dwg",Type="Overlay",Status="Resolved"}}))
        {
            Show(form); var list=Controls(form).OfType<CheckedListBox>().Single(); var buttons=Controls(form).OfType<Button>().ToList();
            buttons.Single(b=>b.Text=="Clear All").PerformClick(); if(list.CheckedItems.Count!=0) throw new Exception("XREF clear selection failed");
            buttons.Single(b=>b.Text=="Select All").PerformClick(); if(list.CheckedItems.Count!=2) throw new Exception("XREF select all failed");
            bool busyVerified=false; form.BindRequested+=_=> { if(list.Enabled || buttons.Any(b=>b.Enabled)) throw new Exception("Binding must disable unsafe inputs"); busyVerified=true; form.SetBusy("Inspecting references | elapsed 00:00:02 | remaining ≈ calculating",50); };
            buttons.Single(b=>b.Text=="Bind Selected").PerformClick(); if(!busyVerified || !list.Enabled) throw new Exception("Binding busy state/recovery failed");
            var bar=Controls(form).OfType<ProgressBar>().Single(); if(!bar.Visible || bar.Width<150 || bar.Height<12 || bar.Value!=50) throw new Exception("Binding progress clipped or missing");
            Render(form,folder,"Bind-XREF-dialog");
        }
        using(var form=new CivilPro.Commands.SolidExportDialog(new List<CivilPro.Commands.TinSurfaceOption> {
            new CivilPro.Commands.TinSurfaceOption {Id=new Autodesk.AutoCAD.DatabaseServices.ObjectId {Value=1},Name="Existing ground — combined survey TIN surface"},
            new CivilPro.Commands.TinSurfaceOption {Id=new Autodesk.AutoCAD.DatabaseServices.ObjectId {Value=2},Name="Formation level — proposed TIN surface"}}))
        {
            Show(form); var controls=Controls(form); var radios=controls.OfType<RadioButton>().ToList(); var source=controls.OfType<ComboBox>().Single(c=>c.Name=="SourceSurface"); var bottom=controls.OfType<ComboBox>().Single(c=>c.Name=="BottomSurface");
            if(source.Width<400 || bottom.Width<350) throw new Exception("Surface selectors still cramped");
            if(form.ValidateOptions()!=null || form.Value!=0 || form.SelectedSurfaceId.Value!=1) throw new Exception("Zero depth/source selection regression");
            controls.OfType<TextBox>().Single(c=>c.Name=="Depth").Text="-1"; if(form.ValidateOptions()==null) throw new Exception("Negative depth accepted");
            radios.Single(r=>r.Text=="At fixed elevation").Checked=true; controls.OfType<TextBox>().Single(c=>c.Name=="Elevation").Text="-10";
            if(form.ValidateOptions()!=null || form.Value!=-10 || form.UseDepth) throw new Exception("Signed elevation rejected");
            controls.OfType<TextBox>().Single(c=>c.Name=="Elevation").Text=double.NaN.ToString(System.Globalization.CultureInfo.CurrentCulture); if(form.ValidateOptions()==null) throw new Exception("Nonfinite elevation accepted");
            radios.Single(r=>r.Text=="At a surface").Checked=true;
            if(form.ValidateOptions()!=null || !form.AtSurface || form.SelectedSurfaceId.Value!=1 || form.BottomSurfaceId.Value!=2) throw new Exception("Source/reference surface IDs are not independent");
            bottom.SelectedIndex=0; if(form.ValidateOptions()==null) throw new Exception("Self-referenced bottom surface accepted"); bottom.SelectedIndex=1;
            radios.Single(r=>r.Text=="Add to a new drawing").Checked=true;
            if(form.ValidateOptions()==null) throw new Exception("Missing output accepted");
            controls.OfType<TextBox>().Single(c=>c.Name=="OutputDwg").Text=Path.Combine(Path.GetTempPath(),"CivilPro-preview-only.dwg");
            if(form.ValidateOptions()!=null || !form.NewDrawing) throw new Exception("Valid new output rejected");
            Render(form,folder,"Solid-export-dialog");
        }
        using(var form=new CivilPro.Commands.BindProgressDialog()) { Show(form); form.UpdateStatus("Preparing bind operation — elapsed 00:00:02",null); Render(form,folder,"Bind-progress-dialog"); }
        Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument=new Autodesk.AutoCAD.ApplicationServices.Document();
        bool gravityShown=false;
        Autodesk.AutoCAD.ApplicationServices.Application.ModalFixture=form=> { Show(form); Render(form,folder,"Merge-pipe-networks-dialog"); gravityShown=true; form.Close(); };
        try { new CivilPro.Commands.MergePipeNetworksCommand().MergeNetworks(); } finally { Autodesk.AutoCAD.ApplicationServices.Application.ModalFixture=null; }
        if(!gravityShown) throw new Exception("Gravity dialog preview did not run");
        Console.WriteLine("All tools theme fixture: Jacobs shell/font, accessible header, button fit, XREF busy-state recovery/progress, gravity dialog and solid selection/validation verified. No Civil 3D execution or DWG writes.");
    }
}
