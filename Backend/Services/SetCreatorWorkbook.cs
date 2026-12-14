using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NavPro.Backend.Core;
namespace NavPro.Backend.Services
{
    public sealed class SetWorkbookRow
    {
        public string PropertyId,ValueKey,Display,Name,MatchMode,Scope;
        public int Matches;
        public string Id=>ReviewWorkbook.Fingerprint(PropertyId,ValueKey,MatchMode,Scope);
    }
    public static class SetCreatorWorkbook
    {
        private static readonly string[] Headers={"Criteria ID","Property ID","Typed value key","Value","New set name","Match mode","Matches","Scope","Format"};
        private static string[] Values(SetWorkbookRow r)=>new[]{r.Id,r.PropertyId,r.ValueKey,r.Display,r.Name,r.MatchMode,r.Matches.ToString(CultureInfo.InvariantCulture),r.Scope,"NavProSets/1"};
        public static void Write(string path,IEnumerable<SetWorkbookRow> rows)=>ReviewWorkbook.WriteTable(path,"SetCreator",Headers,rows.Select(Values),4);
        public static Dictionary<string,string> Read(string path,IEnumerable<SetWorkbookRow> current,IEnumerable<string> existingNames)
        {
            var live=current.ToDictionary(r=>r.Id,StringComparer.OrdinalIgnoreCase);var rows=ReviewWorkbook.Read(path);var changes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            if(rows.Count<2||rows.Count>10001||Headers.Any(h=>rows[0].Count(v=>v==h)!=1))throw new InvalidOperationException("Use an original SetCreator workbook with 1–10,000 rows. Preview the same property or File Name sources first.");
            foreach(var cells in rows.Skip(1))
            {
                var row=Headers.Select(h=>cells[rows[0].IndexOf(h)]).ToArray();
                if(!live.TryGetValue(row[0],out var item)||changes.ContainsKey(row[0]))throw new InvalidOperationException("Unknown or duplicate criteria. Preview the same typed property values and selected sources, then export again.");
                var baseline=Values(item);for(int c=0;c<row.Length;c++)if(c!=4&&row[c]!=baseline[c])throw new InvalidOperationException("Set criteria, match count or preview scope changed. Export a fresh workbook.");
                changes.Add(item.Id,row[4]);
            }
            var names=changes.Values.Select(n=>new NameDecision{Name=n}).ToList();NamingPolicy.Validate(names,existingNames);
            if(names.Any(n=>n.Error!=null))throw new InvalidOperationException("Invalid set names: "+string.Join("; ",names.Where(n=>n.Error!=null).Select(n=>n.Error).Distinct()));
            return changes;
        }
    }
}
