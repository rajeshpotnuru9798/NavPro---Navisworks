using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CivilPro.Export
{
    public static class PdfDsdOptionsEditor
    {
        // Autodesk Publisher does not expose these options as DsdData properties.
        // Modify ONLY the job's own DSD, following Autodesk's developer guidance.
        // Preserve native encoding/BOM and all other DSD sections and file paths.
        public static void Apply(string path, DrawingExportOptions options)
        {
            string text; Encoding encoding;
            using (var reader = new StreamReader(path, Encoding.Default, true))
            { text = reader.ReadToEnd(); encoding = reader.CurrentEncoding; }
            text = Update(text, "PdfOptions", new Dictionary<string, string> {
                {"IncludeHyperlinks", Flag(options.Hyperlinks)}, {"CreateBookmarks", Flag(options.Bookmarks)},
                {"CaptureFontsInDrawing", Flag(options.CaptureFonts)}, {"ConvertTextToGeometry", Flag(options.TextAsGeometry)},
                {"VectorResolution", options.VectorDpi.ToString()}, {"RasterResolution", options.RasterDpi.ToString()} });
            text = Update(text, "SheetSet Properties", new Dictionary<string, string> {
                {"IncludeLayer", Flag(options.IncludeLayers)}, {"LineMerge", Flag(options.MergeLines)}, {"PromptForDwfName", "FALSE"} });
            File.WriteAllText(path, text, encoding);
        }
        private static string Flag(bool value) => value ? "TRUE" : "FALSE";
        public static string Update(string text, string section, IDictionary<string, string> values)
        {
            var lines = new List<string>(text.Replace("\r\n", "\n").Split('\n'));
            int start = lines.FindIndex(s => string.Equals(s.Trim(), "[" + section + "]", StringComparison.OrdinalIgnoreCase));
            if (start < 0) { lines.Add("[" + section + "]"); start = lines.Count - 1; }
            int end = start + 1;
            while (end < lines.Count && !lines[end].TrimStart().StartsWith("[")) end++;
            var pending = new Dictionary<string, string>(values, StringComparer.OrdinalIgnoreCase);
            for (int i = end - 1; i > start; i--)
            {
                int equal = lines[i].IndexOf('=');
                if (equal < 0) continue;
                string key = lines[i].Substring(0, equal).Trim();
                if (pending.ContainsKey(key)) { lines.RemoveAt(i); end--; }
            }
            foreach (var pair in values) lines.Insert(end++, pair.Key + "=" + pair.Value);
            return string.Join("\r\n", lines);
        }
    }
}
