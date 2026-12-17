using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CivilPro.PlotStyles
{
    public sealed class LayerPlotInfo
    {
        public string Name { get; set; }
        public int? Aci { get; set; }
        public int Rgb { get; set; }
        public int LineweightHundredths { get; set; }
        public string Linetype { get; set; }
        public bool Plottable { get; set; }
        public bool Off { get; set; }
        public bool Frozen { get; set; }
        public bool Xref { get; set; }
    }
    public sealed class CtbLayerCatalog
    {
        public string DrawingName { get; set; }
        public bool UsesCtb { get; set; }
        public List<LayerPlotInfo> Layers { get; } = new List<LayerPlotInfo>();
        public int[] Palette { get; set; } = new int[256];
    }
    public enum CtbOutputColor { Object, Black, Grayscale }
    public sealed class CtbStyle
    {
        public int Aci { get; set; }
        public CtbOutputColor OutputColor { get; set; }
        public int? LineweightHundredths { get; set; }
        public int Screening { get; set; } = 100;
        public bool Dithering { get; set; } = true;
    }
    public sealed class CtbPreviewRow
    {
        public int Aci { get; set; }
        public int Rgb { get; set; }
        public string Layers { get; set; }
        public int LayerCount { get; set; }
        public string SourceLineweights { get; set; }
        public string OutputColor { get; set; }
        public string Lineweight { get; set; }
        public int Screening { get; set; }
        public bool Dithering { get; set; }
        public string Note { get; set; }
    }
    public sealed class CtbPlan
    {
        public List<CtbPreviewRow> Rows { get; } = new List<CtbPreviewRow>();
        public List<string> Warnings { get; } = new List<string>();
    }
    public static class CtbStandardRules
    {
        public const string ObjectWeight = "Use object";
        public static readonly int[] ValidWeights = { 0,5,9,13,15,18,20,25,30,35,40,50,53,60,70,80,90,100,106,120,140,158,200,211 };
        public static readonly string[] WeightChoices = new[] { ObjectWeight }.Concat(ValidWeights.Select(WeightText)).ToArray();
        public static string WeightText(int value) => (value / 100.0).ToString("0.00", CultureInfo.InvariantCulture) + " mm";
        public static int? ParseWeight(string value)
        {
            if (value == ObjectWeight) return null;
            int i = Array.IndexOf(WeightChoices, value);
            if (i < 1) throw new ArgumentException("Select Use object or a supported lineweight in mm.");
            return ValidWeights[i - 1];
        }
        public static CtbStyle ToStyle(CtbPreviewRow row)
        {
            if (!Enum.TryParse(row.OutputColor, out CtbOutputColor color) || !Enum.IsDefined(typeof(CtbOutputColor), color))
                throw new ArgumentException("Select Object, Black or Grayscale for each output colour.");
            var style = new CtbStyle { Aci = row.Aci, OutputColor = color, LineweightHundredths = ParseWeight(row.Lineweight), Screening = row.Screening, Dithering = row.Dithering };
            Validate(style); return style;
        }
        public static void Validate(CtbStyle style)
        {
            if (style == null || style.Aci < 1 || style.Aci > 255) throw new ArgumentException("CTB ACI entries must be 1–255.");
            if (!Enum.IsDefined(typeof(CtbOutputColor), style.OutputColor)) throw new ArgumentException("Invalid output colour mode.");
            if (style.Screening < 0 || style.Screening > 100) throw new ArgumentException("Screening must be 0–100 percent.");
            if (style.LineweightHundredths.HasValue && !ValidWeights.Contains(style.LineweightHundredths.Value)) throw new ArgumentException("Unsupported lineweight.");
        }
    }
}
