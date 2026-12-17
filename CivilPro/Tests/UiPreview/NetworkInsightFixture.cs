// Test-owned offscreen forms and DTO reader only; no Autodesk or Excel automation.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using CivilPro.Commands;
using CivilPro.NetworkInsights;

internal static class NetworkInsightFixture
{
    private static IEnumerable<Control> Children(Control root)
    {foreach(Control c in root.Controls){yield return c;foreach(var nested in Children(c))yield return nested;}}
    private static T Find<T>(Control root,string name) where T:Control=>Children(root).OfType<T>().Single(c=>c.Name==name);
    private static void Check(bool ok,string message){if(!ok)throw new Exception("Network insights UI: "+message);}
    private sealed class Reader:INetworkInsightReader
    {
        public Action DuringRead;public InsightRequest Request;
        public InsightCatalog Inspect()
        {
            var c=new InsightCatalog{Drawing="Example design.dwg",Unit="m"};
            c.Networks.Add(new NetworkChoice{Key="Gravity:A",Name="Storm main",Kind="Gravity"});
            c.Networks.Add(new NetworkChoice{Key="Pressure:B",Name="Water main",Kind="Pressure"});
            c.Networks.Add(new NetworkChoice{Key="Gravity:C",Name="Referenced drainage",Kind="Gravity",Reference=true});
            c.Profiles.Add(new ProfileChoice{Key="F1",Name="Finished grade",Alignment="Road A",Type="FG"});return c;
        }
        public UtilitySnapshot Read(InsightRequest request,Action<InsightProgress> progress)
        {
            Request=request;DuringRead?.Invoke();progress(new InsightProgress{Done=3,Total=3,Stage="Reading selected network parts",Elapsed=TimeSpan.FromSeconds(2)});
            var s=new UtilitySnapshot{Drawing="Example design.dwg",Unit="m",Profile=request.ProfileKey==null?null:"Road A / Finished grade",CapturedUtc=DateTime.UtcNow};
            s.SelectedNetworks.AddRange(request.Networks);
            s.Parts.Add(new UtilityRecord{Handle="11",Network="Storm main",NetworkKind="Gravity",Kind="Pipe",Name="SW-01",Family="Concrete pipe",Size="450 mm",Material="Concrete",Length=35.2,LengthBasis="Pipe.Length3D",SlopePercent=.2,AdverseFlow=false,MinimumCover=.7,CoverNote="Reference-surface native minimum",StartConnection="12",EndConnection="13",RuleSet="Project drainage",ProfileChecked=request.ProfileKey==null?0:request.ProfileSamples,ProfileRequested=request.ProfileSamples,ProfileClearance=.15,ProfileNote="Sampled longitudinal clearance"});
            s.Parts.Add(new UtilityRecord{Handle="12",Network="Storm main",NetworkKind="Gravity",Kind="Structure",Name="MH-01",Family="Circular manhole",Size="1200 mm",Material="Concrete",Rim=10,Sump=8,Connections=2,RuleSet="Project drainage"});
            s.Parts.Add(new UtilityRecord{Handle="21",Network="Water main",NetworkKind="Pressure",Kind="Pipe",Name="WM-01",Family="Ductile iron",Size="DN150",Material="Not exposed as civil part material",Length=60,LengthBasis="Length3DCenterToCenter",MinimumCover=1.1,StartConnection="22",EndConnection="23",ProfileRequested=request.ProfileSamples,ProfileNote="Reference alignment differs from selected profile"});
            s.Notes.Add("Fixture: native/custom rule execution is not certified; no drawing changes.");return s;
        }
    }
    public static void Verify(string artifacts)
    {
        string output=Path.Combine(Path.GetFullPath(artifacts),"NetworkInsightsUI");Directory.CreateDirectory(output);
        foreach(bool review in new[]{true,false})using(var form=new NetworkInsightDialog(new Reader(),new Reader().Inspect(),review))
        {
            form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);form.Show();form.PerformLayout();
            AllToolsFixture.VerifyTheme(form);
            var list=Find<CheckedListBox>(form,"Networks");var confirm=Find<CheckBox>(form,"ConfirmedCriteria");var folder=Find<TextBox>(form,"OutputFolder");var run=Find<Button>(form,"Run");
            Check(list.CheckedItems.Count==2&&!list.GetItemChecked(2),"references must be unchecked by default");
            Check(!run.Enabled&&form.ValidateInputs()!=null,"unconfirmed inputs accepted");
            folder.Text=output;confirm.Checked=true;
            if(review)
            {
                Check(form.ValidateInputs()!=null,"missing design profile accepted silently");
                Find<ComboBox>(form,"DesignProfile").SelectedIndex=1;Check(!confirm.Checked,"profile change did not invalidate confirmation");confirm.Checked=true;
                Find<NumericUpDown>(form,"MinimumSlope").Value=.6M;Check(!confirm.Checked,"limit change did not invalidate confirmation");confirm.Checked=true;
            }
            Check(form.ValidateInputs()==null&&run.Enabled,"valid settings rejected");
            list.SetItemChecked(1,false);Check(!confirm.Checked,"selection change did not invalidate confirmation");list.SetItemChecked(1,true);confirm.Checked=true;
            foreach(Size size in new[]{form.Size,form.MinimumSize})
            {
                form.Size=size;form.PerformLayout();AllToolsFixture.VerifyTheme(form);
                var bar=Find<ProgressBar>(form,"Progress");Check(bar.Height>=12&&bar.Width>=100,"progress bar clipped");
                foreach(var c in Children(form).Where(c=>c.Visible&&(c is NumericUpDown||c is ComboBox)))Check(c.Bottom<=c.Parent.ClientSize.Height&&c.Right<=c.Parent.ClientSize.Width,"setting clipped: "+c.Name);
                foreach(var c in Children(form).Where(c=>c.Visible&&(c is Button||c is NumericUpDown||c is ProgressBar)))
                {var at=form.PointToClient(c.PointToScreen(Point.Empty));Check(at.X+c.Width<=form.ClientSize.Width&&at.Y+c.Height<=form.ClientSize.Height,"outside visible form: "+c.Name+" / "+c.Text);}
            }
            // DoEvents is used ONLY in this isolated UI test, never inside host work.
            var task=form.RunWorkflowAsync();var deadline=DateTime.UtcNow.AddSeconds(20);
            while(!task.IsCompleted&&DateTime.UtcNow<deadline){Application.DoEvents();System.Threading.Thread.Sleep(5);}Check(task.IsCompleted,"workflow timed out");task.GetAwaiter().GetResult();
            Check(File.Exists(form.LastReportPath),"automatic workbook not produced: "+Find<Label>(form,"Stage").Text);
            Check(Find<ProgressBar>(form,"Progress").Value==100,"completion not displayed");
            Check(Find<DataGridView>(form,"Results").ReadOnly&&Find<DataGridView>(form,"UtilitySchedule").ReadOnly,"schedule should be read only");
            Check(review?form.LastReview!=null:form.LastTakeoff!=null,"missing preview results");
            var tabs=Children(form).OfType<TabControl>().Single();
            for(int i=0;i<tabs.TabPages.Count;i++)
            {
                tabs.SelectedIndex=i;form.PerformLayout();form.Update();using(var bmp=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bmp,new Rectangle(Point.Empty,form.Size));bmp.Save(Path.Combine(output,(review?"DesignReview":"QuantityTakeoff")+"-"+i+".png"));}
            }
        }
        // Native-stage safety and explicit opt-out checked on a separate test form.
        var fake=new Reader();using(var form=new NetworkInsightDialog(fake,fake.Inspect(),true))
        {
            form.ShowInTaskbar=false;form.Location=new Point(-20000,-20000);form.Show();Find<TextBox>(form,"OutputFolder").Text=output;Find<CheckBox>(form,"CompareProfile").Checked=false;Find<CheckBox>(form,"ConfirmedCriteria").Checked=true;
            fake.DuringRead=()=>Check(!Find<Button>(form,"Run").Enabled&&!Children(form).OfType<Button>().Single(b=>b.Text=="Cancel processing").Enabled,"unsafe native-stage action enabled");
            var task=form.RunWorkflowAsync();while(!task.IsCompleted){Application.DoEvents();System.Threading.Thread.Sleep(5);}task.GetAwaiter().GetResult();
            Check(fake.Request.ProfileKey==null&&form.LastReview.Findings.Any(f=>f.Status=="Not checked"),"explicit profile opt-out not recorded");
        }
        Console.WriteLine("Network Insights UI: confirmations, profile selection/opt-out, reference defaults, minimum-size controls, read-only previews, safe native-stage controls, automatic Excel and both dialogs' three tabs verified with DTO fixtures only.");
    }
}
