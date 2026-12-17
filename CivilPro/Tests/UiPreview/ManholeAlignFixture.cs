// Test-owned offscreen dialog. No Civil 3D API calls, drawing changes or native graphics.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using CivilPro.ManholeAlign;
internal static class ManholeAlignFixture
{
 private static IEnumerable<Control> Children(Control c){foreach(Control child in c.Controls){yield return child;foreach(var nested in Children(child))yield return nested;}}
 private sealed class Service:IManholeAlignService
 {
  public readonly ManholeCatalog Catalog=new ManholeCatalog();public int Reviews,Applies;
  public Service(){Catalog.Surfaces.Add(new ManholeSurfaceOption{Id=new ObjectId{Value=2},Name="Finished grading — road and landscape"});Catalog.Structures.AddRange(new[]{new ManholeOption{Id=new ObjectId{Value=11},Name="MH-001",Network="Storm main",Family="Circular manhole"},new ManholeOption{Id=new ObjectId{Value=12},Name="MH-002",Network="Storm main",Family="Circular manhole"},new ManholeOption{Id=new ObjectId{Value=13},Name="Reference MH",Network="Referenced network",Restriction="Reference/read-only"}});}
  public ManholeCatalog Inspect()=>Catalog;
  public ManholePreview Preview(ObjectId surface,IList<ObjectId> ids,double tolerance,Action<string,int,int,TimeSpan> progress)
  {
   var preview=new ManholePreview{SurfaceId=surface,SurfaceName=Catalog.Surfaces[0].Name,Tolerance=tolerance};
   foreach(var id in ids){var item=Catalog.Structures.Single(s=>s.Id.Value==id.Value);var snapshot=new ManholeSnapshot{Id=id,Name=item.Name,Network=item.Network,X=id.Value,Y=0,Rim=id.Value==11?10:12,Sump=5,MinimumRim=8,AutomaticRim=true,SumpByDepth=true};preview.Rows.Add(ManholeAlignPlanner.Plan(snapshot,11,tolerance));}
   progress("Fixture surface sampling",ids.Count,ids.Count,TimeSpan.FromSeconds(2));return preview;
  }
  public ManholeAlignResult Apply(ManholePreview preview,bool accept,Action<string,int,int,TimeSpan> progress){Applies++;throw new Exception("UI fixture must not apply a native change");}
  public void ReviewInDrawing(ManholePreview preview,double height,IntPtr handle){Reviews++;}
 }
 public static void Verify(string folder)
 {
  var service=new Service();using(var form=new CivilPro.Commands.ManholeAlignDialog(service,service.Catalog))
  {
   form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);form.Show();form.PerformLayout();form.Update();
   var controls=Children(form).ToList();var list=controls.OfType<CheckedListBox>().Single();var grid=controls.OfType<DataGridView>().Single();var apply=controls.OfType<Button>().Single(b=>b.Name=="ApplyLevels");var review=controls.OfType<Button>().Single(b=>b.Name=="ReviewDrawing");var confirm=controls.OfType<CheckBox>().Single(c=>c.Name=="ConfirmRimControls");
   if(apply.Enabled||review.Enabled)throw new Exception("Manhole actions enabled before preview");
   list.SetItemChecked(2,true);if(list.GetItemChecked(2))throw new Exception("Reference manhole was selectable");
   controls.OfType<Button>().Single(b=>b.Text=="Check eligible").PerformClick();if(list.CheckedItems.Count!=2)throw new Exception("Eligible manhole selection failed");
   form.BuildPreview();if(grid.Rows.Count!=2||!review.Enabled||apply.Enabled)throw new Exception("Manhole preview/confirmation safety failed");
   if(grid.Columns.Cast<DataGridViewColumn>().Any(c=>c.Name!="Selected"&&!c.ReadOnly))throw new Exception("Manhole level fields must be read-only");
   var summary=controls.OfType<TextBox>().Single(t=>t.Name=="ManholeSummary");if(!summary.Text.Contains("MH-001")||!summary.Text.Contains("MH-002")||!summary.Text.Contains("Raise 1"))throw new Exception("Manhole numbers/count summary missing");
   confirm.Checked=true;if(!apply.Enabled)throw new Exception("Reviewed manhole changes cannot proceed");
   grid.Rows[0].Cells["Selected"].Value=false;grid.EndEdit();if(confirm.Checked||apply.Enabled)throw new Exception("Checked change edit did not invalidate confirmation");
   review.PerformClick();if(service.Reviews!=1||service.Applies!=0)throw new Exception("Preview review must not apply changes");
   controls.OfType<NumericUpDown>().Single(n=>n.Name=="LevelTolerance").Value=0.002M;if(grid.Rows.Count!=0||review.Enabled||apply.Enabled)throw new Exception("Tolerance change did not invalidate preview");
   form.BuildPreview();
   foreach(var size in new[]{form.Size,form.MinimumSize})
   {
    form.Size=size;form.PerformLayout();form.Update();AllToolsFixture.VerifyTheme(form);
    foreach(var b in controls.OfType<Button>().Where(b=>b.Visible)){var rect=new Rectangle(form.PointToClient(b.PointToScreen(Point.Empty)),b.Size);if(!form.ClientRectangle.Contains(rect))throw new Exception("Manhole action clipped: "+b.Text);}
    var bar=controls.OfType<ProgressBar>().Single();if(bar.Width<200||bar.Height<12)throw new Exception("Manhole progress clipped");
    using(var bitmap=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,form.Size));bitmap.Save(Path.Combine(folder,"Manhole-Align-"+form.Width+".png"));}
   }
   Console.WriteLine("Manhole Align UI: preview/summary tabs, actual number list, reference guard, checked-row review invalidation, drawing-review dispatch, progress, minimum-size rendering and read-only level cells passed. No native rim/graphics operations.");
  }
 }
}
