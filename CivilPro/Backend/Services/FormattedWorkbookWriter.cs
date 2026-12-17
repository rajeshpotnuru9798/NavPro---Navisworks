using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Xml;
using System.Xml.Linq;

namespace CivilPro.NetworkInsights
{
    public sealed class InsightSheet
    {
        public string Name;public string[] Headers;public double[] Widths;public List<object[]> Rows=new List<object[]>();
    }
    /// <summary>Runtime .NET exporter: no Excel installation, COM, macros or external DLL required.</summary>
    public static class FormattedWorkbookWriter
    {
        private static readonly XNamespace S="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private static readonly XNamespace R="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private static readonly XNamespace P="http://schemas.openxmlformats.org/package/2006/relationships";
        private static readonly XNamespace C="http://schemas.openxmlformats.org/package/2006/content-types";
        private static string Column(int n){string name="";for(n++;n>0;n=(n-1)/26)name=(char)('A'+(n-1)%26)+name;return name;}
        private static string Safe(string value)
        {
            if(value==null)return "n.a.";var text=new StringBuilder();
            for(int i=0;i<value.Length;i++)
            {
                char c=value[i];if(char.IsHighSurrogate(c)&&i+1<value.Length&&char.IsLowSurrogate(value[i+1])){text.Append(c);text.Append(value[++i]);}
                else text.Append(XmlConvert.IsXmlChar(c)?c:'\uFFFD');
            }
            return text.Length<=32767?text.ToString():text.ToString(0,32700)+" [truncated at Excel cell limit]";
        }
        private static XElement Cell(object value,int column,int row,int style)
        {
            string address=Column(column)+row;bool number=value is double||value is float||value is decimal||value is int||value is long;
            if(number)
            {
                double d=Convert.ToDouble(value,CultureInfo.InvariantCulture);if(!InsightMath.Finite(d))value=null;
                else return new XElement(S+"c",new XAttribute("r",address),new XAttribute("s",value is int||value is long?4:3),new XElement(S+"v",Convert.ToString(value,CultureInfo.InvariantCulture)));
            }
            // Model names are always inline strings, even when starting with =, +, - or @.
            return new XElement(S+"c",new XAttribute("r",address),new XAttribute("s",style),new XAttribute("t","inlineStr"),new XElement(S+"is",new XElement(S+"t",new XAttribute(XNamespace.Xml+"space","preserve"),Safe(value==null?null:Convert.ToString(value,CultureInfo.InvariantCulture)))));
        }
        private static XElement Sheet(InsightSheet sheet,CancellationToken token)
        {
            int columns=sheet.Headers.Length,last=Math.Max(4,sheet.Rows.Count+4);
            var rows=new XElement(S+"sheetData",new XElement(S+"row",new XAttribute("r",2),new XAttribute("ht",28),new XAttribute("customHeight",1),Cell(sheet.Name,0,2,5)));
            var header=new XElement(S+"row",new XAttribute("r",4),new XAttribute("ht",36),new XAttribute("customHeight",1));for(int i=0;i<columns;i++)header.Add(Cell(sheet.Headers[i],i,4,1));rows.Add(header);
            for(int r=0;r<sheet.Rows.Count;r++)
            {
                token.ThrowIfCancellationRequested();var values=sheet.Rows[r];if(values.Length!=columns)throw new ArgumentException("Worksheet column mismatch: "+sheet.Name);
                int lines=1;for(int c=0;c<columns;c++){string v=values[c] as string;if(v!=null)lines=Math.Max(lines,(int)Math.Ceiling(v.Length/Math.Max(8,sheet.Widths[c]-2)));}
                var row=new XElement(S+"row",new XAttribute("r",r+5),new XAttribute("ht",Math.Min(240,Math.Max(24,16*lines))),new XAttribute("customHeight",1));for(int c=0;c<columns;c++)row.Add(Cell(values[c],c,r+5,r%2==0?0:2));rows.Add(row);
            }
            var widths=new XElement(S+"cols");for(int i=0;i<columns;i++)widths.Add(new XElement(S+"col",new XAttribute("min",i+1),new XAttribute("max",i+1),new XAttribute("width",sheet.Widths[i]),new XAttribute("customWidth",1)));
            return new XElement(S+"worksheet",new XElement(S+"dimension",new XAttribute("ref","A1:"+Column(columns-1)+last)),new XElement(S+"sheetViews",new XElement(S+"sheetView",new XAttribute("workbookViewId",0),new XAttribute("showGridLines",0),new XElement(S+"pane",new XAttribute("ySplit",4),new XAttribute("topLeftCell","A5"),new XAttribute("activePane","bottomLeft"),new XAttribute("state","frozen")))),new XElement(S+"sheetFormatPr",new XAttribute("defaultRowHeight",24)),widths,rows,new XElement(S+"autoFilter",new XAttribute("ref","A4:"+Column(columns-1)+last)),new XElement(S+"pageMargins",new XAttribute("left",.3),new XAttribute("right",.3),new XAttribute("top",.5),new XAttribute("bottom",.5),new XAttribute("header",.2),new XAttribute("footer",.2)),new XElement(S+"pageSetup",new XAttribute("orientation","landscape"),new XAttribute("paperSize",9)));
        }
        private static XElement Styles()
        {
            Func<string,XElement> fill=color=>new XElement(S+"fill",new XElement(S+"patternFill",new XAttribute("patternType","solid"),new XElement(S+"fgColor",new XAttribute("rgb","FF"+color)),new XElement(S+"bgColor",new XAttribute("indexed",64))));
            Func<string,int,bool,XElement> font=(color,size,bold)=>new XElement(S+"font",bold?new XElement(S+"b"):null,new XElement(S+"sz",new XAttribute("val",size)),new XElement(S+"color",new XAttribute("rgb","FF"+color)),new XElement(S+"name",new XAttribute("val","Arial")));
            Func<int,int,int,bool,XElement> xf=(f,fillId,num,center)=>new XElement(S+"xf",new XAttribute("fontId",f),new XAttribute("fillId",fillId),new XAttribute("borderId",0),new XAttribute("numFmtId",num),new XAttribute("xfId",0),new XAttribute("applyFont",1),new XAttribute("applyFill",1),new XAttribute("applyAlignment",1),num>0?new XAttribute("applyNumberFormat",1):null,new XElement(S+"alignment",new XAttribute("vertical","center"),new XAttribute("horizontal",center?"center":num>0?"right":"left"),new XAttribute("wrapText",1)));
            return new XElement(S+"styleSheet",
                new XElement(S+"numFmts",new XAttribute("count",1),new XElement(S+"numFmt",new XAttribute("numFmtId",164),new XAttribute("formatCode","#,##0.000"))),
                new XElement(S+"fonts",new XAttribute("count",3),font("333333",10,false),font("FFFFFF",10,true),font("231EDC",16,true)),
                new XElement(S+"fills",new XAttribute("count",4),new XElement(S+"fill",new XElement(S+"patternFill",new XAttribute("patternType","none"))),new XElement(S+"fill",new XElement(S+"patternFill",new XAttribute("patternType","gray125"))),fill("231EDC"),fill("F9F9F9")),
                new XElement(S+"borders",new XAttribute("count",1),new XElement(S+"border",new XElement(S+"left"),new XElement(S+"right"),new XElement(S+"top"),new XElement(S+"bottom"),new XElement(S+"diagonal"))),
                new XElement(S+"cellStyleXfs",new XAttribute("count",1),new XElement(S+"xf",new XAttribute("fontId",0),new XAttribute("fillId",0),new XAttribute("borderId",0),new XAttribute("numFmtId",0))),
                new XElement(S+"cellXfs",new XAttribute("count",6),xf(0,0,0,false),xf(1,2,0,true),xf(0,3,0,false),xf(0,0,164,false),xf(0,0,3,false),xf(2,0,0,false)),
                new XElement(S+"cellStyles",new XAttribute("count",1),new XElement(S+"cellStyle",new XAttribute("name","Normal"),new XAttribute("xfId",0),new XAttribute("builtinId",0))));
        }
        private static void Xml(ZipArchive zip,string name,XElement content){var entry=zip.CreateEntry(name,CompressionLevel.Optimal);using(var stream=entry.Open())using(var writer=XmlWriter.Create(stream,new XmlWriterSettings{Encoding=new UTF8Encoding(false)})){new XDocument(new XDeclaration("1.0","UTF-8","yes"),content).Save(writer);}}
        public static void Write(string target,IList<InsightSheet> sheets,CancellationToken token)
        {
            if(sheets==null||sheets.Count==0||sheets.Any(s=>string.IsNullOrWhiteSpace(s.Name)||s.Name.Length>31||s.Name.IndexOfAny("[]:*?/\\".ToCharArray())>=0||s.Headers==null||s.Headers.Length==0||s.Widths==null||s.Widths.Length!=s.Headers.Length||s.Rows.Count>1048572||s.Headers.Length>16384)||sheets.Select(s=>s.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=sheets.Count)throw new ArgumentException("Invalid worksheet definitions.");
            target=Path.GetFullPath(target);if(!string.Equals(Path.GetExtension(target),".xlsx",StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Choose an .xlsx report path.");if(File.Exists(target))throw new IOException("Existing reports are not overwritten.");
            string folder=Path.GetDirectoryName(target);if(!Directory.Exists(folder))throw new DirectoryNotFoundException("Choose an existing output folder.");
            string temp=Path.Combine(folder,".civilpro-"+Guid.NewGuid().ToString("N")+".tmp");
            try
            {
                token.ThrowIfCancellationRequested();
                using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None))using(var zip=new ZipArchive(stream,ZipArchiveMode.Create))
                {
                    var types=new XElement(C+"Types",new XElement(C+"Default",new XAttribute("Extension","rels"),new XAttribute("ContentType","application/vnd.openxmlformats-package.relationships+xml")),new XElement(C+"Default",new XAttribute("Extension","xml"),new XAttribute("ContentType","application/xml")),new XElement(C+"Override",new XAttribute("PartName","/xl/workbook.xml"),new XAttribute("ContentType","application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")),new XElement(C+"Override",new XAttribute("PartName","/xl/styles.xml"),new XAttribute("ContentType","application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml")));
                    var book=new XElement(S+"workbook",new XAttribute(XNamespace.Xmlns+"r",R),new XElement(S+"sheets"));var relationships=new XElement(P+"Relationships");
                    for(int i=0;i<sheets.Count;i++)
                    {
                        types.Add(new XElement(C+"Override",new XAttribute("PartName","/xl/worksheets/sheet"+(i+1)+".xml"),new XAttribute("ContentType","application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml")));
                        book.Element(S+"sheets").Add(new XElement(S+"sheet",new XAttribute("name",sheets[i].Name),new XAttribute("sheetId",i+1),new XAttribute(R+"id","rId"+(i+1))));
                        relationships.Add(new XElement(P+"Relationship",new XAttribute("Id","rId"+(i+1)),new XAttribute("Type",R.NamespaceName+"/worksheet"),new XAttribute("Target","worksheets/sheet"+(i+1)+".xml")));Xml(zip,"xl/worksheets/sheet"+(i+1)+".xml",Sheet(sheets[i],token));
                    }
                    relationships.Add(new XElement(P+"Relationship",new XAttribute("Id","styles"),new XAttribute("Type",R.NamespaceName+"/styles"),new XAttribute("Target","styles.xml")));
                    Xml(zip,"[Content_Types].xml",types);Xml(zip,"_rels/.rels",new XElement(P+"Relationships",new XElement(P+"Relationship",new XAttribute("Id","book"),new XAttribute("Type",R.NamespaceName+"/officeDocument"),new XAttribute("Target","xl/workbook.xml"))));Xml(zip,"xl/workbook.xml",book);Xml(zip,"xl/_rels/workbook.xml.rels",relationships);Xml(zip,"xl/styles.xml",Styles());
                }
                using(var stream=File.OpenRead(temp))using(var zip=new ZipArchive(stream,ZipArchiveMode.Read))foreach(var entry in zip.Entries){token.ThrowIfCancellationRequested();using(var part=entry.Open())XDocument.Load(part);}
                token.ThrowIfCancellationRequested();File.Move(temp,target); // Atomic create-only publication; no cancellation after this boundary.
            }
            finally{if(File.Exists(temp))File.Delete(temp);} // Only this operation's exact temporary file.
        }
    }
}
