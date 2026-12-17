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
internal static class RibbonFixture
{
    public static void Verify()
    {
        var ui = new CivilPro.Ui.CivilProUi();
        Autodesk.Windows.ComponentManager.Ribbon = null;
        ui.Initialize(); Autodesk.AutoCAD.ApplicationServices.Application.RaiseIdle();
        var ribbon = new Autodesk.Windows.RibbonControl();
        var tab = new Autodesk.Windows.RibbonTab { Id = "CIVILPRO_TAB", Title = "CivilPro" };
        ribbon.Tabs.Add(tab);
        var deferredExports=new Autodesk.Windows.RibbonPanelSource{Title="Exports"};
        var keepExport=new Autodesk.Windows.RibbonButton{Id="KEEP_EXPORT",Text="Other export tool"};
        deferredExports.Items.Add(keepExport);
        deferredExports.Items.Add(new Autodesk.Windows.RibbonButton{Id="CIVILPRO_CTBCREATOR",Text="CTB Creator"});
        tab.Panels.Add(new Autodesk.Windows.RibbonPanel{Source=deferredExports});
        var export = new Autodesk.Windows.RibbonPanelSource { Title = "Model Export" };
        var other = new Autodesk.Windows.RibbonButton { Id = "KEEP_OTHER", Text = "Another tool" };
        export.Items.Add(other);
        export.Items.Add(new Autodesk.Windows.RibbonButton { Id = "CIVILPRO_DWGPDFEXPORT", Text = "DWG/PDF Export" });
        tab.Panels.Add(new Autodesk.Windows.RibbonPanel { Source = export });
        var contact = new Autodesk.Windows.RibbonPanelSource { Title = "Contact Info" };
        var otherInfo = new Autodesk.Windows.RibbonButton { Id = "KEEP_INFO", Text = "Other information" };
        contact.Items.Add(otherInfo);
        contact.Items.Add(new Autodesk.Windows.RibbonButton { Id = "CIVILPRO_CONTACTINFO", Text = "Contact Info" });
        tab.Panels.Add(new Autodesk.Windows.RibbonPanel { Source = contact });
        var previousInfra = new Autodesk.Windows.RibbonPanelSource { Title = "Merger" };
        var legacyMenu=new Autodesk.Windows.RibbonSplitButton{Id="CIVILPRO_INFRA_MENU"};
        legacyMenu.Items.Add(new Autodesk.Windows.RibbonButton{Id="CIVILPRO_EXPORTQUEUE",Text="Export Queue and Preflight"});
        legacyMenu.Items.Add(new Autodesk.Windows.RibbonButton{Id="CIVILPRO_LABELOVERLAPPER",Text="Label Overlapper"});
        previousInfra.Items.Add(legacyMenu);
        previousInfra.Items.Add(new Autodesk.Windows.RibbonButton { Id = "CIVILPRO_MERGEPIPENETWORKS", Text = "MergePipeNetworks" });
        var otherInfra=new Autodesk.Windows.RibbonButton{Id="KEEP_INFRA",Text="Other infrastructure tool"};previousInfra.Items.Add(otherInfra);
        tab.Panels.Add(new Autodesk.Windows.RibbonPanel { Source = previousInfra });
        Autodesk.Windows.ComponentManager.Ribbon = ribbon;
        Autodesk.AutoCAD.ApplicationServices.Application.RaiseIdle();
        if (tab.Panels[0].Source != contact || contact.Items[0].Id != "CIVILPRO_CONTACTINFO") throw new Exception("Contact panel / button must be first.");
        if (!contact.Items.Contains(otherInfo) || !export.Items.Contains(other)) throw new Exception("Unrelated items were removed.");
        if (export.Items.Any(i => i.Id == "CIVILPRO_DWGPDFEXPORT") || !export.Items.Any(i => i.Id == "CIVILPRO_SOLIDEXPORT")) throw new Exception("Model Export layout is incorrect.");
        if (tab.Panels.Single(p => p.Source.Title == "Exports").Source.Items.Any(i => i.Id == "CIVILPRO_DWGPDFEXPORT")) throw new Exception("Legacy exporter should be migrated to Infra Tools Export Queue, preserving its command separately.");
        if(deferredExports.Items.Count!=1||!deferredExports.Items.Contains(keepExport))throw new Exception("Deferred CTB button must be removed without removing unrelated exports.");
        System.IO.Directory.CreateDirectory("Tests/Artifacts");
        var button = (Autodesk.Windows.RibbonButton)contact.Items[0];
        if (button.ToolTip != "Contact to Potnuru.Rajesh@jacobs.com" || ((BitmapImage)button.LargeImage).PixelWidth != 32 || ((BitmapImage)button.Image).PixelWidth != 16) throw new Exception("Contact tooltip or embedded icon sizes are incorrect.");
        var network=tab.Panels.Single(p=>p.Source.Title=="Network Tools").Source;
        var smart=tab.Panels.Single(p=>p.Source.Title=="Smart Tools").Source;
        var networkMenu=network.Items.OfType<Autodesk.Windows.RibbonSplitButton>().Single();
        var smartMenu=smart.Items.OfType<Autodesk.Windows.RibbonSplitButton>().Single();
        foreach(var menu in new[]{networkMenu,smartMenu})if(menu.IsSplit||menu.IsSynchronizedWithCurrentItem||menu.LargeImage==null||menu.ListStyle!=Autodesk.Windows.RibbonSplitButtonListStyle.List)throw new Exception("Panels must have menu-only dropdowns with icons.");
        var expectedNetwork=new[]{"CIVILPRO_MERGEPIPENETWORKS","CIVILPRO_MERGEPRESSURENETWORKS","CIVILPRO_MERGEALIGNMENTS","CIVILPRO_SPLITPRESSURENETWORKS","CIVILPRO_CONNECTSTRUCTURE","CIVILPRO_MANHOLEALIGN","CIVILPRO_PRESSUREPIPEGENERATOR"};
        var expectedSmart=new[]{"CIVILPRO_DESIGNREVIEW","CIVILPRO_ANNOTATIONASSIST","CIVILPRO_BATCHANNOTATION","CIVILPRO_LABELOVERLAPPER","CIVILPRO_QUANTITYTAKEOFF","CIVILPRO_BATCHPROFILEBUILDER","CIVILPRO_PLANPROFILESHEETASSISTANT","CIVILPRO_EARTHWORKZONEQUANTITIES","CIVILPRO_SURFACECHANGECOMPARATOR","CIVILPRO_SURFACEQUALITYCHECKER","CIVILPRO_SMARTNETWORKRENAMER","CIVILPRO_PIPELOWERINGDESIGNER","CIVILPRO_NETWORKIMPORTFROMEXCEL","CIVILPRO_BATCHPARTSSWAPPER","CIVILPRO_BATCHPIPESLOPEEDITOR"};
        if(!networkMenu.Items.Select(i=>i.Id).SequenceEqual(expectedNetwork)||!smartMenu.Items.Select(i=>i.Id).SequenceEqual(expectedSmart))throw new Exception("Dropdown membership or order differs from requested layout.");
        if(previousInfra.Items.Count!=1||!previousInfra.Items.Contains(otherInfra)||legacyMenu.Items.Count!=0)throw new Exception("Legacy tools not moved cleanly or unrelated item removed.");
        if(!export.Items.Any(i=>i.Id=="CIVILPRO_EXPORTQUEUE"))throw new Exception("Export Queue must be in Model Export.");
        var nwc=export.Items.OfType<Autodesk.Windows.RibbonButton>().Single(b=>b.Id=="CIVILPRO_NWCEXPORT");
        if(nwc.Text!="NWC Export"||nwc.CommandHandler==null||nwc.LargeImage==null||nwc.LargeImage.Width!=32||nwc.LargeImage.Height!=32)throw new Exception("NWC Export button/icon missing in Model Export.");
        var mergerItems=networkMenu.Items.Concat(smartMenu.Items).Concat(export.Items.Where(i=>i.Id=="CIVILPRO_EXPORTQUEUE")).OfType<Autodesk.Windows.RibbonButton>().ToList();
        if(mergerItems.Count!=23||mergerItems.Select(b=>b.Id).Distinct().Count()!=23||mergerItems.Any(b=>b.CommandHandler==null||!b.ShowText||!b.ShowImage)||network.Items.Count!=1||smart.Items.Count!=1)throw new Exception("Dropdowns lost a command, text or icon, or retained direct duplicates.");
        foreach(var id in new[]{"CIVILPRO_DESIGNREVIEW","CIVILPRO_QUANTITYTAKEOFF","CIVILPRO_BATCHANNOTATION","CIVILPRO_LABELOVERLAPPER","CIVILPRO_PRESSUREPIPEGENERATOR"})
        {
            var item=mergerItems.Single(b=>b.Id==id);
            if(item.LargeImage==null||item.LargeImage.Width!=32||item.LargeImage.Height!=32)throw new Exception("Missing 32-unit network insight icon: "+id);
            var dv=new System.Windows.Media.DrawingVisual();using(var dc=dv.RenderOpen())dc.DrawImage(item.LargeImage,new System.Windows.Rect(0,0,128,128));
            var bmp=new RenderTargetBitmap(128,128,96,96,System.Windows.Media.PixelFormats.Pbgra32);bmp.Render(dv);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));using(var f=System.IO.File.Create("Tests/Artifacts/"+id+"-icon.png"))png.Save(f);
        }
        var manhole=mergerItems.Single(b=>b.Id=="CIVILPRO_MANHOLEALIGN");
        if(manhole.Text!="Manhole Align"||manhole.LargeImage==null||manhole.LargeImage.Width!=32)throw new Exception("Manhole Align ribbon icon missing");
        var mhVisual=new System.Windows.Media.DrawingVisual();using(var drawing=mhVisual.RenderOpen())drawing.DrawImage(manhole.LargeImage,new System.Windows.Rect(0,0,128,128));
        var mhBitmap=new RenderTargetBitmap(128,128,96,96,System.Windows.Media.PixelFormats.Pbgra32);mhBitmap.Render(mhVisual);var mhEncoder=new PngBitmapEncoder();mhEncoder.Frames.Add(BitmapFrame.Create(mhBitmap));using(var stream=System.IO.File.Create("Tests/Artifacts/Manhole-Align-icon.png"))mhEncoder.Save(stream);
        var merger = mergerItems.Single(b => b.Id == "CIVILPRO_MERGEPIPENETWORKS");
        if (merger.Id != "CIVILPRO_MERGEPIPENETWORKS" || merger.LargeImage == null || merger.LargeImage.Width != 32) throw new Exception("Merger command / vector icon incorrect.");
        System.IO.Directory.CreateDirectory("Tests/Artifacts");
        var visual = new System.Windows.Media.DrawingVisual();
        using (var drawing = visual.RenderOpen()) drawing.DrawImage(merger.LargeImage, new System.Windows.Rect(0, 0, 128, 128));
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(128, 128, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder(); encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        using (var stream = System.IO.File.Create("Tests/Artifacts/MergePipeNetworks-icon.png")) encoder.Save(stream);
        int panelCount = tab.Panels.Count, contactItemCount = contact.Items.Count;
        var pressure = mergerItems.Single(b => b.Id == "CIVILPRO_MERGEPRESSURENETWORKS");
        if (pressure.LargeImage == null || pressure.LargeImage.Width != 32) throw new Exception("Pressure icon missing / wrong size.");
        var pressureVisual = new System.Windows.Media.DrawingVisual();
        using (var drawing = pressureVisual.RenderOpen()) drawing.DrawImage(pressure.LargeImage, new System.Windows.Rect(0, 0, 128, 128));
        var pressureBitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(128, 128, 96, 96, System.Windows.Media.PixelFormats.Pbgra32); pressureBitmap.Render(pressureVisual);
        var pressureEncoder = new System.Windows.Media.Imaging.PngBitmapEncoder(); pressureEncoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(pressureBitmap));
        using (var stream = System.IO.File.Create("Tests/Artifacts/MergePressureNetworks-icon.png")) pressureEncoder.Save(stream);
        var alignment = mergerItems.Single(b => b.Id == "CIVILPRO_MERGEALIGNMENTS");
        if (alignment.Text != "MergeAlignments" || alignment.LargeImage == null || alignment.LargeImage.Width != 32 || alignment.LargeImage.Height != 32) throw new Exception("Alignment command / vector icon missing or wrong size.");
        var alignmentVisual = new System.Windows.Media.DrawingVisual();
        using (var drawing = alignmentVisual.RenderOpen()) drawing.DrawImage(alignment.LargeImage, new System.Windows.Rect(0, 0, 128, 128));
        var alignmentBitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(128, 128, 96, 96, System.Windows.Media.PixelFormats.Pbgra32); alignmentBitmap.Render(alignmentVisual);
        var alignmentEncoder = new System.Windows.Media.Imaging.PngBitmapEncoder(); alignmentEncoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(alignmentBitmap));
        using (var stream = System.IO.File.Create("Tests/Artifacts/MergeAlignments-icon.png")) alignmentEncoder.Save(stream);
        var split = mergerItems.Single(b => b.Id == "CIVILPRO_SPLITPRESSURENETWORKS");
        if (split.Text != "SplitPressureNetworks" || split.LargeImage == null || split.LargeImage.Width != 32 || split.LargeImage.Height != 32) throw new Exception("Split button/icon missing or wrong size.");
        var splitVisual = new System.Windows.Media.DrawingVisual();
        using (var drawing = splitVisual.RenderOpen()) drawing.DrawImage(split.LargeImage, new System.Windows.Rect(0,0,128,128));
        var splitBitmap = new RenderTargetBitmap(128,128,96,96,System.Windows.Media.PixelFormats.Pbgra32); splitBitmap.Render(splitVisual);
        var splitEncoder = new PngBitmapEncoder(); splitEncoder.Frames.Add(BitmapFrame.Create(splitBitmap));
        using (var stream = System.IO.File.Create("Tests/Artifacts/SplitPressureNetworks-icon.png")) splitEncoder.Save(stream);
        var connection = mergerItems.Single(b => b.Id == "CIVILPRO_CONNECTSTRUCTURE");
        if (connection.Text != "ConnectStructure" || connection.LargeImage == null || connection.LargeImage.Width != 32 || connection.LargeImage.Height != 32) throw new Exception("Structure connection button/icon incorrect.");
        var connectionVisual = new System.Windows.Media.DrawingVisual();
        using (var drawing = connectionVisual.RenderOpen()) drawing.DrawImage(connection.LargeImage, new System.Windows.Rect(0,0,128,128));
        var connectionBitmap = new RenderTargetBitmap(128,128,96,96,System.Windows.Media.PixelFormats.Pbgra32); connectionBitmap.Render(connectionVisual);
        var connectionEncoder = new PngBitmapEncoder(); connectionEncoder.Frames.Add(BitmapFrame.Create(connectionBitmap));
        using (var stream = System.IO.File.Create("Tests/Artifacts/ConnectStructure-icon.png")) connectionEncoder.Save(stream);
        ui.Initialize(); Autodesk.AutoCAD.ApplicationServices.Application.RaiseIdle();
        if (tab.Panels.Count != panelCount || contact.Items.Count != contactItemCount || previousInfra.Items.Count!=1 || networkMenu.Items.Count!=7||smartMenu.Items.Count!=15||network.Items.Count!=1||smart.Items.Count!=1) throw new Exception("Repeated ribbon initialization produced duplicates.");
        previousInfra.Items.Add(new Autodesk.Windows.RibbonButton{Id="CIVILPRO_MANHOLEALIGN",Text="Manhole Align"});
        ui.Initialize();Autodesk.AutoCAD.ApplicationServices.Application.RaiseIdle();
        if(previousInfra.Items.Count!=1||networkMenu.Items.Count!=7||smartMenu.Items.Count!=15)throw new Exception("Legacy direct duplicate was not removed safely.");
        var commandDocument=new Autodesk.AutoCAD.ApplicationServices.Document();Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument=commandDocument;
        foreach(var entry in mergerItems){entry.CommandHandler.Execute(null);if(commandDocument.LastCommand!=entry.Id+" ")throw new Exception("Drop-down command dispatch mismatch: "+entry.Text);}
        if(tab.Panels.Any(p=>p.Source.Items.Any(i=>i.Id=="CIVILPRO_CTBCREATOR")))throw new Exception("Deferred CTB button was recreated.");
        nwc.CommandHandler.Execute(null);if(commandDocument.LastCommand!="CIVILPRO_NWCEXPORT ")throw new Exception("NWC ribbon command dispatch failed.");
        Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument = null;
        button.CommandHandler.Execute(null);
        if (CivilPro.Commands.ContactInfoCommand.InvocationCount != 1) throw new Exception("Contact button must work without an active drawing.");
        ui.Terminate();
        Console.WriteLine("Ribbon fixture: Network Tools dropdown (7), Smart Tools dropdown (15), Model Export queue, icons, legacy migration and repeat initialization passed. Not an in-Civil-3D test.");
    }
}








