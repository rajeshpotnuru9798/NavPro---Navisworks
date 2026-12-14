using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.Navisworks.Api;
using Autodesk.Navisworks.Api.Clash;

namespace NavPro.Backend.Services
{
    public sealed class PrecheckFinding
    {
        public string Status { get; set; }
        public string Check { get; set; }
        public string Detail { get; set; }
    }

    public sealed class PrechecksService
    {
        private readonly Document document;
        private readonly int thread = System.Threading.Thread.CurrentThread.ManagedThreadId;
        public PrechecksService(Document document) { this.document = document ?? throw new ArgumentNullException(nameof(document)); }
        public IList<PrecheckFinding> Run(IEnumerable<string> expectedModels, IEnumerable<NavPro.Backend.Models.ClashSetChoice> selectedSets, IEnumerable<string> requiredPairs, string expectedUnits, double? expectedTolerance)
        {
            if (thread != System.Threading.Thread.CurrentThread.ManagedThreadId || Autodesk.Navisworks.Api.Application.ActiveDocument != document) throw new InvalidOperationException("The active document changed. Reopen Prechecks.");
            var findings = new List<PrecheckFinding>();
            Action<string,string,string> add = (status, check, detail) => findings.Add(new PrecheckFinding { Status = status, Check = check, Detail = detail });
            var matrix = new ClashMatrixService(document);
            var snapshot = matrix.ReadSnapshot();
            var models = document.Models.Cast<Model>().ToList();
            var expected = expectedModels.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).ToList();
            if (expected.Count == 0) add("Warning", "Expected models", "No expected model filenames supplied; completeness is not checked.");
            foreach (var name in expected)
            {
                int count = models.Count(m => string.Equals(Path.GetFileName(m.FileName ?? ""), name, StringComparison.OrdinalIgnoreCase));
                add(count == 1 ? "Ready" : count == 0 ? "Blocker" : "Warning", "Expected model", name + (count == 1 ? " is loaded." : count == 0 ? " is not loaded." : " matches multiple loaded models."));
            }
            if (models.Count == 0) add("Blocker", "Loaded models", "No models are loaded.");
            bool published = string.Equals(Path.GetExtension(document.FileName), ".nwd", StringComparison.OrdinalIgnoreCase);
            foreach (var model in models)
            {
                var path = model.FileName ?? "";
                if (string.Equals(Path.GetExtension(path), ".ifc", StringComparison.OrdinalIgnoreCase))
                    add("Warning", "IFC coordination", path + ": verify importer settings, model units, coordinates and representative properties against the source model. The importer and coordinate reference system are not verified by this check.");
                try
                {
                    var info = new FileInfo(path);
                    if (!info.Exists) add(published ? "Warning" : "Blocker", "Reference", path + (published ? " source is unavailable; NWD geometry may be embedded." : " is missing or inaccessible."));
                    else add("Warning", "Reference freshness", path + " exists; disk modified " + info.LastWriteTimeUtc.ToString("u") + ". Loaded revision cannot be verified from this timestamp.");
                }
                catch (Exception ex) { add("Warning", "Reference", path + ": " + ex.Message); }
            }
            var sets = selectedSets.ToList();
            if (sets.Count == 0) add("Warning", "Search Sets", "No Search Sets selected for checking.");
            foreach (var choice in sets)
            {
                try { int count = matrix.CountItems(choice); add(count > 0 ? "Ready" : "Blocker", "Search Set", choice.Path + ": " + count + " matching items."); }
                catch (Exception ex) { add("Warning", "Search Set", choice.Path + ": could not evaluate: " + ex.Message); }
            }
            var pairs = requiredPairs.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
            if (pairs.Count == 0) add("Warning", "Discipline pairs", "No required set pairs specified; clash coverage is not checked.");
            foreach (var pair in pairs)
            {
                var names = pair.Split('|');
                if (names.Length != 2) { add("Warning", "Discipline pair", pair + ": use Search Set path A | Search Set path B."); continue; }
                var a = snapshot.Sets.Where(x => x.IsSearchSet && string.Equals(x.Path, names[0].Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
                var b = snapshot.Sets.Where(x => x.IsSearchSet && string.Equals(x.Path, names[1].Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
                if (a.Count != 1 || b.Count != 1) { add("Warning", "Discipline pair", pair + ": set paths must uniquely match existing Search Sets."); continue; }
                try
                {
                    var sourceA = document.SelectionSets.CreateSelectionSource(a[0].Set);
                    var sourceB = document.SelectionSets.CreateSelectionSource(b[0].Set);
                    bool found = snapshot.ExistingTests.Any(t => HasSource(t.SelectionA.Selection, sourceA) && HasSource(t.SelectionB.Selection, sourceB) || HasSource(t.SelectionA.Selection, sourceB) && HasSource(t.SelectionB.Selection, sourceA));
                    add(found ? "Ready" : "Warning", "Discipline pair", pair + (found ? ": matching test selection sources found." : ": no matching saved-set source pair found; explicit or composite selections require manual review."));
                }
                catch (Exception ex) { add("Warning", "Discipline pair", pair + ": could not verify: " + ex.Message); }
            }
            add(string.IsNullOrWhiteSpace(expectedUnits) ? "Warning" : string.Equals(expectedUnits, document.Units.ToString(), StringComparison.OrdinalIgnoreCase) ? "Ready" : "Blocker", "Document units", "Actual: " + document.Units + "; expected: " + (string.IsNullOrWhiteSpace(expectedUnits) ? "not specified" : expectedUnits));
            if (snapshot.ExistingTests.Count == 0) add("Blocker", "Clash tests", "No clash tests found.");
            if (!expectedTolerance.HasValue) add("Warning", "Clash settings", "No expected tolerance supplied; project settings are not verified.");
            foreach (ClashTest test in snapshot.ExistingTests)
            {
                add("Warning", "Clash settings review", test.DisplayName + ": type " + test.TestType + "; tolerance " + test.Tolerance.ToString("G9", System.Globalization.CultureInfo.InvariantCulture) + " " + document.Units + "; geometry A " + test.SelectionA.PrimitiveTypes + "; B " + test.SelectionB.PrimitiveTypes + "; composite " + (test.MergeComposites ? "enabled" : "disabled") + ". Verify these settings and active rules against the project standard.");
                if (expectedTolerance.HasValue) add(Math.Abs(test.Tolerance - expectedTolerance.Value) < 1e-9 ? "Ready" : "Warning", "Tolerance", test.DisplayName + ": " + test.Tolerance + " " + document.Units + " (expected " + expectedTolerance.Value + ").");
                if (test.LastRun == null) add("Warning", "Clash run", test.DisplayName + " has not been run.");
            }
            add("Warning", "Settings scope", "Rule contents and project-standard compliance are not validated by this report.");
            return findings;
        }
        private static bool HasSource(Selection selection, SelectionSource source) => selection.HasSelectionSources && selection.SelectionSources.Any(s => s.Equals(source));
    }
}
