using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.ExportLayout;
using Autodesk.AutoCAD.PlottingServices;
using Autodesk.AutoCAD.Publishing;
using CadApplication = Autodesk.AutoCAD.ApplicationServices.Application;
using PlotType = Autodesk.AutoCAD.DatabaseServices.PlotType;

namespace CivilPro.Export
{
    public sealed class ExportProgress
    {
        public string Stage { get; set; }
        public int Completed { get; set; }
        public int Total { get; set; }
        public bool AtomicOperation { get; set; }
        public TimeSpan Elapsed { get; set; }
    }

    public sealed class DwgPdfExportService
    {
        private sealed class Snapshot
        {
            public ExportDrawingItem Drawing;
            public string Path;
            public string PdfPath;
            public string Failure;
            public string PdfFailure;
        }
        private sealed class Sheet
        {
            public Snapshot Snapshot;
            public ExportLayoutItem Layout;
        }
        private readonly Queue<Action> jobs = new Queue<Action>();
        private readonly Stopwatch watch = new Stopwatch();
        private readonly DrawingExportResult result = new DrawingExportResult();
        private DrawingExportOptions options;
        private ExportPathPolicy paths;
        private Document origin;
        private string tempFolder;
        private int completed, total;
        private bool cancel, running, inJob;
        public event Action<ExportProgress> Progress;
        public event Action<ExportRecord> Record;
        public event Action<DrawingExportResult> Finished;

        private static Database ReadDrawing(string path)
        {
            var db = new Database(false, true);
            try
            {
                db.ReadDwgFile(path, FileOpenMode.OpenForReadAndAllShare, true, null);
                db.CloseInput(true);
                return db;
            }
            catch { db.Dispose(); throw; }
        }
        public static ExportDrawingItem InspectFile(string path)
        {
            path = System.IO.Path.GetFullPath(path);
            if (!File.Exists(path) || !string.Equals(System.IO.Path.GetExtension(path), ".dwg", StringComparison.OrdinalIgnoreCase))
                throw new IOException("Select an existing DWG drawing.");
            using (var db = ReadDrawing(path)) return Inspect(db, path, false);
        }
        public static ExportDrawingItem InspectActive(Document document)
        {
            using (document.LockDocument()) return Inspect(document.Database, document.Name, true);
        }
        private static ExportDrawingItem Inspect(Database db, string path, bool active)
        {
            var item = new ExportDrawingItem { SourcePath = path, DisplayName = System.IO.Path.GetFileNameWithoutExtension(path), FromActiveDrawing = active };
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var layouts = (DBDictionary)tr.GetObject(db.LayoutDictionaryId, OpenMode.ForRead);
                foreach (DBDictionaryEntry pair in layouts)
                {
                    var layout = (Layout)tr.GetObject(pair.Value, OpenMode.ForRead);
                    item.Layouts.Add(new ExportLayoutItem { Name = layout.LayoutName, IsModel = layout.ModelType, Selected = !layout.ModelType, Order = layout.TabOrder });
                }
            }
            item.Layouts.Sort((a, b) => a.Order.CompareTo(b.Order));
            return item;
        }
        public static string[] PdfDevices()
        {
            return PlotSettingsValidator.Current.GetPlotDeviceList().Cast<string>().Where(s => s.IndexOf("pdf", StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
        }
        public static string[] PlotStyles() => PlotSettingsValidator.Current.GetPlotStyleSheetList().Cast<string>().ToArray();
        public static string[] MediaNames(string device)
        {
            using (var ps = new PlotSettings(false))
            {
                PlotSettingsValidator.Current.SetPlotConfigurationName(ps, device, null);
                PlotSettingsValidator.Current.RefreshLists(ps);
                return PlotSettingsValidator.Current.GetCanonicalMediaNameList(ps).Cast<string>().ToArray();
            }
        }
        public static string[] PageSetups(string file)
        {
            using (var db = ReadDrawing(file))
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var dictionary = (DBDictionary)tr.GetObject(db.PlotSettingsDictionaryId, OpenMode.ForRead);
                return dictionary.Cast<DBDictionaryEntry>().Select(p => p.Key).ToArray();
            }
        }

        public void Start(Document document, IList<ExportDrawingItem> drawings, DrawingExportOptions settings)
        {
            if (running) throw new InvalidOperationException("An export is already running.");
            settings.Validate();
            if (drawings.Count == 0 || !drawings.Any(d => d.Layouts.Any(l => l.Selected))) throw new ArgumentException("Select at least one layout.");
            origin = document; options = settings;
            Directory.CreateDirectory(options.OutputFolder);
            paths = new ExportPathPolicy(options.OutputFolder, drawings.Select(d => d.SourcePath).Concat(new[] { document.Name }), options.Collision);
            tempFolder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "CivilPro-export-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempFolder);
            var snapshots = drawings.Where(d => d.Layouts.Any(l => l.Selected)).Select(d => new Snapshot { Drawing = d }).ToList();
            foreach (var snapshot in snapshots) jobs.Enqueue(() => Prepare(snapshot));
            if (options.ExportDwg)
            {
                foreach (var snapshot in snapshots)
                {
                    if (options.DwgMode == DwgOutputMode.EditableCivilDrawing) jobs.Enqueue(() => ExportEditable(snapshot));
                    else foreach (var layout in snapshot.Drawing.Layouts.Where(l => l.Selected))
                    { var sheet = layout; jobs.Enqueue(() => ExportPlainLayout(snapshot, sheet)); }
                }
            }
            if (options.ExportPdf)
            {
                var sheets = snapshots.SelectMany(s => s.Drawing.Layouts.Where(l => l.Selected).Select(l => new Sheet { Snapshot = s, Layout = l })).ToList();
                if (options.PdfMode == PdfOutputMode.Combined) jobs.Enqueue(() => Publish(sheets, "Combined-layouts"));
                else if (options.PdfMode == PdfOutputMode.PerDrawing)
                    foreach (var group in sheets.GroupBy(s => s.Snapshot)) { var list = group.ToList(); jobs.Enqueue(() => Publish(list, list[0].Snapshot.Drawing.DisplayName)); }
                else foreach (var sheet in sheets) { var s = sheet; jobs.Enqueue(() => Publish(new List<Sheet> { s }, s.Snapshot.Drawing.DisplayName + "-" + s.Layout.Name)); }
            }
            total = jobs.Count; running = true; watch.Start();
            ReportProgress("Queued — cancellation is safe between export operations", false);
            // Idle is the host's UI/application thread. NEVER put Autodesk database
            // operations on Task.Run. One atomic job per idle turn allows repaint
            // and cancellation between jobs without re-entrant DoEvents calls.
            CadApplication.Idle += OnIdle;
        }
        public void RequestCancel() { cancel = true; ReportProgress("Cancellation requested — waiting for the current native operation", true); }
        private void OnIdle(object sender, EventArgs args)
        {
            if (!running || inJob) return;
            var active = CadApplication.DocumentManager.MdiActiveDocument;
            if (active != null && !string.IsNullOrEmpty(active.CommandInProgress)) return;
            if (cancel || jobs.Count == 0) { Finish(); return; }
            inJob = true;
            try { jobs.Dequeue()(); }
            catch (System.Exception ex) { Add("", "", "", "Failed", ex.Message); }
            finally { completed++; inJob = false; ReportProgress(cancel ? "Cancellation pending" : "Preparing next export", false); }
        }
        private void ReportProgress(string stage, bool atomic)
        {
            Progress?.Invoke(new ExportProgress { Stage = stage, Completed = completed, Total = total, AtomicOperation = atomic, Elapsed = watch.Elapsed });
            try { origin.Editor.WriteMessage("\n[CivilPro] {0} ({1}/{2} jobs), elapsed {3:g}.\n", stage, completed, total, watch.Elapsed); } catch { }
        }
        private void Add(string source, string sheet, string output, string status, string message)
        {
            var record = new ExportRecord { Source = source, Sheet = sheet, Output = output, Status = status, Message = message };
            result.Records.Add(record); Record?.Invoke(record);
        }
        private void Prepare(Snapshot snapshot)
        {
            ReportProgress("Loading and inspecting " + snapshot.Drawing.DisplayName, true);
            try
            {
                snapshot.Path = System.IO.Path.Combine(tempFolder, Guid.NewGuid().ToString("N") + ".dwg");
                if (snapshot.Drawing.FromActiveDrawing)
                {
                    using (origin.LockDocument())
                    using (var copy = origin.Database.Wblock())
                    using (var scope = new WorkingDatabaseScope(copy))
                    { NormalizeDependencies(copy, System.IO.Path.GetDirectoryName(origin.Name)); InspectDependencies(copy, snapshot); copy.SaveAs(snapshot.Path, DwgVersion.Current); }
                }
                else
                {
                    using (var copy = ReadDrawing(snapshot.Drawing.SourcePath))
                    using (var scope = new WorkingDatabaseScope(copy))
                    { NormalizeDependencies(copy, System.IO.Path.GetDirectoryName(snapshot.Drawing.SourcePath)); InspectDependencies(copy, snapshot); copy.SaveAs(snapshot.Path, DwgVersion.Current); }
                }
                if (options.ExportPdf)
                {
                    try
                    {
                        snapshot.PdfPath = System.IO.Path.Combine(tempFolder, Guid.NewGuid().ToString("N") + ".dwg");
                        using (var copy = ReadDrawing(snapshot.Path))
                        using (var scope = new WorkingDatabaseScope(copy))
                        {
                            PreparePdfSettings(copy, snapshot.Drawing);
                            copy.SaveAs(snapshot.PdfPath, DwgVersion.Current);
                        }
                    }
                    catch (System.Exception ex) { snapshot.PdfFailure = ex.Message; Add(snapshot.Drawing.SourcePath, "PDF setup", "", "Failed", ex.Message + " DWG export can still proceed."); }
                }
                Add(snapshot.Drawing.SourcePath, "", "", "Prepared", "Disposable snapshot; original DWG is not saved or modified. External Civil data remains dependent on its source project.");
            }
            catch (System.Exception ex) { snapshot.Failure = ex.Message; Add(snapshot.Drawing.SourcePath, "", "", "Failed", "Snapshot preparation: " + ex.Message); }
        }
        private static string AbsoluteDependency(string value, string folder)
        {
            if (string.IsNullOrWhiteSpace(value) || System.IO.Path.IsPathRooted(value)) return value;
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) throw new IOException("Save the active drawing first so relative dependencies can be located.");
            return System.IO.Path.GetFullPath(System.IO.Path.Combine(folder, value));
        }
        private static void NormalizeDependencies(Database db, string sourceFolder)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                foreach (ObjectId id in table)
                {
                    var block = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    // Nested paths belong to their own parent XREF's folder,
                    // not this host folder. Do not rewrite dependent definitions.
                    if (block.IsFromExternalReference && !block.IsDependent)
                    { block.UpgradeOpen(); block.PathName = AbsoluteDependency(block.PathName, sourceFolder); }
                }
                var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
                foreach (DBDictionaryEntry entry in nod)
                {
                    if (!(tr.GetObject(entry.Value, OpenMode.ForRead) is DBDictionary dictionary)) continue;
                    foreach (DBDictionaryEntry definition in dictionary)
                    {
                        if (definition.Key.IndexOf('|') >= 0) continue;
                        var obj = tr.GetObject(definition.Value, OpenMode.ForRead);
                        if (obj is RasterImageDef image)
                        { image.UpgradeOpen(); image.SourceFileName = AbsoluteDependency(image.SourceFileName, sourceFolder); }
                        else if (obj is UnderlayDefinition underlay)
                        { underlay.UpgradeOpen(); underlay.SourceFileName = AbsoluteDependency(underlay.SourceFileName, sourceFolder); }
                    }
                }
                tr.Commit();
            }
        }
        private void InspectDependencies(Database db, Snapshot snapshot)
        {
            db.ResolveXrefs(true, false);
            int references = 0, nested = 0, overlays = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                foreach (ObjectId id in table)
                {
                    var block = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    if (!block.IsFromExternalReference) continue;
                    references++; if (block.IsDependent) nested++; if (block.IsFromOverlayReference) overlays++;
                    if (block.XrefStatus != XrefStatus.Resolved)
                        Add(snapshot.Drawing.SourcePath, "XREF", "", "Warning", block.Name + " (" + (block.IsFromOverlayReference ? "Overlay" : "Attached") + "): " + block.XrefStatus + ". Native output may omit this reference; resolve/reload it for complete output.");
                }
            }
            if (references > 0) Add(snapshot.Drawing.SourcePath, "XREFs", "", "Prepared", references + " reference definitions; " + nested + " nested; " + overlays + " overlays. Nested definitions retain their parent reference's path context.");
        }
        private string Reserve(string stem, string extension) => paths.Reserve(options.Prefix + stem + options.Suffix, extension);
        private bool Ready(Snapshot snapshot, string sheet)
        {
            if (snapshot.Failure == null) return true;
            Add(snapshot.Drawing.SourcePath, sheet, "", "Skipped", "Preparation failed: " + snapshot.Failure); return false;
        }
        private void ExportEditable(Snapshot snapshot)
        {
            if (!Ready(snapshot, "Selected layouts")) return;
            ExportFile(snapshot, "Selected layouts", snapshot.Drawing.DisplayName + "-editable", destination =>
            {
                using (var db = ReadDrawing(snapshot.Path))
                using (var scope = new WorkingDatabaseScope(db))
                {
                    ApplyXrefs(db, snapshot);
                    var keep = new HashSet<string>(snapshot.Drawing.Layouts.Where(l => l.Selected && !l.IsModel).Select(l => l.Name), StringComparer.OrdinalIgnoreCase);
                    var all = Inspect(db, snapshot.Path, false).Layouts.Where(l => !l.IsModel).ToList();
                    // AutoCAD requires at least one paper-space layout. If only
                    // Model was selected, retain the first paper layout and report.
                    if (keep.Count == 0 && all.Count > 0)
                    { keep.Add(all[0].Name); Add(snapshot.Drawing.SourcePath, all[0].Name, "", "Warning", "Model-only editable output retains one required paper-space layout."); }
                    foreach (var layout in all.Where(l => !keep.Contains(l.Name))) LayoutManager.Current.DeleteLayout(layout.Name);
                    db.SaveAs(destination, Version(options.DwgYear));
                }
            });
        }
        private void ExportPlainLayout(Snapshot snapshot, ExportLayoutItem layout)
        {
            if (!Ready(snapshot, layout.Name)) return;
            if (layout.IsModel)
            { Add(snapshot.Drawing.SourcePath, layout.Name, "", "Skipped", "Plain layout export supports paper space only. Use Editable DWG or Autodesk Civil 3D advanced export for Model conversion."); return; }
            ExportFile(snapshot, layout.Name, snapshot.Drawing.DisplayName + "-" + layout.Name, destination =>
            {
                ReportProgress("Exporting plain AutoCAD layout: " + layout.Name, true);
                string scratch = System.IO.Path.Combine(tempFolder, Guid.NewGuid().ToString("N") + ".dwg");
                File.Copy(snapshot.Path, scratch);
                Document opened = null;
                var previous = CadApplication.DocumentManager.MdiActiveDocument;
                try
                {
                    opened = CadApplication.DocumentManager.Open(scratch, false);
                    CadApplication.DocumentManager.MdiActiveDocument = opened;
                    using (opened.LockDocument())
                    using (var scope = new WorkingDatabaseScope(opened.Database))
                    {
                        ApplyXrefs(opened.Database, snapshot);
                        ObjectId id = LayoutManager.Current.GetLayoutId(layout.Name);
                        if (id.IsNull) throw new InvalidOperationException("Layout no longer exists: " + layout.Name);
                        LayoutManager.Current.SetCurrentLayoutId(id);
                        opened.Editor.SwitchToPaperSpace();
                        // Public Autodesk AcExportLayout.Engine, verified against
                        // the installed 2024 assembly. Same limitations as EXPORTLAYOUT:
                        // visible viewport content only; native conversion is atomic.
                        var engine = Engine.Instance();
                        engine.ProgressBarDescription = "CivilPro — exporting " + layout.Name;
                        using (var exported = engine.ExportLayout(id))
                        {
                            if (engine.EngineStatus != Autodesk.AutoCAD.ExportLayout.ErrorStatus.Succeeded || exported == null)
                                throw new InvalidOperationException("Autodesk EXPORTLAYOUT failed: " + engine.EngineStatus);
                            exported.SaveAs(destination, Version(options.DwgYear));
                        }
                    }
                }
                finally
                {
                    // Only a drawing created by this job is ever discarded.
                    if (opened != null) opened.CloseAndDiscard();
                    if (previous != null) CadApplication.DocumentManager.MdiActiveDocument = previous;
                }
            });
        }
        private void ExportFile(Snapshot snapshot, string sheet, string stem, Action<string> write)
        {
            string destination = null, staged = null;
            try
            {
                destination = Reserve(stem, ".dwg");
                if (destination == null) { Add(snapshot.Drawing.SourcePath, sheet, "", "Skipped", "Existing output retained."); return; }
                staged = ExportPathPolicy.StagingPath(destination);
                ReportProgress("Writing DWG: " + sheet, true);
                write(staged);
                // Reopen for structural validation before promoting the file.
                using (var check = ReadDrawing(staged)) { if (check.BlockTableId.IsNull) throw new IOException("Invalid exported database."); }
                paths.Commit(staged, destination);
                Add(snapshot.Drawing.SourcePath, sheet, destination, "Succeeded", options.DwgMode == DwgOutputMode.PlainAutoCadLayouts ? "Plain AutoCAD visible-layout geometry." : "Editable Civil 3D objects, model space and selected layouts retained; external project dependencies may remain.");
            }
            catch (System.Exception ex) { Add(snapshot.Drawing.SourcePath, sheet, destination, "Failed", ex.Message); }
            finally { DeleteOwnedFile(staged); }
        }
        private void ApplyXrefs(Database db, Snapshot snapshot)
        {
            db.ResolveXrefs(true, false);
            var ids = new ObjectIdCollection();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                foreach (ObjectId id in table)
                {
                    var block = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    if (!block.IsFromExternalReference || block.IsDependent) continue;
                    if (block.XrefStatus != XrefStatus.Resolved)
                    {
                        string message = block.Name + ": " + block.XrefStatus;
                        if (options.Xrefs != ExportXrefs.KeepLinked && options.Xrefs != ExportXrefs.Detach) throw new IOException("Cannot bind " + message);
                        Add(snapshot.Drawing.SourcePath, "XREF", "", "Warning", message);
                    }
                    ids.Add(id);
                }
            }
            if (options.Xrefs == ExportXrefs.KeepLinked) return;
            if (options.Xrefs == ExportXrefs.Detach) { foreach (ObjectId id in ids) db.DetachXref(id); return; }
            if (ids.Count == 0) return;
            // false is TRUE Bind (preserves $n$ prefixes); true is Insert.
            bool insert = options.Xrefs == ExportXrefs.Insert || options.Xrefs == ExportXrefs.InsertAndExplode;
            db.BindXrefs(ids, insert);
            if (options.Xrefs != ExportXrefs.BindAndExplode && options.Xrefs != ExportXrefs.InsertAndExplode) return;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in ids)
                {
                    var block = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    foreach (ObjectId referenceId in block.GetBlockReferenceIds(true, false))
                    {
                        var reference = (BlockReference)tr.GetObject(referenceId, OpenMode.ForWrite);
                        reference.ExplodeToOwnerSpace(); reference.Erase();
                    }
                }
                tr.Commit();
            }
        }
        private void PreparePdfSettings(Database db, ExportDrawingItem drawing)
        {
            using (var setupDb = options.PageSetupFile.Length == 0 ? null : ReadDrawing(options.PageSetupFile))
            using (var setupTr = setupDb?.TransactionManager.StartTransaction())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                PlotSettings pageSetup = null;
                if (setupDb != null)
                {
                    var dictionary = (DBDictionary)setupTr.GetObject(setupDb.PlotSettingsDictionaryId, OpenMode.ForRead);
                    if (!dictionary.Contains(options.PageSetupName)) throw new ArgumentException("Named page setup was not found.");
                    pageSetup = (PlotSettings)setupTr.GetObject(dictionary.GetAt(options.PageSetupName), OpenMode.ForRead);
                }
                var layouts = (DBDictionary)tr.GetObject(db.LayoutDictionaryId, OpenMode.ForRead);
                foreach (var sheet in drawing.Layouts.Where(l => l.Selected))
                {
                    var layout = (Layout)tr.GetObject(layouts.GetAt(sheet.Name), OpenMode.ForWrite);
                    using (var ps = new PlotSettings(layout.ModelType))
                    {
                        ps.CopyFrom(layout);
                        if (pageSetup != null)
                        {
                            if (pageSetup.ModelType != layout.ModelType) throw new ArgumentException("Page setup is not compatible with " + sheet.Name + " (Model versus Layout).");
                            ps.CopyFrom(pageSetup);
                        }
                        var validator = PlotSettingsValidator.Current;
                        string media = ps.CanonicalMediaName;
                        var size = ps.PlotPaperSize;
                        var units = ps.PlotPaperUnits;
                        validator.SetPlotConfigurationName(ps, options.PdfDevice, null);
                        validator.RefreshLists(ps);
                        var available = validator.GetCanonicalMediaNameList(ps).Cast<string>().ToList();
                        if (options.Media.Length > 0) validator.SetCanonicalMediaName(ps, options.Media);
                        else if (available.Contains(media)) validator.SetCanonicalMediaName(ps, media);
                        else if (size.X > 0 && size.Y > 0) validator.SetClosestMediaName(ps, size.X, size.Y, units, true);
                        else throw new ArgumentException("No valid saved paper size for " + sheet.Name + ". Select a paper size or page setup.");
                        if (options.PlotStyle.Length > 0) validator.SetCurrentStyleSheet(ps, options.PlotStyle);
                        if (options.PlotArea == 1 && !layout.ModelType) validator.SetPlotType(ps, PlotType.Layout);
                        if (options.PlotArea == 2) validator.SetPlotType(ps, PlotType.Extents);
                        if (options.Orientation > 0) validator.SetPlotRotation(ps, options.Orientation == 2 ? PlotRotation.Degrees090 : PlotRotation.Degrees000);
                        if (options.FitToPaper)
                        {
                            if (ps.PlotType == PlotType.Layout) validator.SetPlotType(ps, PlotType.Extents);
                            validator.SetUseStandardScale(ps, true); validator.SetStdScaleType(ps, StdScaleType.ScaleToFit); validator.SetPlotCentered(ps, true);
                        }
                        ps.PrintLineweights = options.PlotLineweights;
                        layout.CopyFrom(ps);
                    }
                }
                tr.Commit();
            }
        }
        private void Publish(List<Sheet> sheets, string name)
        {
            if (sheets.Any(s => s.Snapshot.Failure != null || s.Snapshot.PdfFailure != null))
            { foreach (var sheet in sheets) Add(sheet.Snapshot.Drawing.SourcePath, sheet.Layout.Name, "", "Skipped", "PDF group is incomplete: one or more drawing snapshots / PDF page setups failed. See earlier errors."); return; }
            string destination = null, staged = null;
            object background = null;
            string previousConfig = null;
            int published = 0; bool nativeCancelled = false;
            void EndSheet(object sender, PublishSheetEventArgs e)
            {
                if (e.IsPlotJobCancelled) nativeCancelled = true; else published++;
                ReportProgress("Publishing PDF sheet " + published + " / " + sheets.Count, true);
            }
            try
            {
                if (PlotFactory.ProcessPlotState != ProcessPlotState.NotPlotting) throw new InvalidOperationException("Another plot/publish operation is running.");
                destination = Reserve(name, ".pdf");
                if (destination == null) { Add("Multiple/specified drawings", name, "", "Skipped", "Existing PDF retained."); return; }
                staged = ExportPathPolicy.StagingPath(destination);
                string dsdPath = System.IO.Path.Combine(tempFolder, Guid.NewGuid().ToString("N") + ".dsd");
                using (var entries = new DsdEntryCollection())
                using (var dsd = new DsdData())
                {
                    foreach (var sheet in sheets)
                    {
                        using (var entry = new DsdEntry { DwgName = sheet.Snapshot.PdfPath, Layout = sheet.Layout.Name,
                            Title = sheet.Snapshot.Drawing.DisplayName + " - " + sheet.Layout.Name, Nps = "", NpsSourceDwg = "" }) entries.Add(entry);
                    }
                    dsd.SetDsdEntryCollection(entries);
                    dsd.DestinationName = staged; dsd.ProjectPath = options.OutputFolder;
                    dsd.SheetType = SheetType.MultiPdf; dsd.NoOfCopies = 1; dsd.IsHomogeneous = false;
                    dsd.InitializeLayouts = true; dsd.PromptForDwfName = false;
                    dsd.LogFilePath = System.IO.Path.Combine(tempFolder, "CivilPro-publish-" + Guid.NewGuid().ToString("N") + ".log");
                    dsd.WriteDsd(dsdPath);
                }
                PdfDsdOptionsEditor.Apply(dsdPath, options);
                background = CadApplication.GetSystemVariable("BACKGROUNDPLOT");
                CadApplication.SetSystemVariable("BACKGROUNDPLOT", 0);
                previousConfig = PlotConfigManager.CurrentConfig?.DeviceName;
                var config = PlotConfigManager.SetCurrentConfig(options.PdfDevice);
                CadApplication.Publisher.EndSheet += EndSheet;
                ReportProgress("Publishing PDF: " + name + " — native operation", true);
                using (var dsd = new DsdData()) { dsd.ReadDsd(dsdPath); CadApplication.Publisher.PublishExecute(dsd, config); }
                if (nativeCancelled || published != sheets.Count) throw new IOException("PDF publish incomplete/cancelled: " + published + " of " + sheets.Count + " sheets completed. See CivilPro publish log.");
                using (var stream = File.OpenRead(staged))
                { var header = new byte[5]; if (stream.Read(header, 0, 5) != 5 || Encoding.ASCII.GetString(header) != "%PDF-") throw new IOException("Publisher did not create a valid PDF."); }
                paths.Commit(staged, destination);
                foreach (var sheet in sheets) Add(sheet.Snapshot.Drawing.SourcePath, sheet.Layout.Name, destination, "Succeeded", "PDF sheet published.");
            }
            catch (System.Exception ex) { foreach (var sheet in sheets) Add(sheet.Snapshot.Drawing.SourcePath, sheet.Layout.Name, destination, "Failed", "PDF: " + ex.Message); }
            finally
            {
                CadApplication.Publisher.EndSheet -= EndSheet;
                try { if (background != null) CadApplication.SetSystemVariable("BACKGROUNDPLOT", background); } catch { }
                try { if (!string.IsNullOrEmpty(previousConfig)) PlotConfigManager.SetCurrentConfig(previousConfig); } catch { }
                DeleteOwnedFile(staged);
            }
        }
        private static DwgVersion Version(int year)
        {
            switch (year) { case 2000: return DwgVersion.AC1015; case 2004: return DwgVersion.AC1800; case 2007: return DwgVersion.AC1021; case 2010: return DwgVersion.AC1024; case 2013: return DwgVersion.AC1027; default: return DwgVersion.AC1032; }
        }
        private static void DeleteOwnedFile(string file)
        { if (!string.IsNullOrEmpty(file) && File.Exists(file)) { try { File.Delete(file); } catch { } } }
        private void Finish()
        {
            running = false; CadApplication.Idle -= OnIdle; watch.Stop(); result.Elapsed = watch.Elapsed; result.Cancelled = cancel;
            try
            {
                // Delete only the exact GUID directory created by this instance.
                if (tempFolder != null && System.IO.Path.GetFileName(tempFolder).StartsWith("CivilPro-export-", StringComparison.Ordinal) &&
                    string.Equals(System.IO.Path.GetDirectoryName(tempFolder), System.IO.Path.GetTempPath().TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) Directory.Delete(tempFolder, true);
            }
            catch (System.Exception ex) { Add("", "", "", "Warning", "Temporary files retained at " + tempFolder + ": " + ex.Message); }
            ReportProgress(cancel ? "Cancelled — completed exports retained" : "Completed — source drawings unchanged", false);
            Finished?.Invoke(result);
        }
        private sealed class WorkingDatabaseScope : IDisposable
        {
            private readonly Database previous;
            public WorkingDatabaseScope(Database current) { previous = HostApplicationServices.WorkingDatabase; HostApplicationServices.WorkingDatabase = current; }
            public void Dispose() { HostApplicationServices.WorkingDatabase = previous; }
        }
    }
}
