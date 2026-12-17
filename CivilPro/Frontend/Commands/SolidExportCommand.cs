using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.Civil.DatabaseServices;
using Autodesk.Civil.ApplicationServices;
using System;
namespace CivilPro.Commands
{
    public sealed class SolidExportCommand
    {
        [CommandMethod("CIVILPRO_SOLIDEXPORT", CommandFlags.Modal)]
        public void SolidExport()
        {
            var doc = Application.DocumentManager.MdiActiveDocument; var ed = doc.Editor;
            try
            {
                var surfaces = new System.Collections.Generic.List<TinSurfaceOption>(); using (var tr = doc.Database.TransactionManager.StartTransaction()) { var cdoc = CivilDocument.GetCivilDocument(doc.Database); foreach (Autodesk.AutoCAD.DatabaseServices.ObjectId id in cdoc.GetSurfaceIds()) { var s = tr.GetObject(id, OpenMode.ForRead) as TinSurface; if (s != null) surfaces.Add(new TinSurfaceOption { Id = id, Name = s.Name }); } tr.Commit(); }
                if (surfaces.Count == 0) { ed.WriteMessage("\n[CivilPro] No TIN surfaces found.\n"); return; }
                using (var options = new SolidExportDialog(surfaces))
                {
                    if (options.ShowDialog(new WindowWrapper(Application.MainWindow.Handle)) != System.Windows.Forms.DialogResult.OK) { ed.WriteMessage("\n[CivilPro] Solid Export cancelled.\n"); return; }
                    using (doc.LockDocument()) using (var tr = doc.Database.TransactionManager.StartTransaction())
                    {
                        // Source and lower/reference surfaces are distinct UI selections.
                        var surface = (TinSurface)tr.GetObject(options.SelectedSurfaceId, OpenMode.ForRead); Autodesk.AutoCAD.DatabaseServices.ObjectIdCollection solids; var output = options.OutputFile;
                        if (options.NewDrawing && !string.IsNullOrEmpty(doc.Database.Filename) && string.Equals(System.IO.Path.GetFullPath(output), System.IO.Path.GetFullPath(doc.Database.Filename), StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Choose a different output file; the active source drawing must not be overwritten.");
                        ed.WriteMessage("\n[CivilPro] Creating solids from TIN surface '{0}'...\n", surface.Name);
                        if (options.AtSurface) solids = options.NewDrawing ? surface.CreateSolidsAtSurfaceToFile(options.BottomSurfaceId, "0", 7, ref output) : surface.CreateSolidsAtSurface(options.BottomSurfaceId, "0", 7);
                        else if (options.UseDepth) solids = options.NewDrawing ? surface.CreateSolidsAtDepthToFile(options.Value, "0", 7, ref output) : surface.CreateSolidsAtDepth(options.Value, "0", 7);
                        else solids = options.NewDrawing ? surface.CreateSolidsAtFixedElevationToFile(options.Value, "0", 7, ref output) : surface.CreateSolidsAtFixedElevation(options.Value, "0", 7);
                        tr.Commit(); ed.WriteMessage("\n[CivilPro] Solid Export completed. Created {0} solid object(s). Output: {1}\n", solids.Count, options.NewDrawing ? output : "current drawing");
                    }
                }
                return;
            }
            catch (System.Exception ex) { ed.WriteMessage("\n[CivilPro] Solid Export failed: {0}\n", ex.Message); }
        }
    }
}
