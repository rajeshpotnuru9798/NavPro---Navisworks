using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CivilPro.Export;

internal static class Program
{
    private static int checks;
    private static void Check(bool condition, string label)
    { if (!condition) throw new Exception("FAIL: " + label); checks++; Console.WriteLine("PASS: " + label); }
    private static void Throws<T>(Action action, string label) where T : Exception
    { try { action(); } catch (T) { Check(true, label); return; } throw new Exception("FAIL: " + label); }
    private static int Main()
    {
        string folder = Path.Combine(Path.GetTempPath(), "CivilPro-export-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            Check(ExportPathPolicy.SafeName("A/B:C*D?E") == "A_B_C_D_E", "Windows filename characters sanitized");
            Check(ExportPathPolicy.SafeName("CON.txt") == "_CON.txt", "Reserved device filename protected");
            Check(ExportPathPolicy.SafeName("... ") == "Export", "Blank / dot filename fallback");
            Check(ExportPathPolicy.SafeName(new string('a', 500)).Length == 110, "Filename length bounded");
            string source = Path.Combine(folder, "Source.dwg"); File.WriteAllText(source, "original source");
            foreach (ExportCollision rule in Enum.GetValues(typeof(ExportCollision)))
                Throws<IOException>(() => new ExportPathPolicy(folder, new[] { source }, rule).Reserve("Source", ".dwg"), "Source overwrite blocked: " + rule);
            var keep = new ExportPathPolicy(folder, new[] { source }, ExportCollision.KeepBoth);
            string first = keep.Reserve("A", ".dwg"), second = keep.Reserve("A", ".dwg");
            Check(first != second && second.EndsWith("A (2).dwg"), "Within-batch filename collision numbered");
            string staged = ExportPathPolicy.StagingPath(first); File.WriteAllText(staged, "export"); keep.Commit(staged, first);
            Check(File.ReadAllText(first) == "export" && !File.Exists(staged), "Staged export promoted");
            Check(keep.Reserve("A", ".dwg").EndsWith("A (3).dwg"), "Existing and reserved filenames both considered");
            var skip = new ExportPathPolicy(folder, new string[0], ExportCollision.Skip);
            Check(skip.Reserve("A", ".dwg") == null, "Skip retains existing file");
            var replace = new ExportPathPolicy(folder, new[] { source }, ExportCollision.ReplaceWithBackup);
            string destination = replace.Reserve("A", ".dwg"), replacement = ExportPathPolicy.StagingPath(destination);
            File.WriteAllText(replacement, "replacement"); replace.Commit(replacement, destination);
            Check(File.ReadAllText(destination) == "replacement", "Replace writes completed file");
            Check(Directory.GetFiles(Path.Combine(folder, ".CivilProBackups")).Any(p => File.ReadAllText(p) == "export"), "Previous output recoverable in backup");
            Check(File.ReadAllText(source) == "original source", "Original source remains unchanged");
            string empty = ExportPathPolicy.StagingPath(second); File.WriteAllText(empty, "");
            Throws<IOException>(() => keep.Commit(empty, second), "Empty output rejected");
            Throws<IOException>(() => keep.Commit(replacement, source), "Commit cannot target source file");
            string racing = keep.Reserve("Race", ".pdf"), racingStage = ExportPathPolicy.StagingPath(racing);
            File.WriteAllText(racingStage, "new"); File.WriteAllText(racing, "other process");
            Throws<IOException>(() => keep.Commit(racingStage, racing), "KeepBoth does not overwrite a late-arriving file");
            Check(Path.GetDirectoryName(keep.Reserve("../../outside", ".pdf")) == folder, "Path traversal reduced to filename");
            Throws<ArgumentException>(() => keep.Reserve("a", ".exe"), "Only approved file extensions accepted");
            var options = new DrawingExportOptions { OutputFolder = folder };
            Check(options.DwgMode == DwgOutputMode.PlainAutoCadLayouts, "Plain AutoCAD is default DWG mode");
            options.Validate(); Check(true, "Default options valid");
            options.RasterDpi = 2000; options.VectorDpi = 1200;
            Throws<ArgumentException>(() => options.Validate(), "Raster DPI must not exceed vector DPI");
            options.RasterDpi = 400; options.ExportDwg = options.ExportPdf = false;
            Throws<ArgumentException>(() => options.Validate(), "At least one export format required");
            options.ExportPdf = true; options.PageSetupFile = source;
            Throws<ArgumentException>(() => options.Validate(), "Incomplete page-setup override rejected");
            options.PageSetupFile = "";
            string ini = "[DWF6Sheet:α]\r\nDWG=C:\\Source\\α.dwg\r\nLayout=Sheet 1\r\n[PdfOptions]\r\nIncludeHyperlinks=FALSE\r\nincludehyperlinks=FALSE\r\nUnknown=retain\r\n[SheetSet Properties]\r\nDst=C:\\Exports\\α.pdf\r\n";
            string dsd = Path.Combine(folder, "test.dsd"); File.WriteAllText(dsd, ini, new UTF8Encoding(true));
            PdfDsdOptionsEditor.Apply(dsd, options); PdfDsdOptionsEditor.Apply(dsd, options);
            string edited = File.ReadAllText(dsd);
            Check(edited.Contains("DWG=C:\\Source\\α.dwg") && edited.Contains("Dst=C:\\Exports\\α.pdf"), "DSD source / destination / Unicode retained");
            Check(edited.Contains("Unknown=retain"), "Unrecognized DSD keys retained");
            Check(edited.Split('\n').Count(s => s.Trim().StartsWith("IncludeHyperlinks=", StringComparison.OrdinalIgnoreCase)) == 1, "Duplicate PDF keys eliminated; repeated edits idempotent");
            Check(edited.Contains("VectorResolution=1200") && edited.Contains("RasterResolution=400"), "PDF resolutions written");
            Check(edited.Contains("IncludeLayer=TRUE") && edited.Contains("PromptForDwfName=FALSE"), "Layer and destination prompt options written");
            var bytes = File.ReadAllBytes(dsd); Check(bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, "UTF-8 BOM preserved");
            string missing = PdfDsdOptionsEditor.Update("[Other]\nX=1\n", "PdfOptions", new Dictionary<string, string> { { "VectorResolution", "600" } });
            Check(missing.Contains("[PdfOptions]\r\nVectorResolution=600"), "Missing PDF section added");
            Console.WriteLine("All " + checks + " checks passed. Autodesk in-host export is NOT exercised by these tests."); return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        finally
        {
            if (Path.GetFileName(folder).StartsWith("CivilPro-export-tests-", StringComparison.Ordinal) &&
                Path.GetDirectoryName(folder).Equals(Path.GetTempPath().TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) Directory.Delete(folder, true);
        }
    }
}
