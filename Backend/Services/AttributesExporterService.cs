using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Navisworks.Api;
#if NAVPRO_COM_GEOMETRY
using Com = Autodesk.Navisworks.Api.Interop.ComApi;
using Bridge = Autodesk.Navisworks.Api.ComApi.ComApiBridge;
#endif

namespace NavPro.Backend.Services
{
    internal sealed class AttributePropertyChoice
    {
        public string Category, Property, CategoryLabel, PropertyLabel;
        public override string ToString() => CategoryLabel + " / " + PropertyLabel + "  [" + Category + " / " + Property + "]";
    }
    internal sealed class AttributeExportRow
    {
        public ModelItem Item;
        public string Value, Status;
    }
    internal sealed class AttributesExporterService
    {
        private readonly Document document;
        private readonly int thread = System.Threading.Thread.CurrentThread.ManagedThreadId;
        public AttributesExporterService(Document document) { this.document = document; }
        private void Guard() { if (thread != System.Threading.Thread.CurrentThread.ManagedThreadId || Autodesk.Navisworks.Api.Application.ActiveDocument != document) throw new InvalidOperationException("The active document changed; reopen Attributes Exporter."); }
        public List<ModelItem> Selection() { Guard(); return document.CurrentSelection.SelectedItems.ToList(); }
        public List<AttributePropertyChoice> Properties(IEnumerable<ModelItem> roots)
        {
            Guard(); var result = new Dictionary<string, AttributePropertyChoice>(StringComparer.Ordinal);
            foreach (var item in roots.SelectMany(r => r.DescendantsAndSelf).Distinct()) foreach (var category in item.PropertyCategories) foreach (var property in category.Properties)
            { string key = category.Name + "\0" + property.Name; if (!result.ContainsKey(key)) result.Add(key, new AttributePropertyChoice { Category = category.Name, Property = property.Name, CategoryLabel = category.DisplayName, PropertyLabel = property.DisplayName }); }
            return result.Values.OrderBy(x => x.ToString()).ToList();
        }
        private static string Read(ModelItem item, AttributePropertyChoice choice)
        {
            var values = item.PropertyCategories.Where(c => c.Name == choice.Category).SelectMany(c => c.Properties).Where(p => p.Name == choice.Property).ToList();
            if (values.Count != 1 || values[0].Value == null) return null;
            var value = values[0].Value; return value.IsDisplayString ? value.ToDisplayString() : value.ToString();
        }
        public string CompareProperties(IList<ModelItem> roots, AttributePropertyChoice identifier, IList<AttributePropertyChoice> fields)
        {
            Guard(); var lines = new List<string>();
            foreach (var field in fields)
            {
                var items = roots.SelectMany(r => r.DescendantsAndSelf).Distinct().ToList();
                var values = items.Select(item => Read(item, field)).ToList();
                int missing = values.Count(string.IsNullOrWhiteSpace);
                int distinct = values.Where(v => !string.IsNullOrWhiteSpace(v)).Distinct(StringComparer.Ordinal).Count();
                lines.Add(field + ": " + (items.Count - missing) + " present, " + missing + " missing or ambiguous, " + distinct + " distinct values.");
            }
            var identifiers = roots.Select(root => Read(root, identifier)).ToList();
            lines.Insert(0, "Identifier: " + identifiers.Count(v => !string.IsNullOrWhiteSpace(v)) + " present; " + identifiers.Count(string.IsNullOrWhiteSpace) + " missing or ambiguous on selected roots.");
            return string.Join(Environment.NewLine, lines);
        }
        public List<AttributeExportRow> Preview(IList<ModelItem> roots, AttributePropertyChoice identifier, IList<AttributePropertyChoice> fields, string separator, string categoryName)
        {
            Guard(); var rows = new List<AttributeExportRow>(); var seen = new HashSet<ModelItem>();
            foreach (var root in roots) foreach (var item in root.DescendantsAndSelf) if (!seen.Add(item)) throw new InvalidOperationException("Selected items overlap. Select independent roots so every descendant has one unambiguous identifier.");
            seen.Clear();
            foreach (var root in roots)
            {
                string id = Read(root, identifier);
                foreach (var item in root.DescendantsAndSelf)
                {
                    if (!seen.Add(item)) { rows.Add(new AttributeExportRow { Item = item, Status = "Overlapping selection — skipped" }); continue; }
                    if (item.PropertyCategories.Any(c => string.Equals(c.DisplayName, categoryName, StringComparison.OrdinalIgnoreCase))) { rows.Add(new AttributeExportRow { Item = item, Status = "Category already exists — skipped" }); continue; }
                    var values = fields.Select(f => Read(item, f)).ToList();
                    if (string.IsNullOrWhiteSpace(id) || values.Any(string.IsNullOrWhiteSpace)) { var missing = fields.Where((f, i) => string.IsNullOrWhiteSpace(values[i])).Select(f => f.CategoryLabel + " / " + f.PropertyLabel).ToList(); if (string.IsNullOrWhiteSpace(id)) missing.Insert(0, "root identifier: " + identifier.CategoryLabel + " / " + identifier.PropertyLabel); rows.Add(new AttributeExportRow { Item = item, Status = "Missing or ambiguous: " + string.Join(", ", missing) }); continue; }
                    rows.Add(new AttributeExportRow { Item = item, Value = string.Join(separator, new[] { id }.Concat(values)), Status = "Ready" });
                }
            }
            return rows;
        }
        public string Apply(IList<AttributeExportRow> rows, string category, string property)
        {
            Guard();
#if NAVPRO_COM_GEOMETRY
            int succeeded = 0, failed = 0, skipped = 0; var errors = new List<string>();
            var state = Bridge.State;
            foreach (var row in rows.Where(r => r.Status == "Ready"))
            {
                try
                {
                    Guard();
                    if (row.Item.PropertyCategories.Any(c => string.Equals(c.DisplayName, category, StringComparison.OrdinalIgnoreCase))) { skipped++; continue; }
                    var node = (Com.InwGUIPropertyNode2)state.GetGUIPropertyNode(Bridge.ToInwOaPath(row.Item), true);
                    var vector = (Com.InwOaPropertyVec)state.ObjectFactory(Com.nwEObjectType.eObjectType_nwOaPropertyVec, null, null);
                    var prop = (Com.InwOaProperty)state.ObjectFactory(Com.nwEObjectType.eObjectType_nwOaProperty, null, null);
                    prop.name = "NavProConcatenatedValue"; prop.UserName = property; prop.value = row.Value; vector.Properties().Add(prop);
                    node.SetUserDefined(0, "NavProAttributes_" + Guid.NewGuid().ToString("N"), category, vector); succeeded++;
                }
                catch (Exception ex) { failed++; if (errors.Count < 8) errors.Add(row.Item.DisplayName + ": " + ex.Message); }
            }
            return succeeded + " applied; " + failed + " failed; " + skipped + " skipped because the category appeared after preview. " + (errors.Count == 0 ? "" : Environment.NewLine + string.Join(Environment.NewLine, errors)) + Environment.NewLine + "Save the Navisworks document to retain changes. Review partial failures before retrying.";
#else
            throw new NotSupportedException("Attributes Exporter requires the matching Navisworks COM API bridge, which was not supplied for this release.");
#endif
        }
    }
}
