using System;
using System.Collections.Generic;
using System.Linq;
namespace NavPro.Backend.Core
{
    internal static class ClashNamePolicy
    {
        internal static string Validate(string name)
        {
            if(name==null||name.Any(char.IsControl)||string.IsNullOrWhiteSpace(name)||name.Trim().Length>255)
                throw new InvalidOperationException("Use 1–255 printable characters for every proposed clash test name.");
            return name.Trim();
        }
        internal static void Unique(IEnumerable<string> names)
        {
            var duplicate=names.GroupBy(n=>n,StringComparer.OrdinalIgnoreCase).FirstOrDefault(g=>g.Count()>1);
            if(duplicate!=null)throw new InvalidOperationException("Duplicate or conflicting clash test name: "+duplicate.Key);
        }
    }
}
