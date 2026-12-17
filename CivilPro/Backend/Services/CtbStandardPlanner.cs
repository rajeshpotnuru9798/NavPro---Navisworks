using System;
using System.Linq;

namespace CivilPro.PlotStyles
{
    public static class CtbStandardPlanner
    {
        public static CtbPlan Build(CtbLayerCatalog catalog, CtbOutputColor mode, bool deriveWeights, bool includeXrefs)
        {
            if (catalog == null || catalog.Palette == null || catalog.Palette.Length != 256) throw new ArgumentException("Invalid layer snapshot/palette.");
            if (catalog.Layers.Count == 0) throw new InvalidOperationException("No layers found in the active drawing.");
            var plan = new CtbPlan();
            var candidates = catalog.Layers.Where(l => l.Plottable && (includeXrefs || !l.Xref)).ToList();
            if (!candidates.Any(l => l.Aci >= 1 && l.Aci <= 255)) throw new InvalidOperationException("No eligible indexed-colour layers. TrueColor cannot be mapped into a CTB. No drawing colours were converted.");
            int nonindexed = candidates.Count(l => !l.Aci.HasValue || l.Aci < 1 || l.Aci > 255);
            if (nonindexed > 0) plan.Warnings.Add(nonindexed + " eligible layers use TrueColor, colour-book or non-indexed colours: not mapped; even Black/Grayscale cannot control them.");
            int excluded = catalog.Layers.Count - candidates.Count;
            if (excluded > 0) plan.Warnings.Add(excluded + " non-plottable/excluded XREF layers remain in the layer audit but do not derive CTB entries.");
            if (!catalog.UsesCtb) plan.Warnings.Add("This drawing uses STB. CTB will be created, but cannot be assigned here until you explicitly convert the drawing separately.");
            foreach (int aci in Enumerable.Range(1,255))
            {
                var layers = candidates.Where(l => l.Aci == aci).OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase).ToList();
                var weights = layers.Select(l => l.LineweightHundredths).Distinct().ToList();
                int? weight = null;
                string note = layers.Count == 0 ? "Unused colour — default settings" : "Layer/object linetype and other properties retained";
                if (deriveWeights && weights.Count == 1 && CtbStandardRules.ValidWeights.Contains(weights[0])) weight = weights[0];
                if (deriveWeights && weights.Count > 1)
                {
                    note = "CONFLICT: different layer weights; Use object preserves them, or choose an explicit override";
                    plan.Warnings.Add("ACI " + aci + ": differing layer lineweights; preview defaults to Use object, not an arbitrary largest weight.");
                }
                else if (layers.Count > 0 && deriveWeights && !weight.HasValue) note = "Default/ByLayer/ByBlock layer weight — Use object";
                plan.Rows.Add(new CtbPreviewRow { Aci = aci, Rgb = catalog.Palette[aci], LayerCount = layers.Count, Layers = string.Join("; ",layers.Select(l => l.Name)),
                    SourceLineweights = string.Join("; ", weights.OrderBy(w => w).Select(w => w < 0 ? "Default/inherited (" + w + ")" : CtbStandardRules.WeightText(w))),
                    OutputColor = mode.ToString(), Lineweight = weight.HasValue ? CtbStandardRules.WeightText(weight.Value) : CtbStandardRules.ObjectWeight, Screening = 100, Dithering = true, Note = note });
            }
            plan.Warnings.Add("CTB contains colours, not layer names/visibility/plot flags/transparency/custom linetypes. Off/frozen layers are included when plottable. Entity/viewport/Civil-style overrides are not scanned; a drawing plot preview is still required.");
            return plan;
        }
    }
}
