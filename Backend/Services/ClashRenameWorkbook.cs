using System;
using System.Collections.Generic;
using System.Linq;
using NavPro.Backend.Core;
using NavPro.Backend.Models;
namespace NavPro.Backend.Services
{
    public static class ClashRenameWorkbook
    {
        private static readonly string[] Headers={"Test ID","Current clash test name","New clash test name","Format"};
        private const string Format="NavProRename/1";
        public static void Write(string path,IEnumerable<ClashRenameItem> rows)
        {
            var items=rows.ToList();
            if(items.Any(i=>!Guid.TryParse(i.Id,out _))||items.GroupBy(i=>i.Id,StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1))throw new InvalidOperationException("Refresh tests before exporting: invalid or duplicate test IDs.");
            ReviewWorkbook.WriteTable(path,"Renamer",Headers,items.Select(i=>new[]{i.Id,i.CurrentName,i.NewName,Format}),2);
        }
        public static List<ClashRenameItem> Read(string path,IEnumerable<ClashRenameItem> current)
        {
            var rows=ReviewWorkbook.Read(path);
            if(rows.Count<2||rows.Count>10001||Headers.Any(h=>rows[0].Count(v=>v==h)!=1))throw new InvalidOperationException("Use an original NavPro Renamer export with 1–10,000 data rows.");
            var live=current.ToDictionary(i=>i.Id,StringComparer.OrdinalIgnoreCase);var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var result=new List<ClashRenameItem>();
            foreach(var row in rows.Skip(1))
            {
                Func<string,string> get=h=>row[rows[0].IndexOf(h)];
                if(!Guid.TryParse(get("Test ID"),out var id)||!seen.Add(id.ToString("D")))throw new InvalidOperationException("Invalid or duplicate test ID. Keep the exported IDs unchanged.");
                if(!live.TryGetValue(id.ToString("D"),out var item)||get("Current clash test name")!=item.CurrentName||get("Format")!=Format)throw new InvalidOperationException("Test missing or renamed since export, or baseline edited. Refresh tests and export again.");
                result.Add(new ClashRenameItem{Id=item.Id,CurrentName=item.CurrentName,NewName=ClashNamePolicy.Validate(get("New clash test name"))});
            }
            var changes=result.ToDictionary(i=>i.Id,i=>i.NewName,StringComparer.OrdinalIgnoreCase);
            ClashNamePolicy.Unique(live.Values.Select(i=>changes.TryGetValue(i.Id,out var name)?name:i.CurrentName));
            return result;
        }
    }
}
