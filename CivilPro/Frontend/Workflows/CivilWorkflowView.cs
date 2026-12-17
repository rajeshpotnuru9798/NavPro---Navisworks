using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CivilPro.Ui;
using CivilPro.Workflows;
namespace CivilPro.Commands
{
 public sealed class CivilWorkflowView:UserControl
 {
  readonly IWorkflowHost host;readonly WorkflowDefinition definition;
  readonly CheckedListBox sources=new CheckedListBox{Name="WorkflowSources",Dock=DockStyle.Fill,CheckOnClick=true,HorizontalScrollbar=true,IntegralHeight=false};
  readonly TextBox search=new TextBox{Dock=DockStyle.Fill};readonly Label selected=new Label{Dock=DockStyle.Fill,AutoEllipsis=true};
  readonly TableLayoutPanel fields=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=3};
  readonly DataGridView grid=new DataGridView{Name="WorkflowResults",Dock=DockStyle.Fill,AutoGenerateColumns=false,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.DisplayedCells};
  readonly TextBox summary=new TextBox{Name="WorkflowSummary",Dock=DockStyle.Fill,ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Both};
  readonly Button preview=new Button{Name="WorkflowPreview",Text="Review / Preview",AutoSize=true},apply=new Button{Name="WorkflowApply",AutoSize=true},export=new Button{Name="WorkflowExport",Text="Export Excel",AutoSize=true},zoom=new Button{Name="WorkflowZoom",Text="Zoom to selected row",AutoSize=true},refresh=new Button{Name="WorkflowRefresh",Text="Refresh options",AutoSize=true},pick=new Button{Text="Select in drawing…",AutoSize=true};
  readonly CheckBox confirm=new CheckBox{Name="WorkflowConfirm",Text="I reviewed the units, settings and checked Ready rows.",AutoSize=true};readonly Label stage=new Label{Name="WorkflowStage",Dock=DockStyle.Fill,AutoEllipsis=true},timing=new Label{Dock=DockStyle.Fill,AutoEllipsis=true};readonly ProgressBar progress=new ProgressBar{Dock=DockStyle.Fill};
  readonly TabControl tabs=new TabControl{Dock=DockStyle.Fill};readonly Dictionary<string,Control> editors=new Dictionary<string,Control>();readonly HashSet<string> checkedSources=new HashSet<string>(StringComparer.OrdinalIgnoreCase);readonly ToolTip tips=new ToolTip();
  List<WorkflowChoice> choices=new List<WorkflowChoice>();WorkflowPlan plan;bool filling,busy,loaded;string units;
  public CivilWorkflowView(IWorkflowHost host,WorkflowKind kind)
  {
   this.host=host;definition=WorkflowDefinitions.Get(kind);Dock=DockStyle.Fill;Font=DialogTheme.CreateFont(9);apply.Text=definition.Action;
   var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(10)};root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,70));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,80));root.RowStyles.Add(new RowStyle(SizeType.Absolute,76));Controls.Add(root);
   var help=new TextBox{Text=definition.Help,Dock=DockStyle.Fill,ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None};root.Controls.Add(help,0,0);root.Controls.Add(tabs,0,1);
   var setup=new TabPage("Selection / options");var body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2};body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,35));body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,65));setup.Controls.Add(body);
   var selection=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4};selection.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));selection.RowStyles.Add(new RowStyle(SizeType.Absolute,30));selection.RowStyles.Add(new RowStyle(SizeType.Percent,100));selection.RowStyles.Add(new RowStyle(SizeType.Absolute,76));selection.RowStyles.Add(new RowStyle(SizeType.Absolute,28));selection.Controls.Add(search,0,0);selection.Controls.Add(sources,0,1);var selectActions=new FlowLayoutPanel{Dock=DockStyle.Fill};var all=new Button{Text="Check visible",AutoSize=true};var none=new Button{Text="Clear checks",AutoSize=true};selectActions.Controls.AddRange(new Control[]{pick,all,none});selection.Controls.Add(selectActions,0,2);selection.Controls.Add(selected,0,3);body.Controls.Add(selection,0,0);
   var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true};fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,42));fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,58));fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,36));scroll.Controls.Add(fields);body.Controls.Add(scroll,1,0);if(!definition.UsesSources){selection.Visible=false;body.SetColumnSpan(scroll,2);body.Controls.Remove(selection);body.Controls.Add(scroll,0,0);}
   tabs.TabPages.Add(setup);var resultsPage=new TabPage("Preview / results");resultsPage.Controls.Add(grid);tabs.TabPages.Add(resultsPage);var notesPage=new TabPage("Summary / scope");notesPage.Controls.Add(summary);tabs.TabPages.Add(notesPage);
   grid.Columns.Add(new DataGridViewCheckBoxColumn{DataPropertyName="Include",HeaderText="Apply",Visible=definition.CanApply});foreach(string key in (kind==WorkflowKind.SmartNetworkRenamer?new[]{"Name","ObjectType","Style","Status","Before","After","Details"}:new[]{"Name","Status","Before","After","Quantity","Unit","Details","X","Y","Z"}))grid.Columns.Add(new DataGridViewTextBoxColumn{DataPropertyName=key,HeaderText=key,ReadOnly=true});
   var state=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3};state.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));state.RowStyles.Add(new RowStyle(SizeType.Absolute,28));state.RowStyles.Add(new RowStyle(SizeType.Absolute,16));state.RowStyles.Add(new RowStyle(SizeType.Percent,100));state.Controls.Add(stage,0,0);state.Controls.Add(progress,0,1);state.Controls.Add(timing,0,2);root.Controls.Add(state,0,2);
   var actions=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2};actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));actions.RowStyles.Add(new RowStyle(SizeType.Absolute,28));actions.RowStyles.Add(new RowStyle(SizeType.Percent,100));actions.Controls.Add(confirm,0,0);var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=true};buttons.Controls.AddRange(new Control[]{refresh,preview,apply,export,zoom});if(kind==WorkflowKind.NetworkImportFromExcel){var template=new Button{Text="Save Excel template",AutoSize=true};template.Click+=(_,__)=>Run(()=>{using(var file=new SaveFileDialog{Filter="Excel workbook|*.xlsx",FileName="CivilPro-Network-Import-Template.xlsx"})if(file.ShowDialog(this)==DialogResult.OK){host.Template(file.FileName);stage.Text="Template saved. Replace example data with centreline coordinates in drawing units.";}});buttons.Controls.Add(template);}actions.Controls.Add(buttons,0,1);root.Controls.Add(actions,0,3);
   confirm.Visible=apply.Visible=definition.CanApply;pick.Enabled=definition.CanPick;pick.Visible=definition.CanPick;search.TextChanged+=(_,__)=>FilterSources();all.Click+=(_,__)=>{for(int i=0;i<sources.Items.Count;i++)sources.SetItemChecked(i,true);};none.Click+=(_,__)=>{checkedSources.Clear();FilterSources();InvalidatePlan();};
   sources.ItemCheck+=(_,e)=>{if(filling)return;string key=((WorkflowChoice)sources.Items[e.Index]).Key;if(e.NewValue==CheckState.Checked)checkedSources.Add(key);else checkedSources.Remove(key);selected.Text=checkedSources.Count+" selected";InvalidatePlan();};
   pick.Click+=(_,__)=>Run(()=>{var found=host.Pick(FindForm().Handle,definition.Kind);if(found==null){stage.Text="Selection cancelled; previous checks retained.";return;}checkedSources.Clear();foreach(string key in found){checkedSources.Add(key);if(!choices.Any(c=>c.Key==key))choices.Add(new WorkflowChoice{Key=key,Name="Selected object ["+key+"]"});}FilterSources();InvalidatePlan(true);});
   refresh.Click+=(_,__)=>Run(LoadCatalog);preview.Click+=(_,__)=>Run(Preview);apply.Click+=(_,__)=>Run(Apply);export.Click+=(_,__)=>Run(Export);zoom.Click+=(_,__)=>Run(()=>{if(grid.CurrentRow?.DataBoundItem is WorkflowRow row)host.Zoom(row);});confirm.CheckedChanged+=(_,__)=>UpdateActions();grid.CurrentCellDirtyStateChanged+=(_,__)=>{if(grid.IsCurrentCellDirty)grid.CommitEdit(DataGridViewDataErrorContexts.Commit);};grid.CellValueChanged+=(_,__)=>UpdateActions();grid.CellBeginEdit+=(_,e)=>{if(e.RowIndex>=0&&grid.Rows[e.RowIndex].DataBoundItem is WorkflowRow row&&!row.Ready)e.Cancel=true;};
   Load+=(_,__)=>{if(!loaded){loaded=true;Run(LoadCatalog);}};DialogTheme.ApplyPalette(this,preview,apply);UpdateActions();
  }
  WorkflowRequest Request()
  {
   var request=new WorkflowRequest{Kind=definition.Kind,Sources=checkedSources.OrderBy(k=>k,StringComparer.Ordinal).ToList()};foreach(var item in editors){string value=item.Value is ComboBox combo?(combo.SelectedItem as WorkflowChoice)?.Key??"":item.Value is NumericUpDown n?n.Value.ToString(CultureInfo.InvariantCulture):item.Value is CheckBox b?b.Checked.ToString():item.Value.Text;request.Values[item.Key]=value;}return request;
  }
  void LoadCatalog()
  {
   var request=Request();var catalog=host.Catalog(request);units=catalog.Units;if(definition.Kind==WorkflowKind.BatchPartsSwapper)apply.Text=request.Text("NetworkType")=="Pressure Pipe Networks"?"Open Civil 3D Swap Parts":definition.Action;var picked=choices.Where(c=>checkedSources.Contains(c.Key)).ToList();choices=catalog.Sources;if(definition.Kind==WorkflowKind.BatchPartsSwapper||definition.Kind==WorkflowKind.SmartNetworkRenamer)checkedSources.IntersectWith(choices.Select(c=>c.Key));else foreach(var item in picked)if(!choices.Any(c=>c.Key==item.Key))choices.Add(item);FilterSources();filling=true;
   try
   {
    foreach(Control c in fields.Controls.Cast<Control>().ToArray())c.Dispose();fields.Controls.Clear();fields.RowStyles.Clear();editors.Clear();fields.RowCount=catalog.Fields.Count;
    int row=0;foreach(var field in catalog.Fields)
    {
     string value=request.Values.ContainsKey(field.Key)?request.Text(field.Key):field.Value??"";Control editor;fields.RowStyles.Add(new RowStyle(SizeType.Absolute,field.Type==WorkflowFieldType.Files?94:40));
     if(field.Type==WorkflowFieldType.Number){double parsed;if(!double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out parsed))parsed=0;var num=new NumericUpDown{DecimalPlaces=field.Decimals,Minimum=(decimal)field.Minimum,Maximum=(decimal)field.Maximum,Dock=DockStyle.Fill};num.Value=Math.Max(num.Minimum,Math.Min(num.Maximum,(decimal)parsed));num.ValueChanged+=(_,__)=>InvalidatePlan();editor=num;}
     else if(field.Type==WorkflowFieldType.Boolean){var check=new CheckBox{Text="Enable",Checked=string.Equals(value,"True",StringComparison.OrdinalIgnoreCase),AutoSize=true};check.CheckedChanged+=(_,__)=>InvalidatePlan();editor=check;}
     else if(field.Type==WorkflowFieldType.Choice){var combo=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,DropDownWidth=800};combo.Items.AddRange(field.Choices.Cast<object>().ToArray());combo.SelectedItem=field.Choices.FirstOrDefault(c=>c.Key==value);if(combo.SelectedIndex<0&&combo.Items.Count>0)combo.SelectedIndex=0;combo.SelectedIndexChanged+=(_,__)=>InvalidatePlan();if(field.Key=="PartsList"||field.Key=="PartKind"||field.Key=="NetworkType"||field.Key=="Network"||field.Key=="ObjectType")combo.SelectionChangeCommitted+=(_,__)=>Run(LoadCatalog);editor=combo;}
     else{var text=new TextBox{Text=value,Dock=DockStyle.Fill,Multiline=field.Type==WorkflowFieldType.Files,ScrollBars=field.Type==WorkflowFieldType.Files?ScrollBars.Vertical:ScrollBars.None};text.TextChanged+=(_,__)=>InvalidatePlan();editor=text;}
     editor.Name="WorkflowField_"+field.Key;editors[field.Key]=editor;fields.Controls.Add(new Label{Text=field.Label,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,row);fields.Controls.Add(editor,1,row);tips.SetToolTip(editor,field.Help??field.Label);
     if(field.Type==WorkflowFieldType.Folder||field.Type==WorkflowFieldType.File||field.Type==WorkflowFieldType.Files){var browse=new Button{Text="…",Dock=DockStyle.Fill};browse.Click+=(_,__)=>{if(field.Type==WorkflowFieldType.Folder){using(var dialog=new FolderBrowserDialog{Description=field.Label})if(dialog.ShowDialog(this)==DialogResult.OK)editor.Text=dialog.SelectedPath;}else{using(var dialog=new OpenFileDialog{Filter=field.Type==WorkflowFieldType.Files?"DWG/PDF files|*.dwg;*.pdf":"Excel workbook|*.xlsx",Multiselect=field.Type==WorkflowFieldType.Files})if(dialog.ShowDialog(this)==DialogResult.OK)editor.Text=field.Type==WorkflowFieldType.Files?string.Join(Environment.NewLine,dialog.FileNames):dialog.FileName;}};fields.Controls.Add(browse,2,row);}row++;
    }
    DialogTheme.ApplyPalette(fields);
   }finally{filling=false;}
   plan=null;grid.DataSource=null;confirm.Checked=false;stage.Text="Drawing units: "+units+". Select sources/options, then Preview.";summary.Text=definition.Help+Environment.NewLine+catalog.Notes;UpdateActions();
  }
  void FilterSources(){filling=true;try{sources.Items.Clear();foreach(var item in choices.Where(c=>string.IsNullOrWhiteSpace(search.Text)||c.Name.IndexOf(search.Text,StringComparison.OrdinalIgnoreCase)>=0))sources.Items.Add(item,checkedSources.Contains(item.Key));}finally{filling=false;}selected.Text=checkedSources.Count+" selected";}
  void InvalidatePlan(bool force=false){if(filling||busy&&!force)return;plan=null;grid.DataSource=null;confirm.Checked=false;stage.Text="Settings changed — Preview again.";UpdateActions();}
  void UpdateActions(){if(definition.Kind==WorkflowKind.BatchPartsSwapper)apply.Text=Request().Text("NetworkType")=="Pressure Pipe Networks"?"Open Civil 3D Swap Parts":definition.Action;apply.Enabled=!busy&&definition.CanApply&&plan!=null&&confirm.Checked&&plan.Rows.Any(r=>r.Ready&&r.Include);export.Enabled=zoom.Enabled=!busy&&plan!=null&&plan.Rows.Count>0;preview.Enabled=refresh.Enabled=!busy;}
  void Progress(WorkflowProgress p){stage.Text=p.Stage+" | "+p.Done+"/"+p.Total;progress.Style=p.Native?ProgressBarStyle.Marquee:ProgressBarStyle.Continuous;if(!p.Native)progress.Value=p.Total>0?Math.Min(100,(int)((long)p.Done*100/p.Total)):0;timing.Text="Elapsed "+p.Elapsed.ToString(@"hh\:mm\:ss")+" | Remaining "+(p.Done>0&&p.Total>p.Done?"≈ "+TimeSpan.FromSeconds(Math.Min(864000,p.Elapsed.TotalSeconds/p.Done*(p.Total-p.Done))).ToString(@"hh\:mm\:ss"):"unavailable during native work / commit");stage.Refresh();progress.Refresh();timing.Refresh();}
  void Preview(){plan=host.Preview(Request(),Progress);grid.DataSource=new BindingList<WorkflowRow>(plan.Rows);confirm.Checked=false;summary.Text=plan.Summary+Environment.NewLine+plan.Notes;stage.Text=plan.Summary;tips.SetToolTip(stage,stage.Text);tabs.SelectedIndex=1;}
  void Apply()
  {
   grid.EndEdit();var keys=plan?.Rows.Where(r=>r.Include&&r.Ready).Select(r=>r.Key).ToList();WorkflowMath.ValidateSelection(plan,keys);if(!confirm.Checked)throw new InvalidOperationException("Review and confirm first.");
   if(MessageBox.Show(this,apply.Text+" ("+keys.Count+" rows)?\n\n"+definition.Help+"\n\nThe DWG is not saved automatically. Native calls cannot be safely cancelled mid-call.",definition.Title,MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
   string message=host.Apply(plan,keys,Progress);summary.AppendText(Environment.NewLine+message);plan=null;confirm.Checked=false;stage.Text=message;progress.Value=100;if(host is INativeWorkflowHandoff handoff&&handoff.CloseAfterApply){var form=FindForm();form?.BeginInvoke((Action)(()=>form.Close()));}
  }
  void Export(){using(var file=new SaveFileDialog{Filter="Excel workbook|*.xlsx",FileName=definition.Title.Replace('/','-')+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".xlsx"})if(file.ShowDialog(this)==DialogResult.OK){string path=host.Export(plan,file.FileName);stage.Text="Excel report created: "+path;tips.SetToolTip(stage,stage.Text);}}
  void Run(Action action)
  {
   if(busy)return;busy=true;var watch=Stopwatch.StartNew();tabs.Enabled=false;preview.Enabled=apply.Enabled=export.Enabled=zoom.Enabled=refresh.Enabled=false;progress.Style=ProgressBarStyle.Marquee;
   try{action();}catch(Exception ex){stage.Text="Failed: "+ex.Message;summary.AppendText(Environment.NewLine+ex);tips.SetToolTip(stage,stage.Text);plan=null;confirm.Checked=false;}finally{busy=false;tabs.Enabled=true;progress.Style=ProgressBarStyle.Continuous;timing.Text="Elapsed "+watch.Elapsed.ToString(@"hh\:mm\:ss")+" | Native calls have no safe mid-call cancellation";UpdateActions();}
  }
  protected override void Dispose(bool disposing){if(disposing){tips.Dispose();host.Dispose();}base.Dispose(disposing);}
 }
 public sealed class CivilWorkflowDialog:Form
 {
  public CivilWorkflowDialog(IWorkflowHost host,WorkflowKind kind){var d=WorkflowDefinitions.Get(kind);Text="CivilPro — "+d.Title;ClientSize=new Size(1100,740);MinimumSize=new Size(1000,780);StartPosition=FormStartPosition.CenterParent;Controls.Add(new CivilWorkflowView(host,kind));DialogTheme.Apply(this,d.Title,"Select • review • apply checked changes or export findings");}
 }
}





