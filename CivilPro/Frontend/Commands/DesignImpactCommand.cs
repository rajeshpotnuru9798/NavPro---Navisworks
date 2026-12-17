using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using Autodesk.Civil.ApplicationServices;
using Autodesk.Civil.DatabaseServices;
using CivilPro.Ui;
using CadApplication = Autodesk.AutoCAD.ApplicationServices.Application;
using Label = System.Windows.Forms.Label;

namespace CivilPro.Commands
{
    public sealed class DesignImpactCommand
    {
        [CommandMethod("CIVILPRO_DESIGNIMPACT", CommandFlags.Modal)]
        public void Run()
        {
            var doc = CadApplication.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            try { using (var dialog = new DesignImpactDialog(doc)) CadApplication.ShowModalDialog(dialog); }
            catch (System.Exception ex) { doc.Editor.WriteMessage("\n[CivilPro] Civil Design Impact Simulator: {0}\n", ex.Message); }
        }
    }

    internal sealed class ImpactProfile
    {
        public ObjectId Id; public string Label; public double Start, End;
        public override string ToString() => Label;
    }

    internal sealed class ImpactRow
    {
        public double Station { get; set; }
        public double Existing { get; set; }
        public double Adjustment { get; set; }
        public double Proposed { get; set; }
        public double? ExistingGradePercent { get; set; }
        public double? ProposedGradePercent { get; set; }
    }

    internal static class ImpactMath
    {
        public static bool Finite(double x) => !double.IsNaN(x) && !double.IsInfinity(x);
        public static double Adjustment(double station, double start, double end, double transition, double change)
        {
            if (station < start - transition || station > end + transition) return 0;
            if (station < start) return change * (station - (start - transition)) / transition;
            if (station <= end) return change;
            return change * ((end + transition) - station) / transition;
        }
        public static List<double> Stations(double start, double end, double transition, double interval)
        {
            double first = start - transition, last = end + transition;
            if (!Finite(first) || !Finite(last) || !Finite(interval) || interval <= 0 || last <= first || (last-first)/interval > 10000)
                throw new ArgumentException("Invalid range or interval; use no more than 10,000 sampling intervals.");
            var values = new SortedSet<double> { first, start, end, last };
            for (int i=1; i <= 10000; i++) { double s=first+i*interval; if(s>=last) break; values.Add(s); }
            return values.ToList();
        }
    }

    internal sealed class DesignImpactDialog : Form
    {
        private readonly Autodesk.AutoCAD.ApplicationServices.Document doc;
        private readonly ComboBox profiles = new ComboBox { Dock=DockStyle.Fill, DropDownStyle=ComboBoxStyle.DropDownList };
        private readonly TextBox start = new TextBox { Text="0", Dock=DockStyle.Fill }, end = new TextBox { Text="100", Dock=DockStyle.Fill }, change = new TextBox { Text="0.3", Dock=DockStyle.Fill }, transition = new TextBox { Text="50", Dock=DockStyle.Fill }, interval = new TextBox { Text="10", Dock=DockStyle.Fill };
        private readonly DataGridView grid = new DataGridView { Dock=DockStyle.Fill, ReadOnly=true, AllowUserToAddRows=false, AllowUserToDeleteRows=false, AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill, RowHeadersVisible=false };
        private readonly Label status = new Label { Dock=DockStyle.Fill, AutoSize=false };
        private readonly Button export = new Button { Text="Export CSV", AutoSize=true, Enabled=false };
        private List<ImpactRow> rows; private string reportContext;
        public DesignImpactDialog(Autodesk.AutoCAD.ApplicationServices.Document document)
        {
            doc=document; Text="CivilPro — Civil Design Impact Simulator"; ClientSize=new Size(1050,700); MinimumSize=new Size(900,620); StartPosition=FormStartPosition.CenterScreen; AutoScaleMode=AutoScaleMode.Dpi;
            var root=new TableLayoutPanel { Dock=DockStyle.Fill, Padding=new Padding(12), ColumnCount=1, RowCount=5 };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,175)); root.RowStyles.Add(new RowStyle(SizeType.Absolute,55)); root.RowStyles.Add(new RowStyle(SizeType.Percent,100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute,48)); root.RowStyles.Add(new RowStyle(SizeType.Absolute,45));
            var inputs=new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=4, RowCount=3 };
            inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,140)); inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50)); inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,140)); inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            for(int i=0;i<3;i++)inputs.RowStyles.Add(new RowStyle(SizeType.Percent,33.33f));
            Add(inputs,"Alignment / profile",profiles,0,0); Add(inputs,"Full change start",start,2,0); Add(inputs,"Full change end",end,0,1); Add(inputs,"Vertical change",change,2,1); Add(inputs,"Transition length",transition,0,2); Add(inputs,"Sample interval",interval,2,2); root.Controls.Add(inputs,0,0);
            root.Controls.Add(new Label { Dock=DockStyle.Fill, Text="Read-only screening in drawing units. Linear ramps are hypothetical and may introduce grade breaks. Stations use native numeric stationing. Corridor, utilities, crossfall, criteria and earthworks are NOT assessed." },0,1);
            root.Controls.Add(grid,0,2); root.Controls.Add(status,0,3);
            var actions=new FlowLayoutPanel { Dock=DockStyle.Fill, FlowDirection=System.Windows.Forms.FlowDirection.RightToLeft };
            var close=new Button { Text="Close", AutoSize=true }; var run=new Button { Text="Run scenario", AutoSize=true }; actions.Controls.Add(close); actions.Controls.Add(export); actions.Controls.Add(run); root.Controls.Add(actions,0,4); Controls.Add(root);
            close.Click+=(s,e)=>Close(); run.Click+=(s,e)=>RunScenario(); export.Click+=(s,e)=>Export();
            foreach(Control c in new Control[]{profiles,start,end,change,transition,interval}) { if(c is TextBox t)t.TextChanged+=(s,e)=>InvalidateResults(); else profiles.SelectedIndexChanged+=(s,e)=>InvalidateResults(); }
            DialogTheme.Apply(this,"Civil Design Impact Simulator","Compare a hypothetical profile change • no drawing edits",run);
            LoadProfiles();
        }
        private static void Add(TableLayoutPanel p,string label,Control c,int col,int row) { p.Controls.Add(new Label { Text=label, Dock=DockStyle.Fill, TextAlign=ContentAlignment.MiddleLeft },col,row); p.Controls.Add(c,col+1,row); }
        private void InvalidateResults() { rows=null; export.Enabled=false; grid.DataSource=null; status.Text="Inputs changed. Run the scenario to refresh results."; }
        private void LoadProfiles()
        {
            var notes=new List<string>();
            using(var tr=doc.Database.TransactionManager.StartTransaction())
            {
                var civil=CivilDocument.GetCivilDocument(doc.Database);
                foreach(ObjectId id in civil.GetAlignmentIds())
                {
                    try { var a=(Alignment)tr.GetObject(id,OpenMode.ForRead); foreach(ObjectId pid in a.GetProfileIds()) { try { var p=(Profile)tr.GetObject(pid,OpenMode.ForRead); profiles.Items.Add(new ImpactProfile { Id=pid, Label=a.Name+" / "+p.Name+" ["+pid.Handle+"]", Start=p.StartingStation, End=p.EndingStation }); } catch(System.Exception ex) { notes.Add(ex.Message); } } }
                    catch(System.Exception ex) { notes.Add(ex.Message); }
                }
            }
            if(profiles.Items.Count>0) profiles.SelectedIndex=0;
            status.Text=profiles.Items.Count+" profiles found."+(notes.Count>0?" Some objects could not be read ("+notes.Count+").":"")+" Select a profile and enter native station values.";
        }
        private static double Number(TextBox t,string name) { if(!double.TryParse(t.Text,NumberStyles.Float,CultureInfo.CurrentCulture,out double v)||!ImpactMath.Finite(v))throw new ArgumentException(name+" must be a finite number."); return v; }
        private void RunScenario()
        {
            InvalidateResults();
            try
            {
                var selected=profiles.SelectedItem as ImpactProfile ?? throw new ArgumentException("Select an alignment and profile.");
                double a=Number(start,"Start"), b=Number(end,"End"), d=Number(change,"Vertical change"), t=Number(transition,"Transition"), step=Number(interval,"Interval");
                if(b<=a||t<=0)throw new ArgumentException("End must exceed start, and transition must be greater than zero.");
                var stations=ImpactMath.Stations(a,b,t,step); var result=new List<ImpactRow>();
                using(var tr=doc.Database.TransactionManager.StartTransaction())
                {
                    var p=(Profile)tr.GetObject(selected.Id,OpenMode.ForRead); var alignment=(Alignment)tr.GetObject(p.AlignmentId,OpenMode.ForRead);
                    if((p.IsReferenceObject&&(!p.IsReferenceValid||p.IsReferenceStale))||(alignment.IsReferenceObject&&(!alignment.IsReferenceValid||alignment.IsReferenceStale)))throw new InvalidOperationException("The profile or alignment reference is stale or invalid.");
                    if(stations[0]<p.StartingStation||stations[stations.Count-1]>p.EndingStation)throw new ArgumentException("The complete scenario including transitions must fit within the profile range.");
                    foreach(double station in stations) { double existing=p.ElevationAt(station), delta=ImpactMath.Adjustment(station,a,b,t,d); if(!ImpactMath.Finite(existing)||!ImpactMath.Finite(existing+delta))throw new InvalidOperationException("A profile elevation is unavailable or nonfinite at station "+station+"."); var row=new ImpactRow { Station=station,Existing=existing,Adjustment=delta,Proposed=existing+delta }; if(result.Count>0) { var prev=result[result.Count-1]; double span=station-prev.Station; row.ExistingGradePercent=100*(existing-prev.Existing)/span; row.ProposedGradePercent=100*(row.Proposed-prev.Proposed)/span; } result.Add(row); }
                }
                rows=result; grid.DataSource=rows; reportContext="Drawing: "+doc.Name+" | Profile: "+selected.Label+" | Start: "+a+" | End: "+b+" | Change: "+d+" | Transition: "+t+" | Interval: "+step;
                status.Text=rows.Count+" sampled stations. Grades are average grades between adjacent samples, not design-criteria checks. Drawing unchanged."; export.Enabled=true;
            }
            catch(System.Exception ex) { status.Text=ex.Message; MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning); }
        }
        private void Export()
        {
            if(rows==null)return;
            using(var save=new SaveFileDialog { Filter="CSV file (*.csv)|*.csv", FileName="Civil-Design-Impact.csv", AddExtension=true })
            {
                if(save.ShowDialog(this)!=DialogResult.OK)return;
                try { var lines=new List<string> { "Civil Design Impact Simulator", Csv(reportContext), "Read-only sampled profile scenario; linear transitions; corridor utilities crossfall design criteria and earthworks not assessed.", "Station,Existing,Adjustment,Proposed,Existing average grade %,Proposed average grade %" }; foreach(var r in rows) lines.Add(string.Join(",",new[]{ F(r.Station),F(r.Existing),F(r.Adjustment),F(r.Proposed),r.ExistingGradePercent.HasValue?F(r.ExistingGradePercent.Value):"",r.ProposedGradePercent.HasValue?F(r.ProposedGradePercent.Value):"" })); File.WriteAllLines(save.FileName,lines,Encoding.UTF8); status.Text="CSV exported: "+save.FileName; }
                catch(System.Exception ex) { MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error); }
            }
        }
        private static string F(double n)=>n.ToString("R",CultureInfo.InvariantCulture);
        private static string Csv(string s)=>"\""+(s??"").Replace("\"","\"\"")+"\"";
    }
}
