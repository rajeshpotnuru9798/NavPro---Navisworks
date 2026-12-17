using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CivilPro.Ui;
namespace CivilPro.NwcExport
{
 public sealed class NwcExportDialog:Form
 {
  readonly CheckedListBox types=new CheckedListBox{Name="NwcTypes",Dock=DockStyle.Fill,CheckOnClick=true};
  readonly DataGridView grid=new DataGridView{Name="NwcSelection",Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AutoGenerateColumns=true,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,RowHeadersVisible=false};
  readonly TextBox filename=new TextBox{Name="NwcFilename",Dock=DockStyle.Fill};
  readonly Button export=new Button{Name="NwcExport",Text="Export NWC",AutoSize=true},pick=new Button{Name="NwcPick",Text="Pick in drawing",AutoSize=true},all=new Button{Name="NwcAll",Text="Select all matching",AutoSize=true},clear=new Button{Text="Clear selection",AutoSize=true},close=new Button{Text="Close",AutoSize=true};
  readonly Label status=new Label{Name="NwcStatus",Dock=DockStyle.Fill,AutoEllipsis=true};readonly ProgressBar progress=new ProgressBar{Dock=DockStyle.Fill};
  readonly Func<IntPtr,ISet<string>,bool,IList<NwcItem>> select;readonly Func<IntPtr,string> folder;
  IList<NwcItem> selected=new List<NwcItem>();
  public IList<NwcItem> SelectedItems{get;private set;}public string OutputPath{get;private set;}
  public NwcExportDialog(IList<NwcItem> available,string drawing,Func<IntPtr,ISet<string>,bool,IList<NwcItem>> select,Func<IntPtr,string> folder=null)
  {
   this.select=select;this.folder=folder??Browse;Text="CivilPro — NWC Export";ClientSize=new Size(1000,720);MinimumSize=new Size(900,700);StartPosition=FormStartPosition.CenterParent;
   var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(12)};root.RowStyles.Add(new RowStyle(SizeType.Absolute,82));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,36));root.RowStyles.Add(new RowStyle(SizeType.Absolute,62));root.RowStyles.Add(new RowStyle(SizeType.Absolute,44));Controls.Add(root);
   root.Controls.Add(new Label{Dock=DockStyle.Fill,Text="Choose element types, then pick objects in model space or explicitly select all matching. Blocks and XREFs export as whole insertions. Civil dependencies can prevent a selection-only copy. The source drawing is retained. Exporter visibility/geometry settings still apply."},0,0);
   var split=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2};split.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,270));split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));var group=new GroupBox{Text="Available element types",Dock=DockStyle.Fill};group.Controls.Add(types);split.Controls.Add(group,0,0);var chosen=new GroupBox{Text="Selected model-space objects",Dock=DockStyle.Fill};chosen.Controls.Add(grid);split.Controls.Add(chosen,1,0);root.Controls.Add(split,0,1);
   foreach(var category in available.GroupBy(x=>x.Category).OrderBy(x=>x.Key))types.Items.Add(new Category{Key=category.Key,Count=category.Count()},true);
   var name=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2};name.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,140));name.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));name.Controls.Add(new Label{Text="Output file name",Dock=DockStyle.Fill},0,0);name.Controls.Add(filename,1,0);filename.Text=Path.GetFileNameWithoutExtension(drawing)+"_Selection";root.Controls.Add(name,0,2);
   var state=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2};state.RowStyles.Add(new RowStyle(SizeType.Percent,100));state.RowStyles.Add(new RowStyle(SizeType.Absolute,14));state.Controls.Add(status,0,0);state.Controls.Add(progress,0,1);root.Controls.Add(state,0,3);
   var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};actions.Controls.AddRange(new Control[]{pick,all,clear,export,close});root.Controls.Add(actions,0,4);CancelButton=close;
   pick.Click+=(_,__)=>Choose(false);all.Click+=(_,__)=>Choose(true);clear.Click+=(_,__)=>{selected=new List<NwcItem>();RefreshRows();};close.Click+=(_,__)=>Close();types.ItemCheck+=(_,__)=>BeginInvoke((Action)(()=>{if(IsDisposed||Disposing)return;selected=NwcPolicy.Filter(selected,Categories());RefreshRows();}));export.Click+=(_,__)=>Export();RefreshRows();DialogTheme.Apply(this,"NWC Export","Select model elements • choose types • export to Navisworks",export);
  }
  sealed class Category{public string Key;public int Count;public override string ToString()=>Key+" ("+Count+")";}
  ISet<string> Categories()=>new HashSet<string>(types.CheckedItems.Cast<Category>().Select(x=>x.Key));
  void RefreshRows(){grid.DataSource=null;grid.DataSource=selected.ToList();export.Enabled=selected.Count>0;status.Text=selected.Count+" selected | Autodesk NWC Export Utility for this host version is required.";}
  void Choose(bool every){try{var result=select(Handle,Categories(),every);if(result!=null){selected=result;RefreshRows();}else status.Text="Selection cancelled; previous selection retained.";}catch(Exception ex){status.Text="Selection failed: "+ex.Message;}}
  void Export(){try{selected=NwcPolicy.Filter(selected,Categories());RefreshRows();if(selected.Count==0)throw new ArgumentException("Select at least one model-space object.");string location=folder(Handle);if(location==null)return;OutputPath=NwcPolicy.Output(location,filename.Text);SelectedItems=selected.ToList();DialogResult=DialogResult.OK;Close();}catch(Exception ex){status.Text=ex.Message;}}
  static string Browse(IntPtr owner){using(var dialog=new FolderBrowserDialog{Description="Choose the folder for the selected NWC model",ShowNewFolderButton=true})return dialog.ShowDialog(new DialogOwner(owner))==DialogResult.OK?dialog.SelectedPath:null;}
  sealed class DialogOwner:IWin32Window{public DialogOwner(IntPtr handle){Handle=handle;}public IntPtr Handle{get;}}
 }
}


