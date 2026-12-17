using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using CivilPro.Ui;
namespace CivilPro.NwcExport
{
 public sealed class NwcExportProgressDialog:Form
 {
  readonly Label stage=new Label{Dock=DockStyle.Fill,Text="Preparing selected elements..."},timing=new Label{Dock=DockStyle.Fill};readonly Stopwatch watch=Stopwatch.StartNew();readonly Timer timer=new Timer{Interval=1000};
  public NwcExportProgressDialog(){Text="CivilPro — NWC Export progress";ClientSize=new Size(660,290);MinimumSize=new Size(660,290);ControlBox=false;StartPosition=FormStartPosition.CenterScreen;var root=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(16),ColumnCount=1,RowCount=4};root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,20));root.RowStyles.Add(new RowStyle(SizeType.Absolute,30));root.RowStyles.Add(new RowStyle(SizeType.Absolute,48));root.Controls.Add(stage,0,0);root.Controls.Add(new ProgressBar{Dock=DockStyle.Fill,Style=ProgressBarStyle.Marquee},0,1);root.Controls.Add(timing,0,2);root.Controls.Add(new Label{Text="Native conversion has no reliable percentage/ETA or safe CivilPro mid-call cancellation. Repainting may pause during Autodesk processing.",Dock=DockStyle.Fill},0,3);Controls.Add(root);DialogTheme.Apply(this,"NWC Export","Converting selected model elements");timer.Tick+=(_,__)=>UpdateTime();timer.Start();UpdateTime();FormClosing+=(_,e)=>{if(e.CloseReason==CloseReason.UserClosing)e.Cancel=true;};}
  void UpdateTime(){timing.Text="Elapsed "+watch.Elapsed.ToString(@"hh\:mm\:ss")+" | Estimated remaining: unavailable (native exporter)";}
  public void SetStage(string text){stage.Text=text;UpdateTime();stage.Refresh();timing.Refresh();}
  protected override void Dispose(bool disposing){if(disposing)timer.Dispose();base.Dispose(disposing);}
 }
}

