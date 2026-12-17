using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CivilPro.Annotation;
using CivilPro.Commands;

internal static class Program
{
    private static int passed;
    private static void Check(bool condition, string name) { if (!condition) throw new Exception(name); passed++; Console.WriteLine("PASS " + name); }
    private static void Reject(Action action, string name) { try { action(); } catch (InvalidOperationException) { Check(true, name); return; } throw new Exception("Did not reject: " + name); }
    private static AnnotationCatalog Catalog()
    {
        var c = new AnnotationCatalog();
        c.Styles.AddRange(new[] {
            new AnnotationStyle { Key="1", Category="Label / General note", Name="Existing note" },
            new AnnotationStyle { Key="2", Category="Label / General note", Name="Approved note with a long client standard name" },
            new AnnotationStyle { Key="3", Category="Object / Pipe", Name="Pipe style" } });
        c.Items.Add(new AnnotationItem { Handle="A1", Slot="Style", Category="Label / General note", Type="NoteLabel", Layer="C-ANNO", StyleKey="1" });
        c.Items.Add(new AnnotationItem { Handle="A2", Slot="Style", Category="Label / General note", Type="NoteLabel", Layer="C-ANNO", StyleKey="1", Problem="Locked layer" });
        c.Warnings.Add("A3: Label group excluded (subentity styles require separate handling).");
        return c;
    }
    private static AnnotationMapping Map() => new AnnotationMapping { Category="Label / General note", Source="Existing note", Target="Approved note with a long client standard name" };
    private static T Field<T>(object form, string name) => (T)form.GetType().GetField(name, BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form);
    private static void Call(object form, string name) => form.GetType().GetMethod(name, BindingFlags.Instance|BindingFlags.NonPublic).Invoke(form, null);
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            var c=Catalog(); var rows=AnnotationPlanner.Preview(c,new[]{Map()});
            Check(rows.Count==2 && rows[0].Apply && !rows[1].Apply, "eligible and blocked preview rows");
            Check(rows[0].TargetKey=="2" && rows[0].Handle=="A1", "precise target and object identity");
            AnnotationPlanner.Validate(rows[0],c); Check(true,"fresh preview validation");
            Reject(()=>AnnotationPlanner.Validate(rows[1],c),"blocked row rejected");
            rows[1].Apply=true; Reject(()=>AnnotationPlanner.Validate(rows[1],c),"forced blocked checkbox rejected");
            c.Items[0].StyleKey="2"; Reject(()=>AnnotationPlanner.Validate(rows[0],c),"stale source rejected");
            c=Catalog(); c.Items[0].Layer="C-OTHER"; Reject(()=>AnnotationPlanner.Validate(rows[0],c),"stale layer rejected");
            c=Catalog(); c.Items[0].Problem="Referenced object"; Reject(()=>AnnotationPlanner.Validate(rows[0],c),"new restriction rejected");
            c=Catalog(); c.Items.RemoveAt(0); Reject(()=>AnnotationPlanner.Validate(rows[0],c),"deleted object rejected");
            c=Catalog(); c.Styles[1].Key="9"; Reject(()=>AnnotationPlanner.Validate(rows[0],c),"recreated style identity rejected");
            c=Catalog(); Reject(()=>AnnotationPlanner.Preview(c,new[]{Map(),Map()}),"duplicate source rejected");
            var same=Map(); same.Target=same.Source; Reject(()=>AnnotationPlanner.Preview(c,new[]{same}),"self replacement rejected");
            var cross=Map(); cross.Target="Pipe style"; Reject(()=>AnnotationPlanner.Preview(c,new[]{cross}),"cross category target rejected");
            c.Styles.Add(new AnnotationStyle{Key="4",Category="Label / General note",Name="Existing note"});
            Reject(()=>AnnotationPlanner.Preview(c,new[]{Map()}),"ambiguous names rejected");
            c=Catalog(); Check(AnnotationPlanner.Preview(c,new AnnotationMapping[0]).Count==0,"empty mappings are read only");

            Application.EnableVisualStyles();
            var folder=args.Length>0?args[0]:"Artifacts"; Directory.CreateDirectory(folder);
            using(var form=new AnnotationAssistDialog(Catalog, _=>throw new Exception("Native apply must not be called by preview tests"), _=>0))
            {
                form.StartPosition=FormStartPosition.Manual; form.Location=new Point(-30000,-30000); form.ShowInTaskbar=false;
                form.Show(); Application.DoEvents(); form.Refresh();
                Check(!Field<Button>(form,"applyButton").Enabled,"apply disabled before preview");
                var usage=Field<DataGridView>(form,"usage"); usage.CurrentCell=usage.Rows[1].Cells[0];
                Call(form,"AddMapping"); Call(form,"PreviewChanges");
                Check(Field<Button>(form,"applyButton").Enabled,"apply enabled for ready preview");
                Render(form,Path.Combine(folder,"AnnotationAssist-preview.png"));
                form.Size=form.MinimumSize; form.Refresh(); Render(form,Path.Combine(folder,"AnnotationAssist-minimum.png"));
                Check(form.AcceptButton==Field<Button>(form,"previewButton") && form.CancelButton==Field<Button>(form,"close"),"keyboard preview and close bindings");
                Call(form,"RemoveMapping"); Check(!Field<Button>(form,"applyButton").Enabled,"mapping edit invalidates preview");
                Field<TabControl>(form,"tabs").SelectedIndex=0; form.Refresh(); Render(form,Path.Combine(folder,"AnnotationAssist-dashboard.png"));
                form.Close();
            }
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("CivilPro.Frontend.Assets.AnnotationAssist.xaml"))
            {
                var icon=(System.Windows.Media.DrawingImage)System.Windows.Markup.XamlReader.Load(stream);icon.Freeze();
                var visual=new System.Windows.Media.DrawingVisual();using(var dc=visual.RenderOpen())dc.DrawImage(icon,new System.Windows.Rect(0,0,32,32));
                var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap(32,32,96,96,System.Windows.Media.PixelFormats.Pbgra32);bmp.Render(visual);
                var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
                using(var output=File.Create(Path.Combine(folder,"AnnotationAssist-icon.png")))png.Save(output);
                Check(icon.IsFrozen,"embedded icon loads and renders");
            }
            var ribbon=new Autodesk.Windows.RibbonControl(); Autodesk.Windows.ComponentManager.Ribbon=ribbon;
            var ui=new CivilPro.Ui.CivilProUi(); ui.Initialize(); Autodesk.AutoCAD.ApplicationServices.Application.RaiseIdle();
            var tab=ribbon.FindTab("CIVILPRO_TAB");var panel=tab.Panels.Single(p=>p.Source.Title=="Smart Tools").Source;
            var menu=panel.Items.OfType<Autodesk.Windows.RibbonSplitButton>().Single();
            var button=menu.Items.OfType<Autodesk.Windows.RibbonButton>().Single(b=>b.Id=="CIVILPRO_ANNOTATIONASSIST");
            Check(button.Text=="Annotation Assist" && button.Image!=null && button.Image.Width==32,"actual ribbon button and embedded icon");
            int menus=panel.Items.Count, panels=tab.Panels.Count;var unrelated=new Autodesk.Windows.RibbonButton{Id="KEEP_ME"}; panel.Items.Add(unrelated);
            ui.Initialize(); Autodesk.AutoCAD.ApplicationServices.Application.RaiseIdle();
            Check(panel.Items.Count==menus+1 && tab.Panels.Count==panels && panel.Items.Contains(unrelated),"repeat initialization preserves unrelated items without duplicates");
            ribbon.Tabs.Remove(tab); Autodesk.AutoCAD.ApplicationServices.Application.RaiseIdle();
            Check(ribbon.FindTab("CIVILPRO_TAB")!=null,"workspace tab removal recovers on Idle");
            tab=ribbon.FindTab("CIVILPRO_TAB");panel=tab.Panels.Single(p=>p.Source.Title=="Smart Tools").Source;menu=panel.Items.OfType<Autodesk.Windows.RibbonSplitButton>().Single();
            menus=panel.Items.Count;panels=tab.Panels.Count;panel.Items.Add(unrelated);
            ui.RestoreRibbon();
            Check(panel.Items.Count==menus+1 && panel.Items.Contains(unrelated),"explicit ribbon restore preserves unrelated items and avoids duplicates");
            var legacy=new Autodesk.Windows.RibbonPanelSource{Title="Infra Tools"};legacy.Items.Add(new Autodesk.Windows.RibbonButton{Id="CIVILPRO_ANNOTATIONASSIST",Text="Annotation Assist"});tab.Panels.Add(new Autodesk.Windows.RibbonPanel{Source=legacy});
            ui.Initialize(); Autodesk.AutoCAD.ApplicationServices.Application.RaiseIdle();
            Check(panel.Items.Count==menus+1 && menu.Items.OfType<Autodesk.Windows.RibbonButton>().Count(b=>b.Id=="CIVILPRO_ANNOTATIONASSIST")==1 && legacy.Items.Count==0,"legacy standalone button migrates without duplicates");
            var doc=new Autodesk.AutoCAD.ApplicationServices.Document();Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument=doc;
            button.CommandHandler.Execute(null);Check(doc.LastCommand=="CIVILPRO_ANNOTATIONASSIST ","ribbon dispatches registered command");ui.Terminate();
            Console.WriteLine(passed+" managed checks passed. No Civil 3D runtime integration exercised.");return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
    private static void Render(Form form,string path)
    { using(var bmp=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bmp,new Rectangle(Point.Empty,form.Size));bmp.Save(path);} }
}




