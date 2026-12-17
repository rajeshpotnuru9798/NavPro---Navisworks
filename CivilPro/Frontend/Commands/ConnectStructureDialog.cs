using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.ApplicationServices;
using CivilPro.Models;
using CivilPro.Services;
namespace CivilPro.Commands
{
    public sealed class ConnectStructureDialog : Form
    {
        private readonly StructureConnectionService service;private readonly Document document;private readonly StructureConnectionCatalog catalog;
        private readonly ComboBox type=new ComboBox{Name="NetworkType",Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList};
        private readonly ComboBox network=new ComboBox{Name="Network",Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,DropDownWidth=900};
        private readonly ComboBox structure=new ComboBox{Name="Structure",Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,DropDownWidth=900};
        private readonly ComboBox end=new ComboBox{Name="PipeEnd",Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList};
        private readonly CheckedListBox pipes=new CheckedListBox{Name="Pipes",Dock=DockStyle.Fill,CheckOnClick=true,HorizontalScrollbar=true};
        private readonly Label note=new Label{Name="ModeNote",Dock=DockStyle.Fill};
        private readonly CheckBox copy=new CheckBox{Name="CopyConfirmation",Text="I am testing this new tool on a drawing COPY; review connections, elevations and profiles before saving.",AutoSize=true};
        private readonly Label stage=new Label{Name="Stage",Dock=DockStyle.Fill,Text="Ready — select network, structure and pipes",AutoEllipsis=true};
        private readonly Label time=new Label{Name="TimeEstimate",Dock=DockStyle.Fill,Text="Elapsed 00:00:00 | Remaining ≈ calculating after the first connection"};
        private readonly ProgressBar progress=new ProgressBar{Name="Progress",Dock=DockStyle.Fill,Maximum=100};
        private readonly Button connect=new Button{Text="Connect",Width=120},close=new Button{Text="Close",Width=100};
        private readonly Button all=new Button{Text="Select open pipes",Width=145},clear=new Button{Text="Clear",Width=100};
        private bool busy;
        public ConnectStructureDialog(StructureConnectionService service,Document document,StructureConnectionCatalog catalog)
        {
            this.service=service;this.document=document;this.catalog=catalog;
            Text="CivilPro — ConnectStructure";ClientSize=new Size(980,690);MinimumSize=new Size(960,720);Font=new Font("Segoe UI",9F);StartPosition=FormStartPosition.CenterParent;
            var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=7,Padding=new Padding(16)};
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,95));root.RowStyles.Add(new RowStyle(SizeType.Absolute,65));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,52));root.RowStyles.Add(new RowStyle(SizeType.Absolute,96));root.RowStyles.Add(new RowStyle(SizeType.Absolute,125));root.RowStyles.Add(new RowStyle(SizeType.Absolute,42));Controls.Add(root);
            var netGroup=new GroupBox{Text="Pipe network — gravity and pressure networks available in this model",Dock=DockStyle.Fill,Padding=new Padding(10)};
            var netGrid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2};netGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,150));netGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));netGrid.RowStyles.Add(new RowStyle(SizeType.Absolute,28));netGrid.RowStyles.Add(new RowStyle(SizeType.Absolute,28));
            netGrid.Controls.Add(new Label{Text="Network type",Dock=DockStyle.Fill},0,0);netGrid.Controls.Add(type,1,0);netGrid.Controls.Add(new Label{Text="Select network",Dock=DockStyle.Fill},0,1);netGrid.Controls.Add(network,1,1);netGroup.Controls.Add(netGrid);root.Controls.Add(netGroup,0,0);
            var target=new GroupBox{Text="Existing target STRUCTURE (manhole / catch basin / headwall, not a pressure fitting)",Dock=DockStyle.Fill,Padding=new Padding(10)};target.Controls.Add(structure);root.Controls.Add(target,0,1);
            var pipeGroup=new GroupBox{Text="Check the specific pipes to connect — existing occupied ends are never replaced",Dock=DockStyle.Fill,Padding=new Padding(10)};
            var pipeGrid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2};pipeGrid.RowStyles.Add(new RowStyle(SizeType.Percent,100));pipeGrid.RowStyles.Add(new RowStyle(SizeType.Absolute,38));pipeGrid.Controls.Add(pipes,0,0);
            var selection=new FlowLayoutPanel{Dock=DockStyle.Fill};selection.Controls.Add(all);selection.Controls.Add(clear);pipeGrid.Controls.Add(selection,0,1);pipeGroup.Controls.Add(pipeGrid);root.Controls.Add(pipeGroup,0,2);
            var ends=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,Padding=new Padding(0,10,0,5)};ends.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,180));ends.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));ends.Controls.Add(new Label{Text="Pipe end / connection port",Dock=DockStyle.Fill},0,0);ends.Controls.Add(end,1,0);root.Controls.Add(ends,0,3);
            var safety=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2};safety.RowStyles.Add(new RowStyle(SizeType.Percent,100));safety.RowStyles.Add(new RowStyle(SizeType.Absolute,28));safety.Controls.Add(note,0,0);safety.Controls.Add(copy,0,1);root.Controls.Add(safety,0,4);
            var status=new GroupBox{Text="Status / elapsed time / approximate remaining time",Dock=DockStyle.Fill,Padding=new Padding(10)};
            var grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3};grid.RowStyles.Add(new RowStyle(SizeType.Absolute,30));grid.RowStyles.Add(new RowStyle(SizeType.Absolute,20));grid.RowStyles.Add(new RowStyle(SizeType.Percent,100));grid.Controls.Add(stage,0,0);grid.Controls.Add(progress,0,1);grid.Controls.Add(time,0,2);status.Controls.Add(grid);root.Controls.Add(status,0,5);
            var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft};actions.Controls.Add(close);actions.Controls.Add(connect);root.Controls.Add(actions,0,6);AcceptButton=connect;CancelButton=close;
            type.Items.AddRange(new object[]{"All networks","Gravity pipe networks","Pressure pipe networks"});type.SelectedIndexChanged+=(_,__)=>FilterNetworks();network.SelectedIndexChanged+=(_,__)=>LoadNetwork();copy.CheckedChanged+=(_,__)=>connect.Enabled=!busy&&copy.Checked;
            pipes.ItemCheck+=(_,e)=>{if(((ConnectionPipeOption)pipes.Items[e.Index]).ReadOnly){e.NewValue=CheckState.Unchecked;stage.Text="Read-only pipes cannot be selected.";}};
            all.Click+=(_,__)=>{for(int i=0;i<pipes.Items.Count;i++){var pipe=(ConnectionPipeOption)pipes.Items[i];pipes.SetItemChecked(i,!pipe.ReadOnly&&(pipe.StartOpen||pipe.EndOpen));}};
            clear.Click+=(_,__)=>{for(int i=0;i<pipes.Items.Count;i++)pipes.SetItemChecked(i,false);};close.Click+=(_,__)=>Close();FormClosing+=(_,e)=>{if(busy)e.Cancel=true;};
            connect.Enabled=false;type.SelectedIndex=0;
            connect.Click+=(_,__)=>
            {
                string error=ValidateSelection();if(error!=null){stage.Text=error;return;}
                if(MessageBox.Show(this,"Connect "+pipes.CheckedItems.Count+" selected pipe(s) to this existing structure?\n\nNative connection/rules may move the selected pipe endpoint or update structure dimensions, labels and profiles. Existing occupied connections will not be replaced. Pipes already connected to this structure are skipped. No structures are created or transferred between networks.\n\nPressure API chooses an open port and may reject multiple pipes from one pipe run. All new connections are verified before committing. Native calls cannot safely be interrupted; the drawing is not saved automatically. Test on a copy.","Confirm structure connection",MessageBoxButtons.OKCancel,MessageBoxIcon.Warning)!=DialogResult.OK)return;
                busy=true;foreach(var input in new Control[]{type,network,structure,pipes,end,copy,all,clear,connect,close})input.Enabled=false;
                try
                {
                    var result=service.Connect(document,(ConnectionNetworkOption)network.SelectedItem,((ConnectionStructureOption)structure.SelectedItem).Id,pipes.CheckedItems.Cast<ConnectionPipeOption>().Select(p=>p.Id).ToList(),(GravityConnectionEnd)end.SelectedIndex,(message,done,total,elapsed,native)=>
                    {
                        stage.Text=message;progress.Style=native?ProgressBarStyle.Marquee:ProgressBarStyle.Continuous;int percent=total>0?(int)((long)done*100/total):0;if(!native)progress.Value=percent;
                        string remaining=done>0&&done<total?"≈ "+TimeSpan.FromSeconds(Math.Min(864000,elapsed.TotalSeconds/done*(total-done))).ToString(@"hh\:mm\:ss"):done==0?"calculating":"final verification/commit — unknown";
                        time.Text="Elapsed "+elapsed.ToString(@"hh\:mm\:ss")+" | Remaining "+remaining+"\n"+done+"/"+total+" new connections verified ("+percent+"%). Native calls may pause updates.";status.Refresh();
                    });
                    progress.Style=ProgressBarStyle.Continuous;progress.Value=100;stage.Text="Completed — "+result.Connected+" connected, "+result.AlreadyConnected+" already connected. Drawing modified: "+result.DrawingModified+"; not saved.";
                    time.Text="Selected "+result.Selected+" pipes → "+result.Structure+". Total elapsed "+result.Elapsed.ToString(@"hh\:mm\:ss")+".\nInspect connections, elevations, labels and profiles before saving.";
                }
                catch(System.Exception ex){progress.Style=ProgressBarStyle.Continuous;progress.Value=0;stage.Text="Connection failed — no new connection transaction committed.";time.Text=ex.Message;try{document.Editor.WriteMessage("\n[CivilPro] ConnectStructure failed: {0}\n",ex.Message);}catch{}}
                finally{busy=false;close.Enabled=true;}
            };
            CivilPro.Ui.DialogTheme.Apply(this,"ConnectStructure","Existing structures • selected gravity / pressure pipes • verified connections",connect);
        }
        private void FilterNetworks()
        {
            network.Items.Clear();pipes.Items.Clear();structure.Items.Clear();
            foreach(var item in catalog.Networks.Where(n=>type.SelectedIndex==0||(type.SelectedIndex==1?n.Kind==ConnectionNetworkKind.Gravity:n.Kind==ConnectionNetworkKind.Pressure)))network.Items.Add(item);
            if(network.Items.Count>0)network.SelectedIndex=0;else{stage.Text="No networks of this type.";end.Items.Clear();}
        }
        private void LoadNetwork()
        {
            pipes.Items.Clear();structure.Items.Clear();end.Items.Clear();var selected=network.SelectedItem as ConnectionNetworkOption;if(selected==null)return;
            bool pressure=selected.Kind==ConnectionNetworkKind.Pressure;
            foreach(var item in catalog.Structures.Where(s=>!s.ReadOnly&&(pressure||s.NetworkId==selected.Id)))structure.Items.Add(item);
            if(structure.Items.Count>0)structure.SelectedIndex=0;
            end.Items.Add(pressure?"Autodesk chooses an available pressure port (nearest if both open)":"Nearest available gravity end (3D distance)");if(!pressure)end.Items.AddRange(new object[]{"Start end only","End end only"});end.SelectedIndex=0;
            note.Text=pressure?"Pressure pipes connect to an existing gravity Structure object, not a fitting/appurtenance. The structure keeps its own network.\nAutodesk chooses an open port. More than one pipe from the same pipe run at a structure is rejected.\nNo occupied fittings/pipe/structure connections are removed. No automatic save; cancellation before starting only.":"Gravity mode lists structures in this same gravity network; parts are not moved to other networks.\nOnly open ends are connected; already-connected pipes are skipped. Endpoints/rules may update.\nNo automatic save; cancellation before starting only. Native behavior has not yet been tested in Civil 3D.";
            if(selected.ReadOnly){stage.Text="Reference networks are read-only; choose a local network.";return;}
            try{pipes.Items.AddRange(service.Pipes(document,selected).Cast<object>().ToArray());stage.Text=structure.Items.Count==0?"No compatible local structures for this network.":"Ready — choose target structure and check pipes.";}catch(System.Exception ex){stage.Text="Inspection failed: "+ex.Message;}
        }
        internal string ValidateSelection()
        {
            var selected=network.SelectedItem as ConnectionNetworkOption;
            if(selected==null||selected.ReadOnly)return"Select a local editable network.";
            if(structure.SelectedItem==null)return"Select an existing compatible structure.";
            if(!copy.Checked)return"Confirm testing on a drawing copy first.";
            if(pipes.CheckedItems.Count==0)return"Check at least one pipe to connect.";
            if(pipes.CheckedItems.Cast<ConnectionPipeOption>().Any(p=>p.ReadOnly))return"Reference pipes cannot be connected.";
            return null;
        }
    }
}
