using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using CivilPro.Revizto;

namespace CivilPro.Commands
{
    internal sealed class ReviztoConnectionDialog : Form
    {
        private readonly ComboBox region=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill};
        private readonly TextBox clientId=new TextBox{Dock=DockStyle.Fill};
        private readonly TextBox secret=new TextBox{Dock=DockStyle.Fill,UseSystemPasswordChar=true};
        public ReviztoConnectionSettings Settings { get; private set; }
        public ReviztoConnectionDialog()
        {
            Text="CivilPro — Revizto connection setup";ClientSize=new Size(740,440);MinimumSize=new Size(720,470);StartPosition=FormStartPosition.CenterParent;
            var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=7,Padding=new Padding(16)};
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,160));root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            for(int i=0;i<4;i++)root.RowStyles.Add(new RowStyle(SizeType.Absolute,36));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,38));root.RowStyles.Add(new RowStyle(SizeType.Absolute,40));Controls.Add(root);
            region.Items.AddRange(ReviztoConnectionSettings.Regions);region.SelectedIndex=-1;
            Add(root,0,"Hosting region",region);Add(root,1,"OAuth client ID",clientId);Add(root,2,"Client secret if required",secret);
            var redirect=new TextBox{Text=ReviztoConnectionSettings.RegisteredRedirect,ReadOnly=true,Dock=DockStyle.Fill};Add(root,3,"Register this redirect",redirect);
            var help=new TextBox{Multiline=true,ReadOnly=true,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical,Text=
                "One-time admin setup: Revizto Workspace → Manage account info → Developer portal. Enable API access, register/activate CivilPro, and register the exact redirect shown above without a port.\r\n\r\nUse an approved desktop/public PKCE registration where available. For a confidential registration, use your approved integration credentials; never distribute an organization secret in the DLL.\r\n\r\nSign-in uses your browser and Revizto consent. Tokens and any entered secret stay in memory for this CivilPro session. CivilPro never handles your Revizto password. Region must match where the account is hosted; it is not inferred from your location."};root.Controls.Add(help,0,4);root.SetColumnSpan(help,2);
            var links=new FlowLayoutPanel{Dock=DockStyle.Fill};var portal=new Button{Text="Open Revizto Workspace",AutoSize=true};portal.Click+=(_,__)=>Process.Start(new ProcessStartInfo("https://ws.revizto.com/"){UseShellExecute=true});
            var copy=new Button{Text="Copy registered redirect",AutoSize=true};copy.Click+=(_,__)=>Clipboard.SetText(ReviztoConnectionSettings.RegisteredRedirect);links.Controls.Add(portal);links.Controls.Add(copy);root.Controls.Add(links,0,5);root.SetColumnSpan(links,2);
            var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft};var cancel=new Button{Text="Cancel",DialogResult=DialogResult.Cancel,Width=100};var connect=new Button{Text="Sign in to Revizto",AutoSize=true};actions.Controls.Add(cancel);actions.Controls.Add(connect);root.Controls.Add(actions,0,6);root.SetColumnSpan(actions,2);
            connect.Click+=(_,__)=>{try{var settings=new ReviztoConnectionSettings{Region=region.SelectedItem as string,ClientId=clientId.Text.Trim(),ClientSecret=secret.Text};settings.Validate();Settings=settings;DialogResult=DialogResult.OK;Close();}catch(Exception ex){MessageBox.Show(this,ex.Message,"Revizto setup",MessageBoxButtons.OK,MessageBoxIcon.Information);}};
            AcceptButton=connect;CancelButton=cancel;CivilPro.Ui.DialogTheme.Apply(this,"Revizto connection","Account API access • approved OAuth app • browser sign-in",connect);
        }
        private static void Add(TableLayoutPanel root,int row,string label,Control control){root.Controls.Add(new Label{Text=label,AutoSize=true,Margin=new Padding(3,7,3,0)},0,row);root.Controls.Add(control,1,row);}
    }
}
