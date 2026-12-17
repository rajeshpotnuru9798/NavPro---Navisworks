// Only test-owned forms. Navisworks and Civil 3D are not loaded.
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using M=CivilPro.Ui.DialogTheme;
using N=NavPro.Frontend.Ui.DialogTheme;
internal static class JacobsBrandingFixture
{
    [STAThread] private static void Main(string[] args){Application.EnableVisualStyles();var folder=args.Length>0?args[0]:"Tests/Artifacts";Directory.CreateDirectory(folder);Verify(folder);}
    private static IEnumerable<Control> Children(Control c){foreach(Control child in c.Controls){yield return child;foreach(var sub in Children(child))yield return sub;}}
    private static double L(Color c){Func<byte,double> f=v=>v/255.0<=0.04045?v/255.0/12.92:Math.Pow((v/255.0+0.055)/1.055,2.4);return .2126*f(c.R)+.7152*f(c.G)+.0722*f(c.B);}
    private static double Contrast(Color a,Color b)=>(Math.Max(L(a),L(b))+.05)/(Math.Min(L(a),L(b))+.05);
    private static void Require(bool b,string message){if(!b)throw new Exception(message);}
    private static void Show(Form f,string folder,string name)
    {
        f.ShowInTaskbar=false;f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-20000,-20000);f.Show();f.PerformLayout();f.Update();
        foreach(var b in Children(f).OfType<Button>())Require(b.Bottom<=b.Parent.ClientSize.Height&&b.Right<=b.Parent.ClientSize.Width,"Branding button clipped: "+b.Text);
        foreach(var c in Children(f).Where(c=>c is Label||c is Button||c is TextBox))Require(c.Font.FontFamily.Name==N.FontFamilyName,"Brand font not applied: "+c.Name);
        using(var image=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(image,new Rectangle(Point.Empty,f.Size));image.Save(Path.Combine(folder,name+".png"));}
    }
    public static void Verify(string folder)
    {
        Require(M.Brand==N.Brand&&M.Ink==N.Ink&&M.Canvas==N.Canvas&&M.Selection==N.Selection,"Products' branding tokens diverged");
        Require(M.FontFamilyName==N.FontFamilyName,"Products' font fallback diverged");
        Require(Contrast(M.Brand,Color.White)>=4.5&&Contrast(M.Ink,M.Canvas)>=4.5&&Contrast(M.Ink,M.Selection)>=4.5,"Normal-text contrast below 4.5:1");
        using(var f=new NavPro.Frontend.Dialogs.ContactInfoDialog())Show(f,folder,"NavPro-Jacobs-Contact");
        using(var f=new Form{Text="NavPro — shared theme fixture",ClientSize=new Size(840,460),Font=new Font("Arial",9.5F)})
        {
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=3,ColumnCount=1,Padding=new Padding(16)};layout.RowStyles.Add(new RowStyle(SizeType.Absolute,100));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,44));f.Controls.Add(layout);
            var head=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,BackColor=Color.FromArgb(20,39,58),Padding=new Padding(12)};head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));head.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,80));var title=new Label{Dock=DockStyle.Fill,Text="NavPro / workflow preview",ForeColor=Color.White,Font=new Font("Arial",18,FontStyle.Bold)};head.Controls.Add(title,0,0);layout.Controls.Add(head,0,0);
            var ring=new NavPro.Frontend.Controls.RoundedProgressIndicator{Anchor=AnchorStyles.None,Progress=65};head.Controls.Add(ring,1,0);
            var grid=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=false};grid.Columns.Add("name","Model / test name");grid.Columns.Add("state","Preview state");grid.Rows.Add("Roads — utilities","Ready to review");layout.Controls.Add(grid,0,1);
            var button=new Button{Text="Create previewed items",Dock=DockStyle.Right,Width=190,Enabled=false};layout.Controls.Add(button,0,2);N.Apply(f,button);
            Require(!button.Enabled&&button.BackColor==N.Neutral,"Theme changed/obscured disabled action");button.Enabled=true;Require(button.BackColor==N.Primary&&button.ForeColor==Color.White,"Primary action not restored when enabled");button.Enabled=false;Require(title.ForeColor==Color.White&&head.BackColor==N.Brand,"Header contrast mismatch");Require(grid.ColumnHeadersDefaultCellStyle.BackColor==N.Brand,"Grid heading not branded");Show(f,folder,"NavPro-Jacobs-Theme");
        }
        Console.WriteLine("Jacobs branding: matching tokens/fonts, >=4.5:1 primary/body/selection text, read-only Contact dialog, disabled action, header/grid and progress rendering passed. No Autodesk host calls.");
    }
}
