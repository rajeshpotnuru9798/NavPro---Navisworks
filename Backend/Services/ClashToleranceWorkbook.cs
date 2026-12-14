using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using Autodesk.Navisworks.Api;
using NavPro.Backend.Models;

namespace NavPro.Backend.Services
{
    /// <summary>Detached XLSX interchange; import stages tolerances only and never calls the host.</summary>
    public static class ClashToleranceWorkbook
    {
        private static readonly XNamespace Ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private static readonly string[] Headers={"Test ID","Clash test","Current type","Original tolerance (Meters)","Native document units (metadata)","New tolerance (Meters)","Units","Composite","Format"};
        private const string Format="NavProTolerance/2-Meters";
        public static void Write(string path,IEnumerable<ClashToleranceItem> source)
        {
            var items=(source??Enumerable.Empty<ClashToleranceItem>()).ToList();
            if(items.Count==0||items.Count>10000)throw new InvalidOperationException("Export 1–10,000 checked clash tests.");
            const Units units = Units.Meters;
            var rows=new List<XElement>{new XElement(Ns+"row",new XAttribute("r",1),Headers.Select((h,i)=>ReviewWorkbook.Cell(i,1,h,1)))};
            foreach(var item in items)
            {
                int row=rows.Count+1;double value=item.Tolerance*UnitConversion.ScaleFactor(item.DocumentUnits,units);Validate(value);
                var values=new[]{item.Id,item.Name,item.Type.ToString(),value.ToString("R",CultureInfo.InvariantCulture),item.DocumentUnits.ToString(),value.ToString("R",CultureInfo.InvariantCulture),units.ToString(),item.CompositeObjectClashing?"Enabled":"Disabled",Format};
                rows.Add(new XElement(Ns+"row",new XAttribute("r",row),values.Select((v,i)=>i==5?new XElement(Ns+"c",new XAttribute("r","F"+row),new XAttribute("s",2),new XElement(Ns+"v",v)):ReviewWorkbook.Cell(i,row,v,0))));
            }
            var sheet=new XElement(Ns+"worksheet",new XElement(Ns+"sheetViews",new XElement(Ns+"sheetView",new XAttribute("workbookViewId",0),new XElement(Ns+"pane",new XAttribute("ySplit",1),new XAttribute("topLeftCell","A2"),new XAttribute("activePane","bottomLeft"),new XAttribute("state","frozen")))),
                new XElement(Ns+"cols",new[]{38,52,23,25,22,23,22,18,24}.Select((w,i)=>new XElement(Ns+"col",new XAttribute("min",i+1),new XAttribute("max",i+1),new XAttribute("width",w),new XAttribute("customWidth",1)))),new XElement(Ns+"sheetData",rows),new XElement(Ns+"autoFilter",new XAttribute("ref","A1:I"+rows.Count)),
                new XElement(Ns+"dataValidations",new XAttribute("count",1),new XElement(Ns+"dataValidation",new XAttribute("type","decimal"),new XAttribute("operator","greaterThanOrEqual"),new XAttribute("allowBlank",0),new XAttribute("showErrorMessage",1),new XAttribute("errorTitle","Invalid tolerance"),new XAttribute("error","Enter a non-negative number."),new XAttribute("sqref","F2:F"+rows.Count),new XElement(Ns+"formula1","0"))));
            ReviewWorkbook.Write(path,sheet,"Tolerances");
        }
        public static List<ClashToleranceChange> Read(string path,IEnumerable<ClashToleranceItem> current)
        {
            var rows=ReviewWorkbook.Read(path);
            if(rows.Count<2||rows.Count>10001)throw new InvalidOperationException("Supply 1–10,000 tolerance rows.");
            var headers=rows[0];if(Headers.Any(h=>headers.Count(v=>v==h)!=1))throw new InvalidOperationException("Export a fresh Meters-only workbook using NavPro 1.0.44 or later. Keep its original headers.");
            var live=current.ToDictionary(i=>i.Id,StringComparer.OrdinalIgnoreCase);var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var result=new List<ClashToleranceChange>();
            for(int i=1;i<rows.Count;i++)
            {
                var row=rows[i];Func<string,string> get=h=>row[headers.IndexOf(h)];
                if(!Guid.TryParse(get("Test ID"),out var id)||!seen.Add(id.ToString("D")))throw new InvalidOperationException("Invalid or duplicate test ID at workbook data row "+(i+1)+".");
                if(!live.TryGetValue(id.ToString("D"),out var item))throw new InvalidOperationException("Test not found in this document: "+get("Clash test"));
                double originalMeters=item.Tolerance*UnitConversion.ScaleFactor(item.DocumentUnits,Units.Meters);
                if(get("Format")!=Format||get("Clash test")!=item.Name||get("Current type")!=item.Type.ToString()||get("Native document units (metadata)")!=item.DocumentUnits.ToString()||get("Original tolerance (Meters)")!=originalMeters.ToString("R",CultureInfo.InvariantCulture)||get("Composite")!=(item.CompositeObjectClashing?"Enabled":"Disabled"))throw new InvalidOperationException("Exported baseline changed or was edited for '"+item.Name+"'. Export a fresh workbook.");
                if(get("Units")!="Meters")throw new InvalidOperationException("Excel tolerances must use Meters. Export a fresh workbook and keep the Units column unchanged.");
                const Units units = Units.Meters;
                if(!double.TryParse(get("New tolerance (Meters)"),NumberStyles.Float,CultureInfo.InvariantCulture,out var value))throw new InvalidOperationException("Invalid new tolerance for '"+item.Name+"'. Enter a literal numeric value in Meters.");
                Validate(value);double converted=value*UnitConversion.ScaleFactor(units,item.DocumentUnits);Validate(converted);
                // Preserve the original bit pattern for an untouched export that passed through another unit system.
                if(value==item.Tolerance*UnitConversion.ScaleFactor(item.DocumentUnits,units))converted=item.Tolerance;
                result.Add(new ClashToleranceChange(item,item.Type,converted,item.CompositeObjectClashing));
            }
            return result;
        }
        private static void Validate(double value){if(double.IsNaN(value)||double.IsInfinity(value)||value<0)throw new InvalidOperationException("Tolerance must be finite and non-negative.");}

    }
}
