using System;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Colors;

namespace CivilPro.PlotStyles
{
    public static class LayerPlotInspectionService
    {
        // Capture plain managed data on the command/UI thread. No SDK objects leave this method.
        public static CtbLayerCatalog Inspect(Document document)
        {
            if (document == null) throw new InvalidOperationException("Open a drawing before running CTB Creator.");
            var result = new CtbLayerCatalog { DrawingName = document.Name };
            using (document.LockDocument())
            using (var transaction = document.Database.TransactionManager.StartOpenCloseTransaction())
            {
                result.UsesCtb = document.Database.PlotStyleMode;
                var table = (LayerTable)transaction.GetObject(document.Database.LayerTableId, OpenMode.ForRead);
                foreach (ObjectId id in table)
                {
                    if (id.IsNull || !id.IsValid || id.IsErased) continue;
                    var layer = (LayerTableRecord)transaction.GetObject(id, OpenMode.ForRead);
                    var color = layer.Color;
                    var linetype = (LinetypeTableRecord)transaction.GetObject(layer.LinetypeObjectId, OpenMode.ForRead);
                    result.Layers.Add(new LayerPlotInfo { Name = layer.Name, Aci = color.ColorMethod == ColorMethod.ByAci && color.ColorIndex >= 1 && color.ColorIndex <= 255 ? (int?)color.ColorIndex : null,
                        Rgb = (color.Red << 16) | (color.Green << 8) | color.Blue, LineweightHundredths = (int)layer.LineWeight, Linetype = linetype.Name,
                        Plottable = layer.IsPlottable, Off = layer.IsOff, Frozen = layer.IsFrozen, Xref = layer.IsDependent });
                }
                for (short aci = 1; aci <= 255; aci++)
                {
                    using (var color = Color.FromColorIndex(ColorMethod.ByAci, aci)) result.Palette[aci] = (color.Red << 16) | (color.Green << 8) | color.Blue;
                }
                // Read-only transaction: no layer/layout writes, no drawing save.
            }
            return result;
        }
    }
}
