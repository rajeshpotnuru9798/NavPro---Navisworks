using System;
using System.Collections.Generic;
using System.Linq;

namespace CivilPro.Annotation
{
    public sealed class AnnotationStyle
    {
        public string Key { get; set; }
        public string Category { get; set; }
        public string Name { get; set; }
        public override string ToString() => Name;
    }
    public sealed class AnnotationItem
    {
        public string Handle { get; set; }
        public string Slot { get; set; }
        public string Type { get; set; }
        public string Layer { get; set; }
        public string StyleKey { get; set; }
        public string Category { get; set; }
        public string Problem { get; set; }
        public string Key => Handle + ":" + Slot;
    }
    public sealed class AnnotationCatalog
    {
        public List<AnnotationStyle> Styles { get; } = new List<AnnotationStyle>();
        public List<AnnotationItem> Items { get; } = new List<AnnotationItem>();
        public List<string> Warnings { get; } = new List<string>();
    }
    public sealed class AnnotationMapping
    {
        public string Category { get; set; }
        public string Source { get; set; }
        public string Target { get; set; }
    }
    public sealed class AnnotationChange
    {
        public bool Apply { get; set; }
        public string Handle { get; set; }
        public string Slot { get; set; }
        public string Type { get; set; }
        public string Layer { get; set; }
        public string Category { get; set; }
        public string Before { get; set; }
        public string After { get; set; }
        public string Status { get; set; }
        public string SourceKey { get; set; }
        public string TargetKey { get; set; }
        public string Key => Handle + ":" + Slot;
    }
    public static class AnnotationPlanner
    {
        public static AnnotationStyle Resolve(AnnotationCatalog catalog, string category, string name)
        {
            var found = catalog.Styles.Where(s => s.Category == category && s.Name == name).ToArray();
            if (found.Length != 1) throw new InvalidOperationException("Style missing or ambiguous: " + category + " / " + name);
            return found[0];
        }
        public static List<AnnotationChange> Preview(AnnotationCatalog catalog, IEnumerable<AnnotationMapping> mappings)
        {
            var result = new List<AnnotationChange>();
            var sources = new HashSet<string>();
            var itemsByStyle = catalog.Items.ToLookup(i => i.StyleKey);
            foreach (var mapping in mappings)
            {
                var source = Resolve(catalog, mapping.Category, mapping.Source);
                var target = Resolve(catalog, mapping.Category, mapping.Target);
                if (source.Key == target.Key) throw new InvalidOperationException("Source and target styles must differ.");
                if (!sources.Add(source.Key)) throw new InvalidOperationException("Only one mapping per source style is allowed.");
                foreach (var item in itemsByStyle[source.Key])
                    result.Add(new AnnotationChange { Apply = string.IsNullOrEmpty(item.Problem), Handle = item.Handle,
                        Slot = item.Slot, Type = item.Type, Layer = item.Layer, Category = mapping.Category,
                        Before = source.Name, After = target.Name, SourceKey = source.Key, TargetKey = target.Key,
                        Status = string.IsNullOrEmpty(item.Problem) ? "Ready" : item.Problem });
            }
            return result;
        }
        public static void Validate(AnnotationChange change, AnnotationCatalog current)
            => ValidateBatch(new[] { change }, current);
        public static void ValidateBatch(IEnumerable<AnnotationChange> changes, AnnotationCatalog current)
        {
            var items = current.Items.ToDictionary(i => i.Key);
            var styles = current.Styles.ToLookup(s => s.Category + "\n" + s.Name);
            var seen = new HashSet<string>();
            foreach (var change in changes)
            {
            if (!seen.Add(change.Key)) throw new InvalidOperationException("Duplicate preview rows.");
            if (!change.Apply || change.Status != "Ready") throw new InvalidOperationException("Only ready, checked rows can be applied.");
            items.TryGetValue(change.Key, out var item);
            if (item == null || item.StyleKey != change.SourceKey || item.Category != change.Category ||
                item.Layer != change.Layer || !string.IsNullOrEmpty(item.Problem))
                throw new InvalidOperationException("Preview is stale or object is blocked: " + change.Handle + ". Refresh and preview again.");
            var source = styles[change.Category + "\n" + change.Before].ToArray();
            var target = styles[change.Category + "\n" + change.After].ToArray();
            if (source.Length != 1 || target.Length != 1 || source[0].Key != change.SourceKey || target[0].Key != change.TargetKey)
                throw new InvalidOperationException("Style changed after preview. Refresh and preview again.");
            }
        }
    }
}
