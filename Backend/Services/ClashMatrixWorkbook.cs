using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Autodesk.Navisworks.Api;
using NavPro.Backend.Core;
using NavPro.Backend.Models;
namespace NavPro.Backend.Services
{
    // Imports proposed names only; current preview retains all source and geometry settings.
    public static class ClashMatrixWorkbook
    {
        private static readonly string[] Headers={"Pair ID","Selection A","Selection B","New clash test name","Clash type","Tolerance (Meters)","Geometry profile","Baseline","Format"};
        private const string Format="NavProMatrixNames/1";
        private static string Hash(IEnumerable<string> parts)
        {using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(string.Concat(parts.Select(p=>(p??"").Length+":"+(p??"")))))).Replace("-","");}
        private static string Source(ClashSetChoice c)=>c.Set!=null?c.SourceKind+"|"+c.Set.Guid.ToString("D"):c.StableKey;
        private static string Id(ClashMatrixPair p)=>Hash(new[]{Source(p.A),Source(p.B)});
        internal static string PairIdentity(ClashMatrixPair pair)=>Id(pair);
        private static string Geometry(ClashMatrixPair p)=>"A: "+p.PrimitiveTypesA+"; B: "+p.PrimitiveTypesB+"; Self: "+p.SelfIntersect+"; Composite: "+p.CompositeObjectClashing;
        private static string Meters(ClashMatrixPair p,Units units)=>(p.Tolerance*UnitConversion.ScaleFactor(units,Units.Meters)).ToString("R",CultureInfo.InvariantCulture);
        private static string[] Values(ClashMatrixPair p,Units units)
        {
            var baseline=Hash(new[]{Id(p),p.A.Path,p.B.Path,p.Type.ToString(),p.Tolerance.ToString("R",CultureInfo.InvariantCulture),units.ToString(),Geometry(p),p.Validation});
            return new[]{Id(p),p.A.Path,p.B.Path,p.TestName,p.Type.ToString(),Meters(p,units),Geometry(p),baseline,Format};
        }
        public static void Write(string path,IEnumerable<ClashMatrixPair> preview,Units units)
        {
            var ready=preview.Where(p=>p.Ready).ToList();
            if(ready.GroupBy(Id).Any(g=>g.Count()>1))throw new InvalidOperationException("Ambiguous source pairs. Refine the source selections before exporting.");
            ReviewWorkbook.WriteTable(path,"Clash Matrix",Headers,ready.Select(p=>Values(p,units)),3);
        }
        public static List<ClashMatrixPair> Read(string path,IEnumerable<ClashMatrixPair> preview,Units units,IEnumerable<string> existingNames)
        {
            var current=preview.Where(p=>p.Ready).ToList();
            if(current.Count==0)throw new InvalidOperationException("Preview the same source pairs and profile before importing the matrix workbook.");
            var byId=current.GroupBy(Id).ToDictionary(g=>g.Key,g=>g.ToList(),StringComparer.OrdinalIgnoreCase);
            var rows=ReviewWorkbook.Read(path);
            if(rows.Count<2||rows.Count>10001||Headers.Any(h=>rows[0].Count(v=>v==h)!=1))throw new InvalidOperationException("Use an original NavPro Clash Matrix export with 1–10,000 rows.");
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var result=new List<ClashMatrixPair>();
            foreach(var row in rows.Skip(1))
            {
                Func<string,string> get=h=>row[rows[0].IndexOf(h)];
                string id=get("Pair ID");
                if(!seen.Add(id)||!byId.TryGetValue(id,out var candidates)||candidates.Count!=1)throw new InvalidOperationException("Unknown, duplicate or ambiguous matrix pair. Restore the original preview selections and profile, then export again.");
                var original=candidates[0];var values=Values(original,units);
                for(int c=0;c<Headers.Length;c++)if(c!=3&&get(Headers[c])!=values[c])throw new InvalidOperationException("Matrix source, settings or baseline changed. Restore the original preview or export again.");
                result.Add(new ClashMatrixPair{A=original.A,B=original.B,TestName=ClashNamePolicy.Validate(get("New clash test name")),Type=original.Type,Tolerance=original.Tolerance,PrimitiveTypesA=original.PrimitiveTypesA,PrimitiveTypesB=original.PrimitiveTypesB,SelfIntersect=original.SelfIntersect,CompositeObjectClashing=original.CompositeObjectClashing,Validation=original.Validation});
            }
            ClashNamePolicy.Unique(result.Select(p=>p.TestName));
            var existing=new HashSet<string>(existingNames,StringComparer.OrdinalIgnoreCase);
            if(result.Any(p=>existing.Contains(p.TestName)))throw new InvalidOperationException("An imported name already exists in Clash Detective. Edit the workbook before creating tests.");
            return result;
        }
    }
}
