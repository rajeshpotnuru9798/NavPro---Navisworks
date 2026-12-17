using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using ObjectId = Autodesk.AutoCAD.DatabaseServices.ObjectId;
namespace CivilPro.Commands
{
    internal sealed class SolidExportDialog : Form
    {
        public bool UseDepth { get; private set; } = true;
        public bool AtSurface { get; private set; }
        public double Value { get; private set; }
        public ObjectId SelectedSurfaceId { get; private set; }
        public ObjectId BottomSurfaceId { get; private set; }
        public bool NewDrawing { get; private set; }
        public string OutputFile => file.Text.Trim();
        private readonly ComboBox surface = new ComboBox { Name="SourceSurface", Dock=DockStyle.Fill, DropDownStyle=ComboBoxStyle.DropDownList, DropDownWidth=700 };
        private readonly ComboBox bottom = new ComboBox { Name="BottomSurface", Dock=DockStyle.Fill, DropDownStyle=ComboBoxStyle.DropDownList, DropDownWidth=700, Enabled=false };
        private readonly RadioButton depth = new RadioButton { Text="Depth", Checked=true, AutoSize=true };
        private readonly RadioButton elevation = new RadioButton { Text="At fixed elevation", AutoSize=true };
        private readonly RadioButton atSurface = new RadioButton { Text="At a surface", AutoSize=true };
        private readonly TextBox depthValue = new TextBox { Name="Depth", Text="0", Dock=DockStyle.Fill };
        private readonly TextBox elevationValue = new TextBox { Name="Elevation", Text="0", Dock=DockStyle.Fill, Enabled=false };
        private readonly RadioButton current = new RadioButton { Text="Insert into current drawing", Checked=true, AutoSize=true };
        private readonly RadioButton newDrawing = new RadioButton { Text="Add to a new drawing", AutoSize=true };
        private readonly TextBox file = new TextBox { Name="OutputDwg", Dock=DockStyle.Fill, Enabled=false };
        private readonly Button browse = new Button { Text="Browse…", Dock=DockStyle.Fill, Enabled=false };
        public SolidExportDialog(IList<TinSurfaceOption> surfaces)
        {
            Text="CivilPro — Solid Export"; ClientSize=new Size(780,500); MinimumSize=new Size(760,530);
            Font=new Font("Segoe UI",9F); StartPosition=FormStartPosition.CenterParent;
            surface.Items.AddRange(surfaces.Cast<object>().ToArray()); bottom.Items.AddRange(surfaces.Cast<object>().ToArray());
            if (surfaces.Count>0) { surface.SelectedIndex=0; bottom.SelectedIndex=surfaces.Count>1?1:0; }
            var root=new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=1, RowCount=5, Padding=new Padding(16) };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,65)); root.RowStyles.Add(new RowStyle(SizeType.Absolute,175));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,140)); root.RowStyles.Add(new RowStyle(SizeType.Percent,100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute,42)); Controls.Add(root);
            var sourceGroup=new GroupBox { Text="TIN surface to export", Dock=DockStyle.Fill, Padding=new Padding(12,8,12,10) }; sourceGroup.Controls.Add(surface); root.Controls.Add(sourceGroup,0,0);
            var vertical=new GroupBox { Text="Vertical definition — values in drawing units", Dock=DockStyle.Fill, Padding=new Padding(12) };
            var options=new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=2, RowCount=4 };
            options.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,210)); options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            for(int i=0;i<3;i++) options.RowStyles.Add(new RowStyle(SizeType.Absolute,33)); options.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            options.Controls.Add(depth,0,0); options.Controls.Add(depthValue,1,0); options.Controls.Add(elevation,0,1); options.Controls.Add(elevationValue,1,1); options.Controls.Add(atSurface,0,2); options.Controls.Add(bottom,1,2);
            var units=new Label { Text="Depth accepts 0 or a positive value. Fixed elevation may be positive, zero or negative.\nFor surface-to-surface export, choose a different lower/reference TIN surface.", Dock=DockStyle.Fill };
            options.Controls.Add(units,0,3); options.SetColumnSpan(units,2); vertical.Controls.Add(options); root.Controls.Add(vertical,0,1);
            var output=new GroupBox { Text="Drawing output", Dock=DockStyle.Fill, Padding=new Padding(12) };
            var outputGrid=new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=2, RowCount=3 };
            outputGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); outputGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,105));
            outputGrid.RowStyles.Add(new RowStyle(SizeType.Absolute,28)); outputGrid.RowStyles.Add(new RowStyle(SizeType.Absolute,28)); outputGrid.RowStyles.Add(new RowStyle(SizeType.Absolute,34));
            outputGrid.Controls.Add(current,0,0); outputGrid.SetColumnSpan(current,2); outputGrid.Controls.Add(newDrawing,0,1); outputGrid.SetColumnSpan(newDrawing,2); outputGrid.Controls.Add(file,0,2); outputGrid.Controls.Add(browse,1,2);
            output.Controls.Add(outputGrid); root.Controls.Add(output,0,2);
            root.Controls.Add(new Label { Dock=DockStyle.Fill, Text="Native Civil 3D solid extraction runs synchronously. Review the result before saving; keep a copy of your source drawing." },0,3);
            var ok=new Button { Text="Create Solid", Width=120, DialogResult=DialogResult.OK }; var cancel=new Button { Text="Cancel", Width=100, DialogResult=DialogResult.Cancel };
            var actions=new FlowLayoutPanel { Dock=DockStyle.Fill, FlowDirection=FlowDirection.RightToLeft }; actions.Controls.Add(cancel); actions.Controls.Add(ok); root.Controls.Add(actions,0,4);
            AcceptButton=ok; CancelButton=cancel;
            depth.CheckedChanged+=(_,__)=>UpdateInputs(); elevation.CheckedChanged+=(_,__)=>UpdateInputs(); atSurface.CheckedChanged+=(_,__)=>UpdateInputs(); newDrawing.CheckedChanged+=(_,__)=>UpdateInputs();
            browse.Click+=(_,__)=> { using(var picker=new SaveFileDialog {Filter="Drawing (*.dwg)|*.dwg",DefaultExt="dwg",AddExtension=true,OverwritePrompt=true,FileName="SurfaceSolids.dwg",Title="Choose destination folder and output DWG"}) if(picker.ShowDialog(this)==DialogResult.OK) file.Text=picker.FileName; };
            FormClosing+=(_,e)=> { if(DialogResult!=DialogResult.OK) return; string error=ValidateOptions(); if(error!=null) { e.Cancel=true; DialogResult=DialogResult.None; MessageBox.Show(this,error,"Solid Export",MessageBoxButtons.OK,MessageBoxIcon.Warning); } };
            CivilPro.Ui.DialogTheme.Apply(this,"Solid Export","TIN surfaces • depth / elevation / reference surface • current or new DWG",ok);
        }
        private void UpdateInputs() { depthValue.Enabled=depth.Checked; elevationValue.Enabled=elevation.Checked; bottom.Enabled=atSurface.Checked; file.Enabled=browse.Enabled=newDrawing.Checked; }
        // Also used by the managed UI fixture, without modal validation popups.
        internal string ValidateOptions()
        {
            if(!(surface.SelectedItem is TinSurfaceOption source)) return "Select a source TIN surface.";
            double value=0;
            if(atSurface.Checked)
            { if(!(bottom.SelectedItem is TinSurfaceOption reference) || reference.Id==source.Id) return "Select a different reference TIN surface."; BottomSurfaceId=reference.Id; }
            else if(!double.TryParse(depth.Checked?depthValue.Text:elevationValue.Text,NumberStyles.Float,CultureInfo.CurrentCulture,out value) || double.IsNaN(value) || double.IsInfinity(value) || (depth.Checked&&value<0))
                return "Enter a finite non-negative depth, or a finite fixed elevation.";
            if(newDrawing.Checked)
            {
                if(string.IsNullOrWhiteSpace(OutputFile) || !string.Equals(Path.GetExtension(OutputFile),".dwg",StringComparison.OrdinalIgnoreCase)) return "Choose an output DWG file using Browse.";
                try { if(!Directory.Exists(Path.GetDirectoryName(Path.GetFullPath(OutputFile)))) return "The output folder does not exist."; } catch(ArgumentException) { return "The output DWG path is invalid."; } catch(NotSupportedException) { return "The output DWG path is invalid."; }
            }
            SelectedSurfaceId=source.Id; UseDepth=depth.Checked; AtSurface=atSurface.Checked; Value=value; NewDrawing=newDrawing.Checked; return null;
        }
    }
}
