// Managed ribbon/host test doubles. No Autodesk assemblies or app automation.
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace Autodesk.AutoCAD.Runtime
{
    public interface IExtensionApplication { void Initialize(); void Terminate(); }
    public enum CommandFlags { Modal, Session }
    public sealed class CommandMethodAttribute : Attribute { public CommandMethodAttribute(string name, CommandFlags flags) { } }
}
namespace Autodesk.Windows
{
    public static class ComponentManager { public static RibbonControl Ribbon { get; set; } }
    public sealed class RibbonControl
    {
        public Collection<RibbonTab> Tabs { get; } = new Collection<RibbonTab>();
        public RibbonTab FindTab(string id) => Tabs.FirstOrDefault(t => t.Id == id);
    }
    public sealed class RibbonTab
    {
        public string Title { get; set; }
        public string Id { get; set; }
        public Collection<RibbonPanel> Panels { get; } = new Collection<RibbonPanel>();
    }
    public sealed class RibbonPanel { public RibbonPanelSource Source { get; set; } }
    public sealed class RibbonPanelSource
    {
        public string Title { get; set; }
        public Collection<RibbonItem> Items { get; } = new Collection<RibbonItem>();
    }
    public class RibbonItem { public string Id { get; set; } }
    public enum RibbonItemSize { Large, Standard }
    public enum RibbonSplitButtonListStyle { List }
    public enum RibbonImageSize { Standard }
    public sealed class RibbonSplitButton : RibbonItem
    {
        public string Text {get;set;}
        public bool ShowText {get;set;}
        public bool ShowImage {get;set;}
        public bool IsSplit {get;set;}
        public bool IsSynchronizedWithCurrentItem {get;set;}
        public RibbonItemSize Size {get;set;}
        public System.Windows.Controls.Orientation Orientation {get;set;}
        public RibbonSplitButtonListStyle ListStyle {get;set;}
        public RibbonImageSize ListImageSize {get;set;}
        public System.Windows.Media.ImageSource Image {get;set;}
        public System.Windows.Media.ImageSource LargeImage {get;set;}
        public Collection<RibbonItem> Items {get;}=new Collection<RibbonItem>();
    }
    public sealed class RibbonButton : RibbonItem
    {
        public string Text { get; set; }
        public bool ShowText { get; set; }
        public bool ShowImage { get; set; }
        public RibbonItemSize Size { get; set; }
        public System.Windows.Controls.Orientation Orientation { get; set; }
        public ICommand CommandHandler { get; set; }
        public string ToolTip { get; set; }
        public System.Windows.Media.ImageSource Image { get; set; }
        public System.Windows.Media.ImageSource LargeImage { get; set; }
    }
}
namespace CivilPro.Commands
{
    public sealed class ContactInfoCommand
    {
        public static int InvocationCount;
        public void ShowContactInfo() { InvocationCount++; }
    }
}
namespace Autodesk.AutoCAD.ApplicationServices
{
    public sealed class Editor { public void WriteMessage(string message, params object[] arguments) { } }
    public sealed class Document { public Editor Editor {get;}=new Editor(); public string LastCommand; public void SendStringToExecute(string command, bool a, bool b, bool c) { LastCommand=command; } }
    public sealed class DocumentCollection { public Document MdiActiveDocument {get;set;} }
    public static class Application
    {
        public static event EventHandler Idle;
        public static DocumentCollection DocumentManager {get;}=new DocumentCollection();
        public static void RaiseIdle()=>Idle?.Invoke(null,EventArgs.Empty);
    }
}
namespace CivilPro.Commands { public static class ContactInfoDialog { public const string ContactMessage="Contact to Potnuru.Rajesh@jacobs.com"; } }
