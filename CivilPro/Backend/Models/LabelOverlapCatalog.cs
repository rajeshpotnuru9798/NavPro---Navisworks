using System;
using System.Collections.Generic;
using System.Linq;
namespace CivilPro.LabelOverlap
{
    public sealed class OverlapElement
    {
        public string Key { get; set; }
        public string Category { get; set; }
        public string Name { get; set; }
        public int LabelCount { get; set; }
        public override string ToString()=>Name+" — "+LabelCount+" labels";
    }
    public static class OverlapCategories
    {
#if AUTOCAD_HOST
        public static readonly string[] All={"Single-line text","Multiline text","Multileaders","Dimensions","Other annotation (fixed)"};
#else
        public static readonly string[] All={"Pipe Networks","Pressure Pipe Networks","Structures","Appurtenances","Fittings","Grading","Corridor","Surfaces","Other Civil labels","Other annotation / grouped labels"};
#endif
        public static List<OverlapElement> CheckedEntries(string category,IEnumerable<string> keys,IEnumerable<OverlapElement> catalog)
        {
            var selected=(keys??Enumerable.Empty<string>()).ToList();
            if(!All.Contains(category)||selected.Count==0||selected.Distinct().Count()!=selected.Count)throw new InvalidOperationException("Choose a category and distinct checked elements before previewing.");
            var entries=catalog.Where(x=>x.Category==category&&selected.Contains(x.Key)).ToList();
            if(entries.Count!=selected.Count)throw new InvalidOperationException("An element is outside the current category or the catalog changed. Refresh and preview again.");
            return entries;
        }
    }
}
