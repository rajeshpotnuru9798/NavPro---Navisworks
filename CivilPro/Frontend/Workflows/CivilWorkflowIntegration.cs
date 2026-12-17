using System;
using System.Linq;
using System.Windows.Forms;
using CivilPro.Workflows;
namespace CivilPro.Commands
{
 public static class CivilWorkflowIntegration
 {
  static TabControl Tabs(Control root){if(root is TabControl tabs)return tabs;foreach(Control child in root.Controls){var found=Tabs(child);if(found!=null)return found;}return null;}
  public static void Attach(Form form,Func<WorkflowKind,IWorkflowHost> createHost,params WorkflowKind[] kinds)
  {
   var tabs=Tabs(form)??throw new InvalidOperationException("This tool has no tab area for its workflows.");if(tabs.ImageList==null){tabs.ImageList=new ImageList{ImageSize=new System.Drawing.Size(16,16),ColorDepth=ColorDepth.Depth32Bit};form.Disposed+=(_,__)=>tabs.ImageList?.Dispose();}
   foreach(var kind in kinds)
   {
    string name="Workflow_"+kind;if(tabs.TabPages.Cast<TabPage>().Any(p=>p.Name==name))continue;string resource="CivilPro.Frontend.Assets."+kind+".xaml";using(var stream=typeof(CivilWorkflowIntegration).Assembly.GetManifestResourceStream(resource))if(stream!=null){var drawing=(System.Windows.Media.DrawingImage)System.Windows.Markup.XamlReader.Load(stream);drawing.Freeze();var visual=new System.Windows.Media.DrawingVisual();using(var context=visual.RenderOpen())context.DrawImage(drawing,new System.Windows.Rect(0,0,32,32));var image=new System.Windows.Media.Imaging.RenderTargetBitmap(32,32,96,96,System.Windows.Media.PixelFormats.Pbgra32);image.Render(visual);var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));using(var memory=new System.IO.MemoryStream()){encoder.Save(memory);memory.Position=0;using(var bitmap=System.Drawing.Image.FromStream(memory))tabs.ImageList.Images.Add(name,new System.Drawing.Bitmap(bitmap));}}
    var page=new TabPage(WorkflowDefinitions.Title(kind)){Name=name,ImageKey=name};page.Controls.Add(new CivilWorkflowView(createHost(kind),kind));tabs.TabPages.Add(page);
   }
  }
 }
}
