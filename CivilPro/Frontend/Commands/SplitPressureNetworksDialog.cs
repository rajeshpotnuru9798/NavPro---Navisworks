using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.ApplicationServices;
using CivilPro.Models;
using CivilPro.Services;
namespace CivilPro.Commands
{
    public sealed class SplitPressureNetworksDialog : Form
    {
        private readonly PressureNetworkSplitService service;
        private readonly Document document;
        private readonly ComboBox network=new ComboBox {Name="Network",Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,DropDownWidth=900};
        private readonly ComboBox output=new ComboBox {Name="OutputMode",Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList};
        private readonly ComboBox run=new ComboBox {Name="PipeRun",Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,DropDownWidth=700};
        private readonly ComboBox balance=new ComboBox {Name="Balance",Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList};
        private readonly NumericUpDown count=new NumericUpDown {Name="ResultCount",Minimum=2,Maximum=100,Value=2,Dock=DockStyle.Fill};
        private readonly TextBox manual=new TextBox {Name="ManualBreaks",Dock=DockStyle.Fill};
        private readonly CheckBox copy=new CheckBox {Name="CopyConfirmation",Text="I am using a drawing COPY and understand this tool is experimental / not tested in Civil 3D.",AutoSize=true};
        private readonly Label warning=new Label {Name="ModeWarning",Dock=DockStyle.Fill};
        private readonly Label stage=new Label {Name="Stage",Dock=DockStyle.Fill,Text="Ready — select pressure network and split settings",AutoEllipsis=true};
        private readonly Label time=new Label {Name="TimeEstimate",Dock=DockStyle.Fill,Text="Elapsed 00:00:00 | Remaining ≈ calculating after the first operation"};
        private readonly ProgressBar bar=new ProgressBar {Name="Progress",Dock=DockStyle.Fill,Maximum=100};
        private readonly Button start=new Button {Text="Split",Width=120};
        private readonly Button close=new Button {Text="Close",Width=100};
        private bool busy;
        public SplitPressureNetworksDialog(PressureNetworkSplitService service,Document document,IList<PressureNetworkOption> networks)
        {
            this.service=service; this.document=document;
            Text="CivilPro — SplitPressureNetworks (experimental)"; ClientSize=new Size(920,640); MinimumSize=new Size(920,650); Font=new Font("Segoe UI",9F); StartPosition=FormStartPosition.CenterParent;
            var root=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(16)};
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,70)); root.RowStyles.Add(new RowStyle(SizeType.Absolute,252)); root.RowStyles.Add(new RowStyle(SizeType.Percent,100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute,125)); root.RowStyles.Add(new RowStyle(SizeType.Absolute,42)); Controls.Add(root);
            var selection=new GroupBox {Text="Select one pressure network from the current model",Dock=DockStyle.Fill,Padding=new Padding(10)}; selection.Controls.Add(network); root.Controls.Add(selection,0,0);
            network.Items.AddRange(networks.Cast<object>().ToArray());
            var settings=new GroupBox {Text="Split settings — count means TOTAL results, not number of additional results",Dock=DockStyle.Fill,Padding=new Padding(10)};
            var grid=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=6}; grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,210)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            string[] labels={"Output","Pipe run (run mode only)","Total resulting count","Balance by","Manual breaks (semicolon list)","Manual value meaning"};
            Control[] controls={output,run,count,balance,manual,new Label {Dock=DockStyle.Fill,Text="Networks: after pipe ordinals (3;6). Runs: distances from run START in drawing units (100;250). Enter count − 1 values."}};
            for(int i=0;i<labels.Length;i++) {grid.RowStyles.Add(new RowStyle(SizeType.Absolute,i==5?46:32)); grid.Controls.Add(new Label {Text=labels[i],Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,i); grid.Controls.Add(controls[i],1,i);}
            settings.Controls.Add(grid); root.Controls.Add(settings,0,1);
            output.Items.AddRange(new object[]{"Separate pressure networks — part-based chains (experimental)","Multiple pipe runs within the SAME network — selected run"});
            balance.Items.AddRange(new object[]{"Pipe count (existing pipe boundaries)","Pipe length (networks approximate; runs equal path length)","Manual break values"});
            var safety=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=2}; safety.RowStyles.Add(new RowStyle(SizeType.Percent,100)); safety.RowStyles.Add(new RowStyle(SizeType.Absolute,30)); safety.Controls.Add(warning,0,0); safety.Controls.Add(copy,0,1); root.Controls.Add(safety,0,2);
            var progress=new GroupBox {Text="Status / approximate remaining time",Dock=DockStyle.Fill,Padding=new Padding(10)};
            var statusGrid=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=3}; statusGrid.RowStyles.Add(new RowStyle(SizeType.Absolute,30)); statusGrid.RowStyles.Add(new RowStyle(SizeType.Absolute,20)); statusGrid.RowStyles.Add(new RowStyle(SizeType.Percent,100)); statusGrid.Controls.Add(stage,0,0); statusGrid.Controls.Add(bar,0,1); statusGrid.Controls.Add(time,0,2); progress.Controls.Add(statusGrid); root.Controls.Add(progress,0,3);
            var actions=new FlowLayoutPanel {Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft}; actions.Controls.Add(close); actions.Controls.Add(start); root.Controls.Add(actions,0,4); AcceptButton=start; CancelButton=close;
            network.SelectedIndexChanged+=(_,__)=>LoadRuns(); output.SelectedIndexChanged+=(_,__)=>UpdateChoices(); balance.SelectedIndexChanged+=(_,__)=>UpdateChoices(); copy.CheckedChanged+=(_,__)=>UpdateChoices();
            close.Click+=(_,__)=>Close(); FormClosing+=(_,e)=>{if(busy)e.Cancel=true;};
            output.SelectedIndex=0; balance.SelectedIndex=0; if(network.Items.Count>0) network.SelectedIndex=0;
            start.Click+=(_,__)=>
            {
                string error=ValidateSelection(); if(error!=null){stage.Text=error;return;}
                if(MessageBox.Show(this,"Run EXPERIMENTAL splitting on this drawing copy?\n\nSeparate-network mode opens boundary connections and creates new network containers; no end caps are inserted. Original network keeps group 1.\nRun mode splits the selected run, not the network container; native Break may split pipes and create alignment/profile objects.\n\nLabels/design/profile fidelity is NOT certified. Native calls cannot be safely cancelled. Changes use one transaction and the drawing is not saved automatically.","Confirm experimental split",MessageBoxButtons.OKCancel,MessageBoxIcon.Warning)!=DialogResult.OK)return;
                var options=new PressureSplitOptions {NetworkId=((PressureNetworkOption)network.SelectedItem).Id,RunName=(run.SelectedItem as PressureRunOption)?.Name,Count=(int)count.Value,Output=(PressureSplitOutput)output.SelectedIndex,Balance=(PressureSplitBalance)balance.SelectedIndex,ManualBreaks=manual.Text};
                busy=true; foreach(var control in new Control[]{network,output,run,count,balance,manual,copy,start,close})control.Enabled=false;
                try
                {
                    string result=service.Split(document,options,(message,done,total,elapsed,native)=>
                    {
                        stage.Text=message; bar.Style=native?ProgressBarStyle.Marquee:ProgressBarStyle.Continuous; int percent=total>0?(int)((long)done*100/total):0; if(!native)bar.Value=percent;
                        string remaining=done>0&&done<total?"≈ "+TimeSpan.FromSeconds(Math.Min(864000,elapsed.TotalSeconds/done*(total-done))).ToString(@"hh\:mm\:ss"):done==0?"calculating":"final verification/commit — unknown";
                        time.Text="Elapsed "+elapsed.ToString(@"hh\:mm\:ss")+" | Remaining "+remaining+"\n"+done+"/"+total+" planned operations ("+percent+"%). Native work can pause UI updates."; progress.Refresh();
                    });
                    bar.Style=ProgressBarStyle.Continuous;bar.Value=100;stage.Text="Completed — drawing updated, not saved; review before saving.";time.Text=result;
                }
                catch(System.Exception ex){bar.Style=ProgressBarStyle.Continuous;bar.Value=0;stage.Text="Split failed — no split transaction committed.";time.Text=ex.Message;try{document.Editor.WriteMessage("\n[CivilPro] SplitPressureNetworks failed: {0}\n",ex.Message);}catch{}}
                finally{busy=false;close.Enabled=true;}
            };
            CivilPro.Ui.DialogTheme.Apply(this,"SplitPressureNetworks","EXPERIMENTAL • test on a drawing copy • guarded native operations",start);
        }
        private void LoadRuns()
        {
            run.Items.Clear(); var selected=network.SelectedItem as PressureNetworkOption;
            if(selected!=null&&!selected.ReadOnly&&selected.HasPipeRuns)
                try{run.Items.AddRange(service.Runs(document,selected.Id).Cast<object>().ToArray());if(run.Items.Count>0)run.SelectedIndex=0;}catch(System.Exception ex){stage.Text="Run inspection: "+ex.Message;}
            UpdateChoices();
        }
        private void UpdateChoices()
        {
            bool runs=output.SelectedIndex==1;run.Enabled=runs;manual.Enabled=balance.SelectedIndex==2;
            warning.Text=runs?"Splits ONE selected pipe run into the entered total count; other runs remain. Network container is unchanged.\nRequires a path-based network. Station-equation paths are blocked. Native profile/design results require review.\nCancel before starting only. No automatic save.":"Creates total count networks, including the original as group 1. Existing pipes are not cut; length balance is approximate.\nPart-based simple chains only: branches, loops, disconnected components, pipe runs and profile-displayed parts are blocked.\nBoundary connections are OPENED; no caps inserted. Source network is not erased. No automatic save.";
            start.Enabled=!busy&&copy.Checked&&network.SelectedItem!=null;
        }
        internal string ValidateSelection()
        {
            var selected=network.SelectedItem as PressureNetworkOption;
            if(selected==null||selected.ReadOnly||selected.PartCount==0)return"Select a nonempty local editable pressure network.";
            if(!copy.Checked)return"Confirm you are using a drawing copy before testing.";
            if(output.SelectedIndex==0&&selected.HasPipeRuns)return"Separate-network mode cannot transfer path-based pipe runs. Choose run mode instead.";
            if(output.SelectedIndex==1&&(!selected.HasPipeRuns||run.SelectedItem==null))return"Choose a path-based network and an existing pipe run.";
            if(balance.SelectedIndex==2)try{PressureSplitPlanner.Manual(manual.Text,(int)count.Value);}catch(ArgumentException ex){return ex.Message;}
            return null;
        }
    }
}
