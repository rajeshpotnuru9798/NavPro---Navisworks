using System;
using System.Collections.Generic;
using System.Linq;
using NavPro.Backend.Models;
namespace NavPro.Backend.Services
{
    // One fixed editable column; identities and baselines never become editable model properties.
    public static class ClashReviewWorkbook
    {
        private static string[] Headers(string field)=>new[]{"Test ID","Clash ID","Test","Clash","Original "+field,"New "+field,"Baseline","Format"};
        public static void WriteDescriptions(string path,IEnumerable<DescriptionDraft> drafts)
        {
            var rows=drafts.ToList();
            ReviewWorkbook.WriteTable(path,"Descriptions",Headers("description"),rows.Select(d=>new[]{d.Source.TestId,d.Source.Id,d.Source.TestName,d.Source.Name,d.Source.Description??"",d.Text??"",DescriptionBaseline(d.Source),"NavProDescriptions/1"}),5);
        }
        private static string DescriptionBaseline(ReviewClash r)=>ReviewWorkbook.Fingerprint(r.TestId,r.Id,r.TestName,r.Name,r.Description,r.ItemA,r.ItemB,r.KeyA,r.KeyB,r.ModelA,r.ModelB);
        public static List<DescriptionDraft> ReadDescriptions(string path,IEnumerable<ReviewClash> current)
        {
            var live=current.ToDictionary(r=>r.Identity,StringComparer.OrdinalIgnoreCase);var rows=Read(path,"description","NavProDescriptions/1",10000);var result=new List<DescriptionDraft>();
            foreach(var row in rows)
            {
                if(!live.TryGetValue(row[0]+"/"+row[1],out var r)||row[2]!=r.TestName||row[3]!=r.Name||row[4]!=(r.Description??"")||row[6]!=DescriptionBaseline(r))throw new InvalidOperationException("Description source changed or is missing. Reload clashes and export again.");
                string text=row[5];if(string.IsNullOrWhiteSpace(text)||text.Length>2000||text.Contains("[MISSING ")||text.Any(c=>char.IsControl(c)&&c!='\r'&&c!='\n'&&c!='\t'))throw new InvalidOperationException("Descriptions need 1–2000 characters and no unresolved [MISSING ...] markers.");
                result.Add(new DescriptionDraft{Source=r,Text=text});
            }
            return result;
        }
        internal static string StatusBaseline(ClashStatusImportRecord r)=>ReviewWorkbook.Fingerprint(r.TestId,r.ResultId,r.TestName,r.ClashName,r.OriginalStatus,r.ItemA,r.ItemB,r.ModelA,r.ModelB);
        public static void WriteStatuses(string path,IEnumerable<ClashStatusImportRecord> rows)
            =>ReviewWorkbook.WriteTable(path,"Statuses",Headers("status"),rows.Select(r=>new[]{r.TestId,r.ResultId,r.TestName,r.ClashName,r.OriginalStatus,r.Status,StatusBaseline(r),"NavProStatuses/1"}),5,100000);
        internal static List<ClashStatusImportRecord> ReadStatuses(string path)
        {
            var rows=Read(path,"status","NavProStatuses/1",100000);var result=new List<ClashStatusImportRecord>();
            foreach(var row in rows)
            {
                var status=new[]{"New","Active","Reviewed","Approved","Resolved"}.FirstOrDefault(s=>s.Equals(row[5].Trim(),StringComparison.OrdinalIgnoreCase));
                if(status==null)throw new InvalidOperationException("Use New, Active, Reviewed, Approved or Resolved for every New status.");
                result.Add(new ClashStatusImportRecord{TestId=row[0],ResultId=row[1],TestName=row[2],ClashName=row[3],OriginalStatus=row[4],Status=status,BaselineHash=row[6],LineNumber=result.Count+2});
            }
            return result;
        }
        private static List<string[]> Read(string path,string field,string format,int maximum)
        {
            var rows=ReviewWorkbook.Read(path);var headers=Headers(field);
            if(rows.Count<2||rows.Count>maximum+1||headers.Any(h=>rows[0].Count(v=>v==h)!=1))throw new InvalidOperationException("Use an original NavPro "+field+" workbook with 1–"+maximum+" data rows.");
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var result=new List<string[]>();
            foreach(var values in rows.Skip(1))
            {
                var row=headers.Select(h=>values[rows[0].IndexOf(h)]).ToArray();
                if(!Guid.TryParse(row[0],out _)||!Guid.TryParse(row[1],out _)||!seen.Add(row[0]+"/"+row[1])||row[7]!=format)throw new InvalidOperationException("Invalid or duplicate clash identity, or wrong workbook format.");
                result.Add(row);
            }
            return result;
        }
    }
}
