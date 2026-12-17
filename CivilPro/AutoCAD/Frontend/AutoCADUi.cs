using System;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Autodesk.AutoCAD.Runtime;
using Autodesk.Windows;
using CadApp=Autodesk.AutoCAD.ApplicationServices.Application;
[assembly:ExtensionApplication(typeof(CivilPro.AutoCADHost.AutoCADUi))]
[assembly:CommandClass(typeof(CivilPro.Commands.BindXrefCommand))]
[assembly:CommandClass(typeof(CivilPro.Commands.DwgPdfExportCommand))]
[assembly:CommandClass(typeof(CivilPro.Commands.ContactInfoCommand))]
[assembly:CommandClass(typeof(CivilPro.Commands.LabelOverlapperCommand))]
namespace CivilPro.AutoCADHost
{
    public sealed class AutoCADUi:IExtensionApplication
    {
        public void Initialize(){CadApp.Idle+=Idle;}
        public void Terminate(){CadApp.Idle-=Idle;}
        private static void Idle(object sender,EventArgs args)
        {
            var ribbon=ComponentManager.Ribbon;if(ribbon==null)return;CadApp.Idle-=Idle;
            var tab=ribbon.FindTab("CIVILPRO_ACAD_TAB");if(tab==null){tab=new RibbonTab{Id="CIVILPRO_ACAD_TAB",Title="CivilPro AutoCAD"};ribbon.Tabs.Add(tab);}
            Add(tab,"Contact Info","Contact Info","CIVILPRO_ACAD_CONTACTINFO","ContactInfo.png");
            Add(tab,"Model Clean","Bind Xrefs","CIVILPRO_ACAD_BINDXREF","BindXref.png");
            Add(tab,"Model Export","Smart DWG export","CIVILPRO_ACAD_EXPORTQUEUE","DwgPdfExport.png");
            Add(tab,"Smart Tools","Label Overlapper","CIVILPRO_ACAD_LABELOVERLAPPER","LabelOverlapper.xaml");
        }
        private static void Add(RibbonTab tab,string title,string text,string command,string icon)
        {
            RibbonPanelSource source=null;foreach(var p in tab.Panels)if(p.Source?.Title==title){source=p.Source;break;}
            if(source==null){source=new RibbonPanelSource{Title=title};tab.Panels.Add(new RibbonPanel{Source=source});}
            var items=source.Items;RibbonSplitButton menu=null;
            if(title=="Smart Tools")
            {
                foreach(var item in source.Items)if(item is RibbonSplitButton existing&&existing.Id=="CIVILPRO_ACAD_SMART_MENU"){menu=existing;break;}
                if(menu==null){menu=new RibbonSplitButton{Id="CIVILPRO_ACAD_SMART_MENU",Text="Smart Tools",ShowText=true,ShowImage=true,Size=RibbonItemSize.Large,Orientation=System.Windows.Controls.Orientation.Vertical,IsSplit=false,IsSynchronizedWithCurrentItem=false,ListStyle=RibbonSplitButtonListStyle.List,ListImageSize=RibbonImageSize.Standard};source.Items.Add(menu);}
                items=menu.Items;
            }
            RibbonButton button=null;foreach(var item in items)if(item is RibbonButton b&&b.Id==command){button=b;break;}
            if(button==null){button=new RibbonButton{Id=command};items.Add(button);}
            button.Text=text;button.ShowImage=true;button.ShowText=true;button.Size=RibbonItemSize.Large;
            button.Orientation=System.Windows.Controls.Orientation.Vertical;button.CommandHandler=new Handler(command);
            using(var stream=typeof(AutoCADUi).Assembly.GetManifestResourceStream("CivilPro.Frontend.Assets."+icon))
            {
                if(stream==null)throw new InvalidOperationException("Missing embedded icon: "+icon);
                ImageSource image;
                if(icon.EndsWith(".xaml"))image=(DrawingImage)System.Windows.Markup.XamlReader.Load(stream);
                else{var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.StreamSource=stream;bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.EndInit();image=bitmap;}
                image.Freeze();button.Image=image;button.LargeImage=image;if(menu!=null){menu.Image=image;menu.LargeImage=image;button.Size=RibbonItemSize.Standard;button.Orientation=System.Windows.Controls.Orientation.Horizontal;}
            }
        }
        private sealed class Handler:ICommand
        {
            private readonly string command;public Handler(string command){this.command=command;}
            public event EventHandler CanExecuteChanged{add{}remove{}}
            public bool CanExecute(object p)=>true;
            public void Execute(object p)
            {
                if(command=="CIVILPRO_ACAD_CONTACTINFO"){new CivilPro.Commands.ContactInfoCommand().ShowContactInfo();return;}
                CadApp.DocumentManager.MdiActiveDocument?.SendStringToExecute(command+" ",true,false,false);
            }
        }
    }
}
