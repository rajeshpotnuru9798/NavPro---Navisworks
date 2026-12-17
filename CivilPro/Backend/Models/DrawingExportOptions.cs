using System;
using System.Collections.Generic;

namespace CivilPro.Export
{
    public enum DwgOutputMode { PlainAutoCadLayouts, EditableCivilDrawing }
    public enum PdfOutputMode { PerLayout, PerDrawing, Combined }
    public enum ExportCollision { KeepBoth, Skip, ReplaceWithBackup }
    public enum ExportXrefs { KeepLinked, Detach, Bind, BindAndExplode, Insert, InsertAndExplode }

    public sealed class ExportLayoutItem
    {
        public string Name { get; set; }
        public bool IsModel { get; set; }
        public bool Selected { get; set; }
        public int Order { get; set; }
    }
    public sealed class ExportDrawingItem
    {
        public string SourcePath { get; set; }
        public string DisplayName { get; set; }
        public bool FromActiveDrawing { get; set; }
        public List<ExportLayoutItem> Layouts { get; } = new List<ExportLayoutItem>();
    }
    public sealed class DrawingExportOptions
    {
        public string OutputFolder { get; set; }
        public string Prefix { get; set; } = "";
        public string Suffix { get; set; } = "";
        public bool ExportDwg { get; set; } = true;
        public bool ExportPdf { get; set; } = true;
        public DwgOutputMode DwgMode { get; set; } = DwgOutputMode.PlainAutoCadLayouts;
        public PdfOutputMode PdfMode { get; set; } = PdfOutputMode.PerDrawing;
        public ExportCollision Collision { get; set; } = ExportCollision.KeepBoth;
        public ExportXrefs Xrefs { get; set; } = ExportXrefs.KeepLinked;
        public int DwgYear { get; set; } = 2018;
        public string PdfDevice { get; set; } = "DWG To PDF.pc3";
        // Empty strings retain the saved sheet settings. Overrides are applied
        // to disposable copies, never to the source drawings or user's PC3.
        public string Media { get; set; } = "";
        public string PlotStyle { get; set; } = "";
        public string PageSetupFile { get; set; } = "";
        public string PageSetupName { get; set; } = "";
        public int PlotArea { get; set; } // 0 saved, 1 layout, 2 extents
        public int Orientation { get; set; } // 0 saved, 1 portrait, 2 landscape
        public bool FitToPaper { get; set; }
        public bool PlotLineweights { get; set; } = true;
        public int VectorDpi { get; set; } = 1200;
        public int RasterDpi { get; set; } = 400;
        public bool IncludeLayers { get; set; } = true;
        public bool Hyperlinks { get; set; } = true;
        public bool Bookmarks { get; set; } = true;
        public bool CaptureFonts { get; set; } = true;
        public bool TextAsGeometry { get; set; }
        public bool MergeLines { get; set; }

        public void Validate()
        {
            if (!ExportDwg && !ExportPdf) throw new ArgumentException("Select DWG, PDF, or both.");
            if (string.IsNullOrWhiteSpace(OutputFolder)) throw new ArgumentException("Choose an output folder.");
            if (VectorDpi < 150 || VectorDpi > 4800 || RasterDpi < 150 || RasterDpi > VectorDpi)
                throw new ArgumentException("DPI must be 150–4800; raster DPI cannot exceed vector DPI.");
            if (ExportPdf && string.IsNullOrWhiteSpace(PdfDevice)) throw new ArgumentException("Select an installed PDF plotter.");
            if ((PageSetupFile.Length == 0) != (PageSetupName.Length == 0))
                throw new ArgumentException("Select both a page-setup drawing and a named page setup, or leave both empty.");
        }
    }
    public sealed class ExportRecord
    {
        public string Source { get; set; }
        public string Sheet { get; set; }
        public string Output { get; set; }
        public string Status { get; set; }
        public string Message { get; set; }
    }
    public sealed class DrawingExportResult
    {
        public List<ExportRecord> Records { get; } = new List<ExportRecord>();
        public bool Cancelled { get; set; }
        public TimeSpan Elapsed { get; set; }
        public string ReportPath { get; set; }
    }
}
