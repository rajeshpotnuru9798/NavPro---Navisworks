using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
namespace CivilPro.Workflows
{
 public sealed class ImportPipeRow {public int Row;public string Name,StartNode,EndNode;public WPoint Start,End;}
 public static class NetworkWorkbookReader
 {
  static readonly XNamespace S="http://schemas.openxmlformats.org/spreadsheetml/2006/main",R="http://schemas.openxmlformats.org/officeDocument/2006/relationships",P="http://schemas.openxmlformats.org/package/2006/relationships";
  public static readonly string[] Headers={"PipeName","StartNode","EndNode","StartX","StartY","StartZ","EndX","EndY","EndZ"};
  static XDocument Xml(ZipArchive zip,string name,bool optional=false)
  {var entry=zip.GetEntry(name);if(entry==null){if(optional)return null;throw new FormatException("Workbook is missing "+name);}if(entry.Length>20000000)throw new FormatException("Workbook XML part exceeds 20 MB.");using(var stream=entry.Open())using(var reader=XmlReader.Create(stream,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=20000000}))return XDocument.Load(reader);}
  static int Column(string address){int n=0;foreach(char c in address??""){if(c<'A'||c>'Z')break;n=n*26+c-'A'+1;}return n-1;}
  public static List<ImportPipeRow> Read(string path)
  {
   if(!string.Equals(Path.GetExtension(path),".xlsx",StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Choose an .xlsx workbook, not .xls or .csv.");if(new FileInfo(path).Length>30000000)throw new ArgumentException("Workbook exceeds 30 MB.");
   using(var file=File.OpenRead(path))using(var zip=new ZipArchive(file,ZipArchiveMode.Read))
   {
    var workbook=Xml(zip,"xl/workbook.xml");var sheets=workbook.Descendants(S+"sheet").ToList();var sheet=sheets.FirstOrDefault(e=>(string)e.Attribute("name")=="Pipes")??sheets.FirstOrDefault()??throw new FormatException("No worksheet found.");string id=(string)sheet.Attribute(R+"id");var rel=Xml(zip,"xl/_rels/workbook.xml.rels").Descendants(P+"Relationship").SingleOrDefault(e=>(string)e.Attribute("Id")==id)??throw new FormatException("Worksheet relationship missing.");if((string)rel.Attribute("TargetMode")=="External")throw new FormatException("External worksheets are unsupported.");var target=new Uri(new Uri("https://xlsx.invalid/xl/"),(string)rel.Attribute("Target")).AbsolutePath.TrimStart('/');if(!target.StartsWith("xl/worksheets/",StringComparison.Ordinal))throw new FormatException("Unexpected worksheet location.");
    var shared=Xml(zip,"xl/sharedStrings.xml",true)?.Descendants(S+"si").Select(e=>string.Concat(e.Descendants(S+"t").Select(t=>t.Value))).ToArray()??new string[0];var rows=Xml(zip,target).Descendants(S+"row");Dictionary<string,int> header=null;var result=new List<ImportPipeRow>();
    foreach(var row in rows)
    {
     var values=new Dictionary<int,string>();foreach(var cell in row.Elements(S+"c")){if(cell.Element(S+"f")!=null)throw new FormatException("Formula cells are unsupported; paste values first (row "+(string)row.Attribute("r")+").");int column=Column((string)cell.Attribute("r"));if(column<0||column>1000)throw new FormatException("Invalid worksheet cell address.");string type=(string)cell.Attribute("t"),value=type=="inlineStr"?string.Concat(cell.Descendants(S+"t").Select(t=>t.Value)):cell.Element(S+"v")?.Value??"";if(type=="s"){int index;if(!int.TryParse(value,out index)||index<0||index>=shared.Length)throw new FormatException("Invalid shared string.");value=shared[index];}values[column]=value.Trim();}
     if(header==null){if(!Headers.All(h=>values.Values.Contains(h,StringComparer.OrdinalIgnoreCase)))continue;header=Headers.ToDictionary(h=>h,h=>values.Single(p=>string.Equals(p.Value,h,StringComparison.OrdinalIgnoreCase)).Key,StringComparer.OrdinalIgnoreCase);continue;}
     if(values.Values.All(string.IsNullOrWhiteSpace))continue;
     Func<string,string> text=key=>values.ContainsKey(header[key])?values[header[key]]:"";Func<string,double> number=key=>{double n;if(!double.TryParse(text(key),NumberStyles.Float,CultureInfo.InvariantCulture,out n)||!WorkflowMath.Finite(n))throw new FormatException("Invalid "+key+" at worksheet row "+(string)row.Attribute("r")+". Use decimal-point numeric values.");return n;};
     var item=new ImportPipeRow{Row=(int?)row.Attribute("r")??result.Count+1,Name=WorkflowMath.SafeName(text("PipeName")),StartNode=WorkflowMath.SafeName(text("StartNode")),EndNode=WorkflowMath.SafeName(text("EndNode")),Start=new WPoint(number("StartX"),number("StartY"),number("StartZ")),End=new WPoint(number("EndX"),number("EndY"),number("EndZ"))};if((item.End-item.Start).Length<.000001||item.StartNode==item.EndNode)throw new FormatException("Zero-length/self-loop pipe at row "+item.Row);result.Add(item);if(result.Count>1000)throw new FormatException("Import exceeds 1,000 pipes.");
    }
    if(header==null||result.Count==0)throw new FormatException("No pipe rows found. Use the supplied template with columns: "+string.Join(", ",Headers));if(result.Select(r=>r.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=result.Count)throw new FormatException("Duplicate pipe names.");var nodes=new Dictionary<string,WPoint>(StringComparer.OrdinalIgnoreCase);var geometry=new HashSet<string>();foreach(var row in result){foreach(var n in new[]{new{Key=row.StartNode,Point=row.Start},new{Key=row.EndNode,Point=row.End}}){WPoint old;if(nodes.TryGetValue(n.Key,out old)&&(old-n.Point).Length>.000001)throw new FormatException("Node "+n.Key+" has inconsistent XYZ values.");nodes[n.Key]=n.Point;}string a=row.Start.ToString(),b=row.End.ToString();if(!geometry.Add(string.CompareOrdinal(a,b)<0?a+"/"+b:b+"/"+a))throw new FormatException("Duplicate pipe geometry at row "+row.Row);}return result;
   }
  }
 }
 public sealed class IssueFile {public string Source,Relative,Stamp;}
 public static class IssuePackageFiles
 {
  public static string FileStamp(string path){var f=new FileInfo(path);if(!f.Exists)throw new FileNotFoundException("Package source is missing.",path);return f.Length+":"+f.LastWriteTimeUtc.Ticks;}
  public static string Relative(string host,string target)
  {
   host=Path.GetFullPath(host);target=Path.GetFullPath(target);if(!string.Equals(Path.GetPathRoot(host),Path.GetPathRoot(target),StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Relative paths require host and reference on the same drive/share. Use absolute paths instead.");return Uri.UnescapeDataString(new Uri(Path.GetDirectoryName(host)+Path.DirectorySeparatorChar).MakeRelativeUri(new Uri(target)).ToString()).Replace('/',Path.DirectorySeparatorChar);
  }
  public static string Publish(string parent,string name,IList<IssueFile> files,Action<string,IDictionary<string,string>> rewrite,Action<int,int> progress)
  {
   parent=Path.GetFullPath(parent);if(!Directory.Exists(parent))throw new DirectoryNotFoundException("Choose an existing issue output parent folder.");name=WorkflowMath.SafeName(name);string destination=Path.Combine(parent,name),archive=destination+".zip";if(Directory.Exists(destination)||File.Exists(destination)||File.Exists(archive))throw new IOException("Issue folder/ZIP already exists. Use another issue name/revision.");if(files==null||files.Count==0)throw new ArgumentException("Select DWG/PDF outputs first.");if(files.Select(f=>f.Relative).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=files.Count)throw new ArgumentException("Package filenames collide.");
   string token=Guid.NewGuid().ToString("N"),stage=Path.Combine(parent,".civilpro-issue-"+token),tempZip=Path.Combine(parent,".civilpro-issue-"+token+".zip");bool published=false;
   try
   {
    Directory.CreateDirectory(stage);var mapping=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);for(int i=0;i<files.Count;i++){var f=files[i];if(FileStamp(f.Source)!=f.Stamp)throw new IOException("Package source changed after preview: "+f.Source);string output=Path.GetFullPath(Path.Combine(stage,f.Relative));if(!output.StartsWith(stage+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Unsafe relative package path.");Directory.CreateDirectory(Path.GetDirectoryName(output));File.Copy(f.Source,output,false);if(FileStamp(f.Source)!=f.Stamp)throw new IOException("Package source changed during copying: "+f.Source);mapping[f.Source]=output;progress?.Invoke(i+1,files.Count);}
    if(rewrite!=null)foreach(var pair in mapping.Where(p=>string.Equals(Path.GetExtension(p.Value),".dwg",StringComparison.OrdinalIgnoreCase)))rewrite(pair.Value,mapping);
    using(var stream=new FileStream(tempZip,FileMode.CreateNew))using(var zip=new ZipArchive(stream,ZipArchiveMode.Create)){foreach(string path in Directory.GetFiles(stage,"*",SearchOption.AllDirectories)){string relative=path.Substring(stage.Length+1).Replace('\\','/');var entry=zip.CreateEntry(name+"/"+relative,CompressionLevel.Optimal);using(var input=File.OpenRead(path))using(var output=entry.Open())input.CopyTo(output);}}
    Directory.Move(stage,destination);published=true;File.Move(tempZip,archive);return archive;
   }
   catch{if(published&&Directory.Exists(destination)&&!Directory.Exists(stage))Directory.Move(destination,stage);throw;}
   finally
   {
    // Delete only the uniquely named staging directory/file owned by this operation.
    if(Path.GetFullPath(stage).StartsWith(parent+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)&&Path.GetFileName(stage)==".civilpro-issue-"+token&&Directory.Exists(stage))Directory.Delete(stage,true);
    if(Path.GetFullPath(tempZip).StartsWith(parent+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)&&Path.GetFileName(tempZip)==".civilpro-issue-"+token+".zip"&&File.Exists(tempZip))File.Delete(tempZip);
   }
  }
 }
}
