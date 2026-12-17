using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using CivilPro.NetworkInsights;

namespace CivilPro.Commands
{
    public sealed class NetworkInsightDialog:Form
    {
        private readonly INetworkInsightReader reader;private InsightCatalog catalog;private readonly bool review;
        private readonly CheckedListBox networks=new CheckedListBox{Name="Networks",Dock=DockStyle.Fill,CheckOnClick=true,IntegralHeight=false,HorizontalScrollbar=true};
        private readonly ComboBox profile=new ComboBox{Name="DesignProfile",DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill};
        private readonly ComboBox outputUnits=new ComboBox{Name="OutputUnits",DropDownStyle=ComboBoxStyle.DropDownList,Width=190};
        private readonly CheckBox compareProfile=new CheckBox{Name="CompareProfile",Text="Compare design profile (uncheck to report not checked)",AutoSize=true,Checked=true};
        private readonly NumericUpDown minSlope=Number("MinimumSlope",.5M),maxSlope=Number("MaximumSlope",10M),minCover=Number("MinimumCover",.9M),profileClearance=Number("ProfileClearance",.3M),offset=Number("MaximumProfileOffset",1M),samples=Number("ProfileSamples",21M);
        private readonly CheckBox confirmed=new CheckBox{Name="ConfirmedCriteria",Dock=DockStyle.Fill,Text="I have checked the project limits and units. Initial values are examples, not approved design standards.",AutoSize=false};
        private readonly TextBox folder=new TextBox{Name="OutputFolder",Dock=DockStyle.Fill};
        private readonly Label unitLabel=new Label{AutoSize=true,Dock=DockStyle.Fill};
        private readonly Label stage=new Label{Name="Stage",Dock=DockStyle.Fill,AutoEllipsis=true,Text="Select networks and settings. Drawing remains unchanged."};
        private readonly Label timing=new Label{Dock=DockStyle.Fill,AutoEllipsis=true,Text="Elapsed 00:00:00 | Approximate remaining: unavailable"};
        private readonly ProgressBar progress=new ProgressBar{Name="Progress",Dock=DockStyle.Fill};
        private readonly DataGridView results=Grid("Results"),schedule=Grid("UtilitySchedule");
        private readonly TextBox summary=new TextBox{Name="Summary",Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,WordWrap=false};
        private readonly Button run=new Button{Name="Run",Dock=DockStyle.Fill},close=new Button{Text="Close",Dock=DockStyle.Fill},cancel=new Button{Text="Cancel processing",Dock=DockStyle.Fill,Enabled=false},open=new Button{Text="Open Excel report",Dock=DockStyle.Fill,Enabled=false},refresh=new Button{Text="Refresh model list",Dock=DockStyle.Fill};
        private readonly TabControl tabs=new TabControl{Dock=DockStyle.Fill};
        public bool WorkflowBusy=>busy;
        private CancellationTokenSource cancellation;private bool busy,nativeStage;public string LastReportPath{get;private set;}
        private readonly System.Windows.Forms.Timer clock=new System.Windows.Forms.Timer{Interval=500};
        private Stopwatch operationWatch;
        private readonly System.Collections.Generic.List<Control> inputButtons=new System.Collections.Generic.List<Control>();
        public UtilitySnapshot LastSnapshot{get;private set;}public ReviewReport LastReview{get;private set;}public TakeoffReport LastTakeoff{get;private set;}
        private static NumericUpDown Number(string name,decimal value)=>new NumericUpDown{Name=name,Value=value,DecimalPlaces=3,Minimum=0,Maximum=1000000,Increment=.1M,Width=100,Dock=DockStyle.Fill};
        private static DataGridView Grid(string name)=>new DataGridView{Name=name,Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AutoGenerateColumns=true,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.DisplayedCells,RowHeadersVisible=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect};
        private static void Field(TableLayoutPanel table,string label,Control control,int row){table.Controls.Add(new Label{Text=label,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,row);table.Controls.Add(control,1,row);}
        public NetworkInsightDialog(INetworkInsightReader reader,InsightCatalog catalog,bool review)
        {
            this.reader=reader??throw new ArgumentNullException(nameof(reader));this.catalog=catalog??throw new ArgumentNullException(nameof(catalog));this.review=review;
            string title=review?"Design Review Assistant":"Smart Quantity Takeoff Tool";Text="CivilPro — "+title;ClientSize=new Size(1180,770);MinimumSize=new Size(1080,800);Font=new Font("Segoe UI",9F);StartPosition=FormStartPosition.CenterParent;AutoScaleMode=AutoScaleMode.Dpi;
            run.Text=review?"Analyze & create report":"Generate BOQ & Excel";
            var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=7,Padding=new Padding(14)};
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,review?272:150));root.RowStyles.Add(new RowStyle(SizeType.Absolute,38));root.RowStyles.Add(new RowStyle(SizeType.Absolute,42));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,76));root.RowStyles.Add(new RowStyle(SizeType.Absolute,72));root.RowStyles.Add(new RowStyle(SizeType.Absolute,42));Controls.Add(root);
            var selection=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1};selection.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,38));selection.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,62));root.Controls.Add(selection,0,0);
            var left=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=3,ColumnCount=1};left.RowStyles.Add(new RowStyle(SizeType.Absolute,25));left.RowStyles.Add(new RowStyle(SizeType.Percent,100));left.RowStyles.Add(new RowStyle(SizeType.Absolute,34));left.Controls.Add(new Label{Text="NETWORKS — references are unchecked by default",Dock=DockStyle.Fill},0,0);left.Controls.Add(networks,0,1);
            var checks=new FlowLayoutPanel{Dock=DockStyle.Fill};var all=new Button{Text="Select local",AutoSize=true};var none=new Button{Text="Clear",AutoSize=true};checks.Controls.Add(all);checks.Controls.Add(none);left.Controls.Add(checks,0,2);selection.Controls.Add(left,0,0);
            var settings=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=review?7:3,Padding=new Padding(12,0,0,0)};settings.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,280));settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));selection.Controls.Add(settings,1,0);
            if(review)
            {
                for(int i=0;i<7;i++)settings.RowStyles.Add(new RowStyle(SizeType.Absolute,33));
                var slope=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3};slope.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,45));slope.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,10));slope.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,45));slope.Controls.Add(minSlope,0,0);slope.Controls.Add(new Label{Text="to",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter},1,0);slope.Controls.Add(maxSlope,2,0);
                Field(settings,"Gravity slope range (%)",slope,0);Field(settings,"Minimum reference-surface cover",minCover,1);Field(settings,"Minimum profile-to-crown clearance",profileClearance,2);Field(settings,"Design profile / alignment",profile,3);Field(settings,"Maximum offset from profile alignment",offset,4);Field(settings,"Samples per pipe (3–101)",samples,5);settings.Controls.Add(compareProfile,0,6);settings.SetColumnSpan(compareProfile,2);samples.DecimalPlaces=0;samples.Minimum=3;samples.Maximum=101;
            }
            else
            {
                settings.RowStyles.Add(new RowStyle(SizeType.Absolute,38));settings.RowStyles.Add(new RowStyle(SizeType.Absolute,50));settings.RowStyles.Add(new RowStyle(SizeType.Percent,100));outputUnits.Items.AddRange(new object[]{"Model units","Metres","Feet"});outputUnits.SelectedIndex=0;Field(settings,"BOQ length reporting unit",outputUnits,0);
                var hint=new Label{Text="Native pipe lengths and existing structure/fitting/appurtenance counts. No rates, excavation, wastage or deductions inferred.",Dock=DockStyle.Fill};settings.Controls.Add(hint,0,1);settings.SetColumnSpan(hint,2);confirmed.Text="I have checked the selected networks, reference inclusion, measurement basis and model units.";
            }
            settings.Controls.Add(unitLabel,0,review?7:2);if(review){settings.RowCount=8;settings.RowStyles.Add(new RowStyle(SizeType.Absolute,17));}settings.SetColumnSpan(unitLabel,2);
            var destination=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=4};destination.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,100));destination.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));destination.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,100));destination.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,140));destination.Controls.Add(new Label{Text="Report folder",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,0);destination.Controls.Add(folder,1,0);var browse=new Button{Text="Browse…",Dock=DockStyle.Fill};destination.Controls.Add(browse,2,0);destination.Controls.Add(refresh,3,0);root.Controls.Add(destination,0,1);root.Controls.Add(confirmed,0,2);
            var resultTab=new TabPage(review?"Review findings":"BOQ preview");resultTab.Controls.Add(results);tabs.TabPages.Add(resultTab);var scheduleTab=new TabPage("Utility schedule");scheduleTab.Controls.Add(schedule);tabs.TabPages.Add(scheduleTab);var summaryTab=new TabPage("Summary / scope");summaryTab.Controls.Add(summary);tabs.TabPages.Add(summaryTab);root.Controls.Add(tabs,0,3);
            root.Controls.Add(new Label{Dock=DockStyle.Fill,Text=review?"Read-only screening, not full Civil rule certification. ApplyRules is never run. Profile clearance is sampled against a longitudinal profile, not crossfall or a continuous clash test. Mismatched alignments, excessive offsets and missing data are reported as not checked. Limits are in MODEL units.":"BOQ is an unpriced model snapshot. Gravity length: Pipe.Length3D; pressure length: Length3DCenterToCenter. Dimensions, coordinates and elevations stay in native model units. Incomplete metadata/lengths remain visible; existing reports are never overwritten.",Padding=new Padding(0,6,0,0)},0,4);
            var status=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=3,ColumnCount=1};status.RowStyles.Add(new RowStyle(SizeType.Absolute,24));status.RowStyles.Add(new RowStyle(SizeType.Absolute,24));status.RowStyles.Add(new RowStyle(SizeType.Percent,100));status.Controls.Add(stage,0,0);status.Controls.Add(timing,0,1);status.Controls.Add(progress,0,2);root.Controls.Add(status,0,5);
            var actions=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=5};actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));foreach(int width in new[]{190,160,150,90})actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,width));actions.Controls.Add(run,1,0);actions.Controls.Add(open,2,0);actions.Controls.Add(cancel,3,0);actions.Controls.Add(close,4,0);root.Controls.Add(actions,0,6);AcceptButton=run;CancelButton=close;
            all.Click+=(s,e)=>{for(int i=0;i<networks.Items.Count;i++)networks.SetItemChecked(i,!((NetworkChoice)networks.Items[i]).Reference);};none.Click+=(s,e)=>{for(int i=0;i<networks.Items.Count;i++)networks.SetItemChecked(i,false);};
            inputButtons.AddRange(new Control[]{all,none,browse});
            browse.Click+=(s,e)=>{using(var picker=new FolderBrowserDialog{Description="Choose an existing folder for a new formatted Excel report",SelectedPath=folder.Text})if(picker.ShowDialog(this)==DialogResult.OK)folder.Text=picker.SelectedPath;};
            refresh.Click+=(s,e)=>{try{this.catalog=reader.Inspect();FillCatalog();}catch(Exception ex){stage.Text=ex.Message;}};
            run.Click+=async(s,e)=>await RunWorkflowAsync();cancel.Click+=(s,e)=>{cancellation?.Cancel();cancel.Enabled=false;stage.Text="Cancellation requested; awaiting a safe processing boundary.";};close.Click+=(s,e)=>Close();
            open.Click+=(s,e)=>{if(!string.IsNullOrEmpty(LastReportPath)&&File.Exists(LastReportPath))try{Process.Start(new ProcessStartInfo(LastReportPath){UseShellExecute=true});}catch(Exception ex){MessageBox.Show(this,ex.Message,"Open report");}};
            foreach(var n in new[]{minSlope,maxSlope,minCover,profileClearance,offset,samples})n.ValueChanged+=(s,e)=>InvalidateReview();profile.SelectedIndexChanged+=(s,e)=>InvalidateReview();compareProfile.CheckedChanged+=(s,e)=>InvalidateReview();outputUnits.SelectedIndexChanged+=(s,e)=>InvalidateReview();networks.ItemCheck+=(s,e)=>InvalidateReview();confirmed.CheckedChanged+=(s,e)=>UpdateActions();folder.TextChanged+=(s,e)=>UpdateActions();FormClosing+=(s,e)=>{if(busy){e.Cancel=true;if(!nativeStage)cancellation?.Cancel();}};
            // Explicit percentage columns keep one-column tables from retaining a
            // content-derived width when the shared shell is resized smaller.
            left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            checks.Margin=Padding.Empty;
            status.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            clock.Tick+=(s,e)=>{if(busy&&!nativeStage&&operationWatch!=null)timing.Text="Elapsed "+operationWatch.Elapsed.ToString(@"hh\:mm\:ss")+" | Approximate remaining unavailable during calculation/file verification";};
            Disposed+=(s,e)=>clock.Dispose();
            FillCatalog();CivilPro.Ui.DialogTheme.Apply(this,title,review?"Read-only network checks, selected design profile and automatic Excel review reports.":"Traceable network quantities, BOQ grouping and formatted Excel utility schedules.",run);
        }
        private void FillCatalog()
        {
            LastReportPath=null;LastSnapshot=null;LastReview=null;LastTakeoff=null;results.DataSource=null;schedule.DataSource=null;confirmed.Checked=false;networks.Items.Clear();foreach(var n in catalog.Networks)networks.Items.Add(n,!n.Reference);
            profile.Items.Clear();profile.Items.Add(new ProfileChoice{Name="Select a design profile",Key=""});profile.Items.AddRange(catalog.Profiles.Cast<object>().ToArray());profile.SelectedIndex=0;unitLabel.Text="Native lengths/elevations: "+catalog.Unit;summary.Text=string.Join(Environment.NewLine,catalog.Notes);UpdateActions();
        }
        private void InvalidateReview(){if(!busy)confirmed.Checked=false;}
        private void UpdateActions()
        {
            run.Enabled=!busy&&confirmed.Checked&&Directory.Exists(folder.Text);refresh.Enabled=networks.Enabled=profile.Enabled=outputUnits.Enabled=compareProfile.Enabled=folder.Enabled=confirmed.Enabled=!busy;
            foreach(var n in new[]{minSlope,maxSlope,minCover,profileClearance,offset,samples})n.Enabled=!busy;
            foreach(var b in inputButtons)b.Enabled=!busy;
            close.Enabled=!busy;cancel.Enabled=busy&&!nativeStage;open.Enabled=!busy&&!string.IsNullOrEmpty(LastReportPath);
        }
        public string ValidateInputs()
        {
            if(!confirmed.Checked)return "Confirm project criteria, units and measurement scope first.";if(networks.CheckedItems.Count==0)return "Select at least one network.";if(!Directory.Exists(folder.Text))return "Choose an existing report folder.";
            if(review&&compareProfile.Checked&&(profile.SelectedItem==null||string.IsNullOrEmpty(((ProfileChoice)profile.SelectedItem).Key)))return "Select a design profile, or explicitly uncheck profile comparison to report it as not checked.";
            if(review)try{Criteria().Validate();}catch(Exception ex){return ex.Message;}return null;
        }
        private ReviewCriteria Criteria()=>new ReviewCriteria{MinimumSlopePercent=(double)minSlope.Value,MaximumSlopePercent=(double)maxSlope.Value,MinimumCover=(double)minCover.Value,MinimumProfileClearance=(double)profileClearance.Value};
        private void NativeProgress(InsightProgress p)
        {
            stage.Text=p.Stage+" | "+p.Done+"/"+p.Total;progress.Style=ProgressBarStyle.Continuous;progress.Value=p.Total>0?(int)Math.Min(100,100.0*p.Done/p.Total):0;
            string eta=p.Done>=3&&p.Elapsed.TotalSeconds>=1?TimeSpan.FromSeconds(Math.Max(0,p.Elapsed.TotalSeconds*(p.Total-p.Done)/p.Done)).ToString(@"hh\:mm\:ss"):"estimating";
            timing.Text="Elapsed "+p.Elapsed.ToString(@"hh\:mm\:ss")+" | Approx. remaining "+eta+" (native read stage only)";stage.Refresh();timing.Refresh();progress.Refresh(); // No DoEvents or background database access.
        }
        public async Task RunWorkflowAsync()
        {
            if(busy)return;string validation=ValidateInputs();if(validation!=null){stage.Text=validation;return;}
            var request=new InsightRequest{Networks=networks.CheckedItems.Cast<NetworkChoice>().Select(n=>n.Key).ToList(),ProfileKey=review&&compareProfile.Checked?((ProfileChoice)profile.SelectedItem).Key:null,ProfileSamples=(int)samples.Value,MaximumProfileOffset=(double)offset.Value};
            var criteria=Criteria();var reportUnit=(ReportLengthUnit)Math.Max(0,outputUnits.SelectedIndex);string destination=folder.Text;var watch=operationWatch=Stopwatch.StartNew();clock.Start();LastReportPath=null;LastSnapshot=null;LastReview=null;LastTakeoff=null;results.DataSource=null;schedule.DataSource=null;cancellation=new CancellationTokenSource();busy=nativeStage=true;UpdateActions();
            try
            {
                stage.Text="Reading native model on the Civil 3D UI thread; no safe interruption within a native call.";stage.Refresh();
                var snapshot=reader.Read(request,NativeProgress);nativeStage=false;UpdateActions();progress.Style=ProgressBarStyle.Marquee;stage.Text="Calculating and writing formatted Excel report (indeterminate)";timing.Text="Elapsed "+watch.Elapsed.ToString(@"hh\:mm\:ss")+" | Approximate remaining unavailable during calculation/file verification";
                var token=cancellation.Token;
                var completed=await Task.Run(()=>
                {
                    if(review){var report=DesignReviewEngine.Analyze(snapshot,criteria,token);string path=NetworkInsightReports.WriteReview(destination,snapshot,report,request,token);return Tuple.Create(path,report,(TakeoffReport)null);}
                    else {var report=QuantityTakeoffEngine.Build(snapshot,reportUnit,token);string path=NetworkInsightReports.WriteTakeoff(destination,snapshot,report,token);return Tuple.Create(path,(ReviewReport)null,report);}
                });
                LastSnapshot=snapshot;LastReview=completed.Item2;LastTakeoff=completed.Item3;LastReportPath=completed.Item1;
                if(review)results.DataSource=new BindingList<ReviewFinding>(LastReview.Findings);else results.DataSource=new BindingList<BoqRow>(LastTakeoff.Rows);
                schedule.DataSource=new BindingList<UtilityRecord>(snapshot.Parts);string message=review?LastReview.Summary:LastTakeoff.Summary;
                summary.Text=message+"\r\n\r\nExcel report: "+LastReportPath+"\r\nSnapshot UTC: "+snapshot.CapturedUtc.ToString("o")+"\r\nNative units: "+snapshot.Unit+"\r\nProfile: "+(snapshot.Profile??"Not compared")+"\r\n\r\n"+string.Join("\r\n",snapshot.Notes);stage.Text="Completed — "+message;progress.Style=ProgressBarStyle.Continuous;progress.Value=100;
            }
            catch(OperationCanceledException){stage.Text="Cancelled safely. No drawing changes; unpublished report was discarded.";}
            catch(Exception ex){stage.Text="Failed: "+ex.Message;summary.Text="Report generation failed. Drawing was not modified.\r\n"+ex;tabs.SelectedIndex=2;}
            finally{clock.Stop();busy=nativeStage=false;progress.Style=ProgressBarStyle.Continuous;timing.Text="Total elapsed "+watch.Elapsed.ToString(@"hh\:mm\:ss")+" | Report is a snapshot; rerun after model edits.";cancellation.Dispose();cancellation=null;UpdateActions();}
        }
    }
}

