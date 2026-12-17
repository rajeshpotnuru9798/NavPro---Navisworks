using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.PlottingServices;
using CadApplication = Autodesk.AutoCAD.ApplicationServices.Application;

namespace CivilPro.Export
{
    /// <summary>
    /// Read-only checks for the current export queue. Autodesk database work is
    /// performed one drawing per host idle turn, never on a worker thread.
    /// </summary>
    public sealed class ExportPreflightService
    {
        private readonly Queue<ExportDrawingItem> queue = new Queue<ExportDrawingItem>();
        private readonly DrawingExportResult result = new DrawingExportResult();
        private readonly Stopwatch watch = new Stopwatch();
        private Document origin;
        private DrawingExportOptions options;
        private ExportPathPolicy outputPaths;
        private bool running, inJob, cancel;
        private int completed, total;

        public event Action<ExportProgress> Progress;
        public event Action<ExportRecord> Record;
        public event Action<DrawingExportResult> Finished;

        public void Start(Document document, IList<ExportDrawingItem> drawings, DrawingExportOptions settings)
        {
            if (running) throw new InvalidOperationException("A preflight is already running.");
            if (document == null) throw new ArgumentNullException(nameof(document));
            if (drawings == null || drawings.Count == 0) throw new ArgumentException("Add at least one drawing to the queue.");
            settings.Validate();
            if (!drawings.Any(d => d.Layouts.Any(l => l.Selected))) throw new ArgumentException("Select at least one layout.");

            origin = document;
            options = settings;
            foreach (var drawing in drawings.Where(d => d.Layouts.Any(l => l.Selected))) queue.Enqueue(drawing);
            total = queue.Count;
            outputPaths = new ExportPathPolicy(options.OutputFolder,
                drawings.Select(d => d.SourcePath).Concat(new[] { document.Name }), options.Collision);
            PlanOutputs(drawings);
            CheckGlobalSettings();
            running = true;
            watch.Start();
            ReportProgress("Preflight queued — source drawings will not be saved", false);
            CadApplication.Idle += OnIdle;
        }

        public void RequestCancel()
        {
            cancel = true;
            ReportProgress("Preflight cancellation requested — finishing the current drawing check", true);
        }

        private void OnIdle(object sender, EventArgs args)
        {
            if (!running || inJob) return;
            var active = CadApplication.DocumentManager.MdiActiveDocument;
            if (active != null && !string.IsNullOrEmpty(active.CommandInProgress)) return;
            if (cancel || queue.Count == 0) { Finish(); return; }

            inJob = true;
            var drawing = queue.Dequeue();
            ReportProgress("Inspecting " + drawing.DisplayName, true);
            try { InspectDrawing(drawing); }
            catch (Exception ex) { Add(drawing.SourcePath, "Drawing", "", "Failed", "Could not inspect drawing: " + ex.Message); }
            finally
            {
                completed++;
                inJob = false;
                ReportProgress(cancel ? "Cancellation pending" : "Preflight ready for next drawing", false);
            }
        }

        private void InspectDrawing(ExportDrawingItem drawing)
        {
            if (!drawing.FromActiveDrawing && (!File.Exists(drawing.SourcePath) ||
                !string.Equals(Path.GetExtension(drawing.SourcePath), ".dwg", StringComparison.OrdinalIgnoreCase)))
            {
                Add(drawing.SourcePath, "Drawing", "", "Failed", "Source DWG is missing or has an invalid extension.");
                return;
            }

            if (drawing.FromActiveDrawing)
            {
                using (origin.LockDocument()) InspectDatabase(origin.Database, drawing);
            }
            else
            {
                using (var database = ReadDrawing(drawing.SourcePath)) InspectDatabase(database, drawing);
            }
        }

        private void InspectDatabase(Database database, ExportDrawingItem drawing)
        {
            var selected = drawing.Layouts.Where(l => l.Selected).ToList();
            var available = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var transaction = database.TransactionManager.StartTransaction())
            {
                var layouts = (DBDictionary)transaction.GetObject(database.LayoutDictionaryId, OpenMode.ForRead);
                foreach (DBDictionaryEntry entry in layouts)
                {
                    var layout = (Layout)transaction.GetObject(entry.Value, OpenMode.ForRead);
                    available.Add(layout.LayoutName);
                }
                foreach (var item in selected)
                {
                    if (!available.Contains(item.Name))
                        Add(drawing.SourcePath, item.Name, "", "Failed", "Selected layout no longer exists in the drawing.");
                    else if (item.IsModel && options.ExportDwg && options.DwgMode == DwgOutputMode.PlainAutoCadLayouts)
                        Add(drawing.SourcePath, item.Name, "", "Warning", "Plain layout DWG export is paper-space only; this Model layout will be skipped for DWG output.");
                    else
                        Add(drawing.SourcePath, item.Name, "", "Ready", "Selected layout exists.");
                }
                transaction.Commit();
            }

            int references = 0;
            using (var transaction = database.TransactionManager.StartTransaction())
            {
                var table = (BlockTable)transaction.GetObject(database.BlockTableId, OpenMode.ForRead);
                foreach (ObjectId id in table)
                {
                    var block = (BlockTableRecord)transaction.GetObject(id, OpenMode.ForRead);
                    if (!block.IsFromExternalReference || block.IsDependent) continue;
                    references++;
                    string path = block.PathName;
                    string resolved = path;
                    if (!string.IsNullOrWhiteSpace(path) && !Path.IsPathRooted(path))
                        resolved = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(drawing.SourcePath) ?? "", path));
                    bool fileMissing = !string.IsNullOrWhiteSpace(resolved) && !File.Exists(resolved);
                    if (block.XrefStatus != XrefStatus.Resolved || fileMissing)
                    {
                        string status = block.XrefStatus.ToString();
                        if (fileMissing) status += "; referenced file not found at " + resolved;
                        Add(drawing.SourcePath, "XREF", "", "Warning", block.Name + " (" + status + "). Check this dependency before issuing output.");
                    }
                }
                transaction.Commit();
            }

            if (references == 0)
                Add(drawing.SourcePath, "XREFs", "", "Ready", "No direct DWG XREFs were found.");
            Add(drawing.SourcePath, "Civil data references", "", "Information",
                "Generic DWG preflight does not fully validate Civil 3D data-shortcut source projects or every nested reference path.");
        }

        private void CheckGlobalSettings()
        {
            try
            {
                if (options.ExportPdf)
                {
                    var devices = PlotSettingsValidator.Current.GetPlotDeviceList().Cast<string>().ToArray();
                    if (!devices.Contains(options.PdfDevice, StringComparer.OrdinalIgnoreCase))
                        Add("", "PDF settings", "", "Failed", "Selected PDF plotter is not installed: " + options.PdfDevice);
                    else Add("", "PDF settings", "", "Ready", "PDF plotter is installed: " + options.PdfDevice);

                    if (!string.IsNullOrWhiteSpace(options.Media))
                    {
                        var media = DwgPdfExportService.MediaNames(options.PdfDevice);
                        if (!media.Contains(options.Media, StringComparer.OrdinalIgnoreCase))
                            Add("", "PDF settings", "", "Failed", "Selected canonical paper size is unavailable on the chosen plotter: " + options.Media);
                    }
                    if (!string.IsNullOrWhiteSpace(options.PlotStyle))
                    {
                        var styles = DwgPdfExportService.PlotStyles();
                        if (!styles.Contains(options.PlotStyle, StringComparer.OrdinalIgnoreCase))
                            Add("", "PDF settings", "", "Failed", "Selected CTB/STB plot style is not installed: " + options.PlotStyle);
                    }
                    if (!string.IsNullOrWhiteSpace(options.PageSetupFile))
                    {
                        if (!File.Exists(options.PageSetupFile))
                            Add("", "Page setup", "", "Failed", "Page-setup source drawing is missing: " + options.PageSetupFile);
                        else if (!DwgPdfExportService.PageSetups(options.PageSetupFile).Contains(options.PageSetupName, StringComparer.OrdinalIgnoreCase))
                            Add("", "Page setup", "", "Failed", "Named page setup was not found: " + options.PageSetupName);
                        else Add("", "Page setup", "", "Ready", "Named page setup exists: " + options.PageSetupName);
                    }
                }
            }
            catch (Exception ex) { Add("", "Export settings", "", "Failed", ex.Message); }

            if (!Directory.Exists(options.OutputFolder))
            {
                string parent = Path.GetDirectoryName(Path.GetFullPath(options.OutputFolder));
                Add("", "Output folder", options.OutputFolder, Directory.Exists(parent) ? "Ready" : "Failed",
                    Directory.Exists(parent) ? "Folder will be created when the report or export is written." : "Output folder and its parent do not exist.");
            }
            else Add("", "Output folder", options.OutputFolder, "Ready", "Output folder exists.");

            Add("", "Existing outputs", "", "Information",
                options.Collision == ExportCollision.Skip
                    ? "Skip existing retains every existing output; it does not compare source freshness or export settings."
                    : options.Collision == ExportCollision.ReplaceWithBackup
                        ? "Existing outputs will be replaced only after a staged export succeeds; prior files are backed up."
                        : "Existing outputs receive a numbered filename; source drawings are protected from overwrite.");
        }

        private void PlanOutputs(IEnumerable<ExportDrawingItem> drawings)
        {
            foreach (var drawing in drawings.Where(d => d.Layouts.Any(l => l.Selected)))
            {
                if (options.ExportDwg)
                {
                    if (options.DwgMode == DwgOutputMode.EditableCivilDrawing)
                        Plan(drawing.SourcePath, "Selected layouts", options.Prefix + drawing.DisplayName + "-editable" + options.Suffix, ".dwg");
                    else
                        foreach (var layout in drawing.Layouts.Where(l => l.Selected && !l.IsModel))
                            Plan(drawing.SourcePath, layout.Name, options.Prefix + drawing.DisplayName + "-" + layout.Name + options.Suffix, ".dwg");
                }
            }

            var selectedSheets = drawings.SelectMany(d => d.Layouts.Where(l => l.Selected)
                .Select(l => new { Drawing = d, Layout = l })).ToList();
            if (!options.ExportPdf || selectedSheets.Count == 0) return;
            if (options.PdfMode == PdfOutputMode.PerLayout)
                foreach (var sheet in selectedSheets)
                    Plan(sheet.Drawing.SourcePath, sheet.Layout.Name, options.Prefix + sheet.Drawing.DisplayName + "-" + sheet.Layout.Name + options.Suffix, ".pdf");
            else if (options.PdfMode == PdfOutputMode.PerDrawing)
                foreach (var group in selectedSheets.GroupBy(s => s.Drawing))
                    Plan(group.Key.SourcePath, "PDF", options.Prefix + group.Key.DisplayName + options.Suffix, ".pdf");
            else Plan("Combined queue", "PDF", options.Prefix + "Combined-layouts" + options.Suffix, ".pdf");
        }

        private void Plan(string source, string sheet, string name, string extension)
        {
            try
            {
                string destination = outputPaths.Reserve(name, extension);
                Add(source, sheet, destination ?? Path.Combine(options.OutputFolder, ExportPathPolicy.SafeName(name) + extension),
                    destination == null ? "Warning" : "Ready",
                    destination == null ? "An output already exists and the Skip existing policy will retain it without checking freshness." : "Output destination reserved successfully.");
            }
            catch (Exception ex) { Add(source, sheet, "", "Failed", "Unsafe or invalid output destination: " + ex.Message); }
        }

        private static Database ReadDrawing(string path)
        {
            var database = new Database(false, true);
            try
            {
                database.ReadDwgFile(path, FileOpenMode.OpenForReadAndAllShare, true, null);
                database.CloseInput(true);
                return database;
            }
            catch { database.Dispose(); throw; }
        }

        private void Add(string source, string sheet, string output, string status, string message)
        {
            var row = new ExportRecord { Source = source ?? "", Sheet = sheet ?? "", Output = output ?? "", Status = status, Message = message };
            result.Records.Add(row);
            Record?.Invoke(row);
        }

        private void ReportProgress(string stage, bool atomic)
        {
            Progress?.Invoke(new ExportProgress { Stage = stage, Completed = completed, Total = total, AtomicOperation = atomic, Elapsed = watch.Elapsed });
            try { origin.Editor.WriteMessage("\n[CivilPro] {0} ({1}/{2} drawings), elapsed {3:g}.\n", stage, completed, total, watch.Elapsed); } catch { }
        }

        private void Finish()
        {
            running = false;
            CadApplication.Idle -= OnIdle;
            watch.Stop();
            result.Elapsed = watch.Elapsed;
            result.Cancelled = cancel;
            ReportProgress(cancel ? "Preflight cancelled — source drawings unchanged" : "Preflight complete — source drawings unchanged", false);
            Finished?.Invoke(result);
        }
    }
}
