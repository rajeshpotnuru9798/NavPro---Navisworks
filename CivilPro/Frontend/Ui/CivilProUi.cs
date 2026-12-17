using System;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Runtime;
using Autodesk.Windows;
namespace CivilPro.Ui
{
    public sealed class CivilProUi : IExtensionApplication
    {
        private const string NetworkPanelTitle = "Network Tools";
        private const string SmartPanelTitle = "Smart Tools";
        private static RibbonControl builtRibbon;
        private static RibbonControl failedRibbon;
        public void Initialize() { builtRibbon = null; failedRibbon = null; Log("Initialize: " + typeof(CivilProUi).Assembly.Location); Application.Idle -= OnIdle; Application.Idle += OnIdle; }
        public void Terminate() { Application.Idle -= OnIdle; }
        [CommandMethod("CIVILPRO_RIBBON", CommandFlags.Session)]
        public void RestoreRibbon()
        {
            builtRibbon = null; failedRibbon = null;
            if (ComponentManager.Ribbon == null)
            {
                Application.DocumentManager.MdiActiveDocument?.SendStringToExecute("_RIBBON ", true, false, false);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[CivilPro] Opening the ribbon; CivilPro initializes when the ribbon is available.\n");
                return;
            }
            OnIdle(null, EventArgs.Empty);
        }
        private static void Log(string message)
        {
            try
            {
                var folder = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CivilPro", "Logs");
                System.IO.Directory.CreateDirectory(folder);
                System.IO.File.AppendAllText(System.IO.Path.Combine(folder, "CivilPro-loading.log"), DateTime.UtcNow.ToString("o") + " " + message + Environment.NewLine);
            }
            catch { /* Diagnostic failures must never stop host startup. */ }
        }
        private static void OnIdle(object sender, EventArgs e)
        {
            var ribbon = ComponentManager.Ribbon;
            if (ribbon == null || ReferenceEquals(failedRibbon, ribbon)) return;
            if (ReferenceEquals(builtRibbon, ribbon) && ribbon.FindTab("CIVILPRO_TAB") != null) return;
            try { BuildRibbon(); builtRibbon = ribbon; Log("Ribbon ready: " + typeof(CivilProUi).Assembly.GetName().Version); }
            catch (System.Exception ex)
            {
                failedRibbon = ribbon;
                Log("Ribbon initialization failed: " + ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n[CivilPro] Ribbon initialization failed: {0}. See %LOCALAPPDATA%\\CivilPro\\Logs\\CivilPro-loading.log; retry with CIVILPRO_RIBBON.\n", ex.Message);
            }
        }
        private static void BuildRibbon()
        {
            var ribbon = ComponentManager.Ribbon; if (ribbon == null) return;
            var tab = ribbon.FindTab("CIVILPRO_TAB"); if (tab == null) { tab = new RibbonTab { Title = "CivilPro", Id = "CIVILPRO_TAB" }; ribbon.Tabs.Add(tab); }
            EnsurePanel(tab, "Contact Info", "Contact Info", "CIVILPRO_CONTACTINFO", CivilPro.Commands.ContactInfoDialog.ContactMessage, "CivilPro.Frontend.Assets.ContactInfo.png", "CivilPro.Frontend.Assets.ContactInfo_16.png", placeFirst: true);
            EnsurePanel(tab, "Model Clean", "Bind Xrefs", "CIVILPRO_BINDXREF", "Bind XREF", "CivilPro.Frontend.Assets.BindXref.png", "CivilPro.Frontend.Assets.BindXref_16.png");
            EnsurePanel(tab, "Model Export", "Solid Export", "CIVILPRO_SOLIDEXPORT", "Export a TIN surface as AutoCAD solids", "CivilPro.Frontend.Assets.Solid-Export_Icon.png", "CivilPro.Frontend.Assets.Solid-Export_Icon_16.png");
            EnsurePanel(tab, "Model Export", "NWC Export", "CIVILPRO_NWCEXPORT", "Export selected model-space element types to Navisworks NWC", "CivilPro.Frontend.Assets.NwcExport.xaml", "CivilPro.Frontend.Assets.NwcExport.xaml");
            RemovePreviousExportButton(tab);
            RemoveDeferredCtbButton(tab);
            EnsurePanel(tab, NetworkPanelTitle, "MergePipeNetworks", "CIVILPRO_MERGEPIPENETWORKS", "Merge selected gravity pipe networks", "CivilPro.Frontend.Assets.MergePipeNetworks.xaml");
            EnsurePanel(tab, NetworkPanelTitle, "MergePressureNetworks", "CIVILPRO_MERGEPRESSURENETWORKS", "Native-assisted pressure-network batch: confirm each pair in Autodesk dialogs", "CivilPro.Frontend.Assets.MergePressureNetworks.xaml");
            EnsurePanel(tab, NetworkPanelTitle, "MergeAlignments", "CIVILPRO_MERGEALIGNMENTS", "Join connected horizontal alignment geometry to a destination end; source alignments retained", "CivilPro.Frontend.Assets.MergeAlignments.xaml");
            EnsurePanel(tab, NetworkPanelTitle, "SplitPressureNetworks", "CIVILPRO_SPLITPRESSURENETWORKS", "Experimental: split part-based chains or a selected pipe run; use a drawing copy", "CivilPro.Frontend.Assets.SplitPressureNetworks.xaml");
            EnsurePanel(tab, NetworkPanelTitle, "ConnectStructure", "CIVILPRO_CONNECTSTRUCTURE", "Connect selected gravity or pressure pipes to an existing structure without replacing occupied connections", "CivilPro.Frontend.Assets.ConnectStructure.xaml");
            EnsurePanel(tab, NetworkPanelTitle, "Manhole Align", "CIVILPRO_MANHOLEALIGN", "Preview manhole rim elevations against a grading surface, highlight changes and apply a guarded batch", "CivilPro.Frontend.Assets.ManholeAlign.xaml");
            EnsurePanel(tab, NetworkPanelTitle, "Pressure Pipe Generator", "CIVILPRO_PRESSUREPIPEGENERATOR", "Preview and generate pressure routes from polylines, feature lines or alignments using catalog parts", "CivilPro.Frontend.Assets.PressurePipeGenerator.xaml");
            EnsurePanel(tab, "Model Export", "Smart DWG Export", "CIVILPRO_EXPORTQUEUE", "Queue drawings, run a read-only preflight, then export selected layouts to DWG and PDF", "CivilPro.Frontend.Assets.DwgPdfExport.png", "CivilPro.Frontend.Assets.DwgPdfExport_16.png");
            EnsurePanel(tab, "Clash Locator", "Revizto Clash Locator", "CIVILPRO_REVIZTOCLASHLOCATOR", "Open Revizto Clashes: connect, review A/B mappings and locate objects or a confirmed clash coordinate", "CivilPro.Frontend.Assets.ReviztoClashLocator.xaml");
            EnsurePanel(tab, SmartPanelTitle, "Design Review Assistant", "CIVILPRO_DESIGNREVIEW", "Read-only network criteria and selected design-profile screening with an automatic Excel review report", "CivilPro.Frontend.Assets.DesignReviewAssistant.xaml");
            EnsurePanel(tab, SmartPanelTitle, "Civil Design Impact Simulator", "CIVILPRO_DESIGNIMPACT", "Sample a hypothetical profile adjustment without modifying the drawing", "CivilPro.Frontend.Assets.DesignReviewAssistant.xaml");
            EnsurePanel(tab, SmartPanelTitle, "Annotation Assist", "CIVILPRO_ANNOTATIONASSIST", "Inspect direct style assignments, preview compatible replacements and apply a verified batch", "CivilPro.Frontend.Assets.AnnotationAssist.xaml");
            EnsurePanel(tab, SmartPanelTitle, "Batch Annotation", "CIVILPRO_BATCHANNOTATION", "Preview and create type-specific native plan labels; checked objects and drawing styles only", "CivilPro.Frontend.Assets.BatchAnnotation.xaml");
            EnsurePanel(tab, SmartPanelTitle, "Label Overlapper", "CIVILPRO_LABELOVERLAPPER", "Choose a category and check labeled elements in the dialog; preview and move only their checked labels", "CivilPro.Frontend.Assets.LabelOverlapper.xaml");
            EnsurePanel(tab, SmartPanelTitle, "Smart Quantity Takeoff Tool", "CIVILPRO_QUANTITYTAKEOFF", "Create an unpriced BOQ and utility schedule from selected gravity/pressure networks in formatted Excel", "CivilPro.Frontend.Assets.SmartQuantityTakeoff.xaml");
            EnsurePanel(tab, SmartPanelTitle, "Polyline Length Calculator", "CIVILPRO_LENGTHCALCULATOR", "Measure selected or all model-space polylines in drawing units", "CivilPro.Frontend.Assets.LengthCalculator.xaml");
            EnsurePanel(tab, "Model Clean", "XREF Path Manager", "CIVILPRO_XREFPATHMANAGER", "XREF Path Manager — preview and review before applying", "CivilPro.Frontend.Assets.XrefPathManager.xaml");
            EnsurePanel(tab, "Smart Tools", "Batch Profile Builder", "CIVILPRO_BATCHPROFILEBUILDER", "Batch Profile Builder — preview and review before applying", "CivilPro.Frontend.Assets.BatchProfileBuilder.xaml");
            EnsurePanel(tab, "Smart Tools", "Plan/Profile Sheet Assistant", "CIVILPRO_PLANPROFILESHEETASSISTANT", "Plan/Profile Sheet Assistant — preview and review before applying", "CivilPro.Frontend.Assets.PlanProfileSheetAssistant.xaml");
            EnsurePanel(tab, "Smart Tools", "Earthwork Zone Quantities", "CIVILPRO_EARTHWORKZONEQUANTITIES", "Earthwork Zone Quantities — preview and review before applying", "CivilPro.Frontend.Assets.EarthworkZoneQuantities.xaml");
            EnsurePanel(tab, "Smart Tools", "Surface Change Comparator", "CIVILPRO_SURFACECHANGECOMPARATOR", "Surface Change Comparator — preview and review before applying", "CivilPro.Frontend.Assets.SurfaceChangeComparator.xaml");
            EnsurePanel(tab, "Smart Tools", "Surface Quality Checker", "CIVILPRO_SURFACEQUALITYCHECKER", "Surface Quality Checker — preview and review before applying", "CivilPro.Frontend.Assets.SurfaceQualityChecker.xaml");
            EnsurePanel(tab, "Smart Tools", "Smart Renamer", "CIVILPRO_SMARTNETWORKRENAMER", "Smart Renamer — rename named Civil objects by type, style or find/replace", "CivilPro.Frontend.Assets.SmartNetworkRenamer.xaml");
            EnsurePanel(tab, "Smart Tools", "Pipe Lowering Designer", "CIVILPRO_PIPELOWERINGDESIGNER", "Pipe Lowering Designer — preview and review before applying", "CivilPro.Frontend.Assets.PipeLoweringDesigner.xaml");
            EnsurePanel(tab, "Smart Tools", "Network Import from Excel", "CIVILPRO_NETWORKIMPORTFROMEXCEL", "Network Import from Excel — preview and review before applying", "CivilPro.Frontend.Assets.NetworkImportFromExcel.xaml");
            EnsurePanel(tab, "Smart Tools", "Batch Parts Swapper", "CIVILPRO_BATCHPARTSSWAPPER", "Batch Parts Swapper — preview and review before applying", "CivilPro.Frontend.Assets.BatchPartsSwapper.xaml");
            EnsurePanel(tab, "Smart Tools", "Batch Pipe Slope Editor", "CIVILPRO_BATCHPIPESLOPEEDITOR", "Batch Pipe Slope Editor — preview and review before applying", "CivilPro.Frontend.Assets.BatchPipeSlopeEditor.xaml");
            EnsurePanel(tab, "QA Check", "Disconnected Network Finder", "CIVILPRO_DISCONNECTEDNETWORKFINDER", "Disconnected Network Finder — preview and review before applying", "CivilPro.Frontend.Assets.DisconnectedNetworkFinder.xaml");
            EnsureToolMenu(tab,NetworkPanelTitle,"CIVILPRO_NETWORK_MENU",new[]{"CIVILPRO_MERGEPIPENETWORKS","CIVILPRO_MERGEPRESSURENETWORKS","CIVILPRO_MERGEALIGNMENTS","CIVILPRO_SPLITPRESSURENETWORKS","CIVILPRO_CONNECTSTRUCTURE","CIVILPRO_MANHOLEALIGN","CIVILPRO_PRESSUREPIPEGENERATOR"});
            EnsureToolMenu(tab,SmartPanelTitle,"CIVILPRO_SMART_MENU",new[]{"CIVILPRO_DESIGNREVIEW","CIVILPRO_DESIGNIMPACT","CIVILPRO_ANNOTATIONASSIST","CIVILPRO_BATCHANNOTATION","CIVILPRO_LABELOVERLAPPER","CIVILPRO_QUANTITYTAKEOFF","CIVILPRO_LENGTHCALCULATOR","CIVILPRO_BATCHPROFILEBUILDER","CIVILPRO_PLANPROFILESHEETASSISTANT","CIVILPRO_EARTHWORKZONEQUANTITIES","CIVILPRO_SURFACECHANGECOMPARATOR","CIVILPRO_SURFACEQUALITYCHECKER","CIVILPRO_SMARTNETWORKRENAMER","CIVILPRO_PIPELOWERINGDESIGNER","CIVILPRO_NETWORKIMPORTFROMEXCEL","CIVILPRO_BATCHPARTSSWAPPER","CIVILPRO_BATCHPIPESLOPEEDITOR"});
            RemoveEmptyLegacyPanels(tab);
        }
        private static void EnsureToolMenu(RibbonTab tab,string title,string id,string[] commands)
        {
            RibbonPanelSource source=null;foreach(var panel in tab.Panels)if(panel.Source?.Title==title){source=panel.Source;break;}
            if(source==null)return;
            RibbonSplitButton menu=null;foreach(var item in source.Items)if(item is RibbonSplitButton existing&&existing.Id==id){menu=existing;break;}
            if(menu==null){menu=new RibbonSplitButton{Id=id};source.Items.Insert(0,menu);}
            menu.Text=title;menu.ShowText=true;menu.ShowImage=true;menu.Size=RibbonItemSize.Large;
            menu.Orientation=System.Windows.Controls.Orientation.Vertical;menu.IsSplit=false;menu.IsSynchronizedWithCurrentItem=false;
            menu.ListStyle=RibbonSplitButtonListStyle.List;menu.ListImageSize=RibbonImageSize.Standard;
            foreach(string command in commands)
            {
                RibbonButton button=null;
                for(int i=menu.Items.Count-1;i>=0;i--)if(menu.Items[i] is RibbonButton child&&child.Id==command){button=child;menu.Items.RemoveAt(i);}
                for(int i=source.Items.Count-1;i>=0;i--)if(source.Items[i] is RibbonButton direct&&direct.Id==command){if(button==null)button=direct;source.Items.RemoveAt(i);}
                if(button==null)continue;
                button.Size=RibbonItemSize.Standard;button.Orientation=System.Windows.Controls.Orientation.Horizontal;menu.Items.Add(button);
                if(command==commands[0]){menu.Image=button.Image;menu.LargeImage=button.LargeImage;}
            }
        }
        private static void RemoveEmptyLegacyPanels(RibbonTab tab)
        {
            for(int p=tab.Panels.Count-1;p>=0;p--)
            {
                var source=tab.Panels[p].Source;if(source==null)continue;
                for(int i=source.Items.Count-1;i>=0;i--)
                    if(source.Items[i] is RibbonSplitButton menu && menu.Id=="CIVILPRO_INFRA_MENU" && menu.Items.Count==0)source.Items.RemoveAt(i);
                if((source.Title=="Infra Tools"||source.Title=="Merger"||source.Title=="Exports")&&source.Items.Count==0)tab.Panels.RemoveAt(p);
            }
        }
        private static void RemoveDeferredCtbButton(RibbonTab tab)
        {
            // Deferred pending user acceptance checks. Keep source, icon, tests
            // and direct command for later internal testing; hide only our UI.
            for (int p = tab.Panels.Count - 1; p >= 0; p--)
            {
                var panel = tab.Panels[p];
                if (panel.Source == null) continue;
                var items = panel.Source.Items;
                for (int i = items.Count - 1; i >= 0; i--)
                    if (items[i].Id == "CIVILPRO_CTBCREATOR" || items[i].Id == "MYTOOLS_CTBCREATOR")
                        items.RemoveAt(i);
                if (panel.Source.Title == "Exports" && items.Count == 0) tab.Panels.RemoveAt(p);
            }
        }
        private static void RemovePreviousExportButton(RibbonTab tab)
        {
            // Replace the old DWG/PDF entry with Export Queue. Preserve every
            // unrelated item and its command for backwards compatibility.
            foreach (var panel in tab.Panels)
            {
                if (panel.Source == null || (panel.Source.Title != "Model Export" && panel.Source.Title != "Exports")) continue;
                for (int i = panel.Source.Items.Count - 1; i >= 0; i--)
                {
                    if (panel.Source.Items[i] is RibbonButton button &&
                        (button.Id == "CIVILPRO_DWGPDFEXPORT" || button.Text == "DWG/PDF Export"))
                        panel.Source.Items.RemoveAt(i);
                }
            }
        }
        private static void EnsurePanel(RibbonTab tab, string title, string text, string command, string tooltip, string resourceName, string smallResourceName = null, bool placeFirst = false)
        {
            RibbonPanelSource source = null;
            RibbonPanel targetPanel = null;
            foreach (var panel in tab.Panels) if (panel.Source != null && panel.Source.Title == title) { source = panel.Source; targetPanel = panel; break; }
            if (source == null) { source = new RibbonPanelSource { Title = title }; targetPanel = new RibbonPanel { Source = source }; tab.Panels.Add(targetPanel); }
            // Contact Info is always first, even when reusing an existing tab.
            if (placeFirst && tab.Panels.IndexOf(targetPanel) > 0) { tab.Panels.Remove(targetPanel); tab.Panels.Insert(0, targetPanel); }
            var items = source.Items;
            string menuId=title==NetworkPanelTitle?"CIVILPRO_NETWORK_MENU":title==SmartPanelTitle?"CIVILPRO_SMART_MENU":null;
            if(menuId!=null)foreach(var item in source.Items)if(item is RibbonSplitButton currentMenu&&currentMenu.Id==menuId){items=currentMenu.Items;break;}
            RibbonButton migrated = null;
            // Move only exact command IDs out of earlier direct/menu locations.
            // Keep unrelated entries and menus, and reuse native ribbon objects.
            foreach(var panel in tab.Panels)
            {
                if(panel.Source==null)continue;
                var oldItems=panel.Source.Items;
                for(int i=oldItems.Count-1;i>=0;i--)
                {
                    if(oldItems[i] is RibbonSplitButton menu && menu.Id=="CIVILPRO_INFRA_MENU")
                        for(int j=menu.Items.Count-1;j>=0;j--)
                            if(menu.Items[j] is RibbonButton child && child.Id==command){migrated=child;menu.Items.RemoveAt(j);}
                    if(!ReferenceEquals(oldItems,items) && oldItems[i] is RibbonButton old && old.Id==command){migrated=old;oldItems.RemoveAt(i);}
                }
            }
            RibbonButton button = null;
            foreach (var item in items) if (item is RibbonButton existing && (existing.Id == command || existing.Text == text)) { button = existing; break; }
            bool add = button == null;
            if (button == null) button = migrated ?? new RibbonButton();
            button.Id = command; button.Text = text; button.ShowText = true; button.ShowImage = true;
            button.Size = RibbonItemSize.Large;
            button.Orientation = System.Windows.Controls.Orientation.Vertical;
            button.CommandHandler = new CommandHandler(command); button.ToolTip = tooltip;
            // Keep the large-button image at its native 32x32 size. The ribbon
            // can use the separate 16x16 image when the panel is compacted.
            button.LargeImage = LoadImage(resourceName);
            button.Image = smallResourceName == null ? button.LargeImage : LoadImage(smallResourceName);
            if (add) items.Add(button);
            if (placeFirst && source.Items.IndexOf(button) > 0) { source.Items.Remove(button); source.Items.Insert(0, button); }
        }
        private static System.Windows.Media.ImageSource LoadImage(string resourceName)
        {
            using (var stream = typeof(CivilProUi).Assembly.GetManifestResourceStream(resourceName))
            {
                if (stream == null) return null;
                if (resourceName.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase))
                {
                    var vector = (System.Windows.Media.DrawingImage)System.Windows.Markup.XamlReader.Load(stream);
                    vector.Freeze(); return vector;
                }
                var image = new BitmapImage();
                image.BeginInit();
                image.StreamSource = stream;
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.EndInit();
                image.Freeze();
                return image;
            }
        }
        private sealed class CommandHandler : ICommand
        {
            private readonly string command; public CommandHandler(string command) { this.command = command; }
            public event EventHandler CanExecuteChanged { add { } remove { } }
            public bool CanExecute(object parameter) { return true; }
            public void Execute(object parameter)
            {
                // This read-only dialog needs no drawing, so it also works from
                // the ribbon when no document is active. Other commands retain
                // the existing command-line dispatch behavior.
                if (command == "CIVILPRO_CONTACTINFO") { new CivilPro.Commands.ContactInfoCommand().ShowContactInfo(); return; }
                Application.DocumentManager.MdiActiveDocument?.SendStringToExecute(command + " ", true, false, false);
            }
        }
    }
}





