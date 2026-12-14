using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml.Linq;
namespace NavPro.Backend.Services
{
    // Shared Open XML packaging and bounded literal-cell reader for review workflows.
    internal static class ReviewWorkbook
    {
        private static readonly XNamespace Ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        internal static void WriteTable(string path, string sheetName, string[] headers, IEnumerable<string[]> values, int editableColumn, int maxRows=10000)
        {
            var data=values.ToList();
            if(data.Count==0||data.Count>maxRows)throw new InvalidOperationException("Export 1–"+maxRows.ToString("N0")+" review rows.");
            var rows=new List<XElement>{new XElement(Ns+"row",new XAttribute("r",1),headers.Select((h,i)=>Cell(i,1,h,1)))};
            foreach(var row in data)
            {int index=rows.Count+1;rows.Add(new XElement(Ns+"row",new XAttribute("r",index),row.Select((v,i)=>Cell(i,index,v,i==editableColumn?2:0))));}
            var sheet=new XElement(Ns+"worksheet",
                new XElement(Ns+"sheetViews",new XElement(Ns+"sheetView",new XAttribute("workbookViewId",0),new XElement(Ns+"pane",new XAttribute("ySplit",1),new XAttribute("topLeftCell","A2"),new XAttribute("activePane","bottomLeft"),new XAttribute("state","frozen")))),
                new XElement(Ns+"cols",headers.Select((h,i)=>new XElement(Ns+"col",new XAttribute("min",i+1),new XAttribute("max",i+1),new XAttribute("width",i==editableColumn?60:42),new XAttribute("customWidth",1)))),
                new XElement(Ns+"sheetData",rows),new XElement(Ns+"autoFilter",new XAttribute("ref","A1:"+(char)('A'+headers.Length-1)+rows.Count)));
            Write(path,sheet,sheetName);
        }
        internal static void Write(string path, XElement sheet, string sheetName)
        {
            string full=Path.GetFullPath(path),temp=full+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                using(var stream=File.Create(temp))using(var zip=new ZipArchive(stream,ZipArchiveMode.Create))
                {
                    Add(zip,"[Content_Types].xml","<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/></Types>");
                    Add(zip,"_rels/.rels","<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
                    Add(zip,"xl/workbook.xml","<workbook xmlns=\""+Ns+"\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\""+sheetName+"\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
                    Add(zip,"xl/_rels/workbook.xml.rels","<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/></Relationships>");
                    Add(zip,"xl/styles.xml","<styleSheet xmlns=\""+Ns+"\"><fonts count=\"3\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><color rgb=\"FFFFFFFF\"/><sz val=\"11\"/><name val=\"Calibri\"/></font><font><color rgb=\"FF156082\"/><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts><fills count=\"4\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill><fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF123E66\"/><bgColor indexed=\"64\"/></patternFill></fill><fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFFFF2CC\"/><bgColor indexed=\"64\"/></patternFill></fill></fills><borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders><cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs><cellXfs count=\"3\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/><xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"0\" xfId=\"0\" applyFill=\"1\" applyFont=\"1\"/><xf numFmtId=\"0\" fontId=\"2\" fillId=\"3\" borderId=\"0\" xfId=\"0\" applyFill=\"1\" applyFont=\"1\"/></cellXfs><cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles></styleSheet>");
                    Add(zip,"xl/worksheets/sheet1.xml",sheet.ToString(SaveOptions.DisableFormatting));
                }
                if(File.Exists(full))File.Replace(temp,full,null);else File.Move(temp,full);
            }
            finally{if(File.Exists(temp))File.Delete(temp);}
        }
        internal static List<List<string>> Read(string path)
        {
            if(!Path.GetExtension(path).Equals(".xlsx",StringComparison.OrdinalIgnoreCase)||new FileInfo(path).Length>10000000)throw new InvalidOperationException("Choose a NavPro .xlsx workbook smaller than 10 MB.");
            using(var stream=File.OpenRead(path))using(var zip=new ZipArchive(stream,ZipArchiveMode.Read))
                if(zip.Entries.Count>1000||zip.Entries.Sum(e=>e.Length)>150000000||zip.Entries.GroupBy(e=>e.FullName,StringComparer.Ordinal).Any(g=>g.Count()>1))throw new InvalidOperationException("Workbook package is too large or contains duplicate parts.");
            List<List<string>> rows;
            try { rows=ApprovedRuleTable.ReadWorkbook(path,100000000); }
            catch(InvalidDataException ex) { throw new InvalidOperationException("Cannot import workbook. Use literal values without formulas. "+ex.Message,ex); }
            return rows;
        }
        internal static string Fingerprint(params string[] fields)
        {using(var sha=System.Security.Cryptography.SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(string.Concat(fields.Select(s=>(s??"").Length+":"+(s??"")))))).Replace("-","");}
        internal static XElement Cell(int col,int row,string text,int style)=>new XElement(Ns+"c",new XAttribute("r",(char)('A'+col)+row.ToString(CultureInfo.InvariantCulture)),new XAttribute("s",style),new XAttribute("t","inlineStr"),new XElement(Ns+"is",new XElement(Ns+"t",new XAttribute(XNamespace.Xml+"space","preserve"),text??"")));
        private static void Add(ZipArchive zip,string name,string xml){var entry=zip.CreateEntry(name,CompressionLevel.Optimal);using(var writer=new StreamWriter(entry.Open(),new UTF8Encoding(false)))writer.Write(xml);}
    }
}
