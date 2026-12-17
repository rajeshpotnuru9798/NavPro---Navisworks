using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
namespace CivilPro.Workflows
{
 public sealed partial class CivilWorkflowHost
 {
  static string ResolveReference(string host,BlockTableRecord block)
  {
   string raw=Environment.ExpandEnvironmentVariables(block.PathName??"");if(raw.Length==0)return null;string path=Path.GetFullPath(Path.IsPathRooted(raw)?raw:Path.Combine(Path.GetDirectoryName(host),raw));if(File.Exists(path))return path;
   try{var xref=block.GetXrefDatabase(false);if(xref!=null&&File.Exists(xref.Filename))return Path.GetFullPath(xref.Filename);}catch{ }return null;
  }
  static void ValidateDwg(string path)
  {using(var database=new Database(false,true)){database.ReadDwgFile(path,FileOpenMode.OpenForReadAndAllShare,true,"");database.CloseInput(true);}}
  void PreviewXrefs(Transaction tr,WorkflowPlan plan)
  {
   string folder=Path.GetFullPath(plan.Request.Text("Folder"));if(!Directory.Exists(folder))throw new DirectoryNotFoundException("Choose an existing XREF search folder.");if(plan.Request.Flag("Relative",true)&&!Path.IsPathRooted(document.Name))throw new ArgumentException("Save the host DWG to a folder before storing relative paths.");
   var files=Directory.EnumerateFiles(folder,"*.dwg",plan.Request.Flag("Recursive")?SearchOption.AllDirectories:SearchOption.TopDirectoryOnly).Take(10001).ToList();if(files.Count>10000)throw new ArgumentException("Search exceeds 10,000 DWGs; choose a narrower folder.");
   foreach(string key in plan.Request.Sources)
   {
    var block=Get<BlockTableRecord>(tr,key);var row=Row(key,block.Name,block.PathName);row.Data["OldPath"]=block.PathName;try
    {
     if(!block.IsFromExternalReference||block.IsDependent)throw new ArgumentException("Only top-level DWG XREF records may be repathed.");string file=Path.GetFileName(block.PathName);if(string.IsNullOrWhiteSpace(file))file=block.Name+".dwg";var matches=files.Where(p=>string.Equals(Path.GetFileName(p),file,StringComparison.OrdinalIgnoreCase)).ToList();if(matches.Count!=1)throw new ArgumentException(matches.Count==0?"No matching DWG filename in the search folder.":"Multiple DWGs share this filename. Narrow the search folder to disambiguate.");ValidateDwg(matches[0]);string target=plan.Request.Flag("Relative",true)?IssuePackageFiles.Relative(document.Name,matches[0]):Path.GetFullPath(matches[0]);row.After=target;row.Data["Resolved"]=matches[0];row.Data["FileStamp"]=IssuePackageFiles.FileStamp(matches[0]);row.Data["NewPath"]=target;if(string.Equals(block.PathName,target,StringComparison.OrdinalIgnoreCase)){row.Status="Unchanged";row.Include=false;}row.Details="Stored path only. Reload the reference with Civil 3D XREF controls after applying; source file is not changed.";
    }catch(Exception ex){row.Status="Blocked";row.Include=false;row.Details=ex.Message;}plan.Rows.Add(row);
   }
  }
  void ApplyXrefs(Transaction tr,WorkflowPlan plan,IList<WorkflowRow> rows)
  {foreach(var row in rows){var block=Get<BlockTableRecord>(tr,row.Key,OpenMode.ForWrite);if(block.IsDependent||!block.IsFromExternalReference||block.PathName!=row.Data["OldPath"])throw new InvalidOperationException("XREF record changed.");if(IssuePackageFiles.FileStamp(row.Data["Resolved"])!=row.Data["FileStamp"])throw new IOException("Referenced file changed after preview.");block.PathName=row.Data["NewPath"];if(block.PathName!=row.Data["NewPath"])throw new InvalidOperationException("XREF path verification failed.");}}
  void PreviewIssue(WorkflowPlan plan)
  {
   string parent=Path.GetFullPath(plan.Request.Text("Folder"));if(!Directory.Exists(parent))throw new DirectoryNotFoundException("Choose an existing package output parent folder.");string name=WorkflowMath.SafeName(plan.Request.Text("Name")),revision=WorkflowMath.SafeName(plan.Request.Text("Revision"));string issue=WorkflowMath.SafeName(name+"-"+revision);if(Directory.Exists(Path.Combine(parent,issue))||File.Exists(Path.Combine(parent,issue)+".zip"))throw new IOException("This issue name/revision already exists.");var primary=plan.Request.Text("Files").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(p=>p,StringComparer.OrdinalIgnoreCase).ToList();if(primary.Count==0||primary.Count>200)throw new ArgumentException("Choose 1–200 existing DWG/PDF output files.");var all=new HashSet<string>(primary,StringComparer.OrdinalIgnoreCase);var queue=new Queue<string>(primary.Where(p=>string.Equals(Path.GetExtension(p),".dwg",StringComparison.OrdinalIgnoreCase)));var visited=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(string path in primary){string ext=Path.GetExtension(path);if(!File.Exists(path)||(ext.ToLowerInvariant()!=".dwg"&&ext.ToLowerInvariant()!=".pdf"))throw new ArgumentException("Package inputs must be existing DWG/PDF files: "+path);}
   if(plan.Request.Flag("IncludeXrefs",true))while(queue.Count>0)
   {
    string host=queue.Dequeue();if(!visited.Add(host))continue;using(var database=new Database(false,true))
    {
     database.ReadDwgFile(host,FileOpenMode.OpenForReadAndAllShare,true,"");database.CloseInput(true);using(var tr=database.TransactionManager.StartTransaction())foreach(ObjectId id in (BlockTable)tr.GetObject(database.BlockTableId,OpenMode.ForRead))
     {var block=(BlockTableRecord)tr.GetObject(id,OpenMode.ForRead);if(!block.IsFromExternalReference||block.IsDependent)continue;string reference=ResolveReference(host,block);if(reference==null)throw new FileNotFoundException("Unresolved XREF "+block.Name+" in "+host+". Resolve it first or explicitly disable dependency collection.");if(all.Add(reference))queue.Enqueue(reference);if(all.Count>2000)throw new ArgumentException("Dependency scope exceeds 2,000 files.");}
    }
   }
   var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);foreach(string path in all.OrderBy(p=>p,StringComparer.OrdinalIgnoreCase))
   {
    string category=primary.Contains(path,StringComparer.OrdinalIgnoreCase)?Path.GetExtension(path).Equals(".pdf",StringComparison.OrdinalIgnoreCase)?"PDF":"DWG":"Xrefs";string relative=Path.Combine(category,Path.GetFileName(path));if(!names.Add(relative)){relative=Path.Combine(category,Path.GetFileNameWithoutExtension(path)+"-"+WorkflowMath.Hash(path).Substring(0,8)+Path.GetExtension(path));if(!names.Add(relative))throw new IOException("Package filename collision.");}var row=Row(path,Path.GetFileName(path),path,relative,details:"Create-only issue: "+issue+". All dependency rows must remain checked.");row.Data["FileStamp"]=IssuePackageFiles.FileStamp(path);row.Data["Relative"]=relative;row.Data["Issue"]=issue;row.Data["Role"]=primary.Contains(path,StringComparer.OrdinalIgnoreCase)?"Primary":"Dependency";plan.Rows.Add(row);
   }
   plan.Notes+="\nDWG copies may be saved in the current host DWG format when repathing collected XREFs. Underlays, raster images, fonts, plot styles and other non-DWG dependencies are not automatically collected. No source DWG is modified.";
  }
  string ApplyIssue(WorkflowPlan plan,IList<WorkflowRow> rows,Action<WorkflowProgress> progress)
  {
   if(rows.Count!=plan.Rows.Count)throw new ArgumentException("Keep all package file/dependency rows checked, or change the file selection and preview again.");var files=rows.Select(r=>new IssueFile{Source=r.Key,Relative=r.Data["Relative"],Stamp=r.Data["FileStamp"]}).ToList();Action<string,IDictionary<string,string>> rewrite=null;
   if(plan.Request.Flag("IncludeXrefs",true))rewrite=(copy,map)=>
   {
    string original=map.Single(p=>string.Equals(p.Value,copy,StringComparison.OrdinalIgnoreCase)).Key;using(var db=new Database(false,true))
    {
     db.ReadDwgFile(copy,FileOpenMode.OpenForReadAndAllShare,true,"");db.CloseInput(true);bool changed=false;using(var tr=db.TransactionManager.StartTransaction())
     {
      foreach(ObjectId id in (BlockTable)tr.GetObject(db.BlockTableId,OpenMode.ForRead)){var block=(BlockTableRecord)tr.GetObject(id,OpenMode.ForRead);if(!block.IsFromExternalReference||block.IsDependent)continue;string raw=block.PathName;if(string.IsNullOrEmpty(raw))continue;string source=Path.GetFullPath(Path.IsPathRooted(raw)?raw:Path.Combine(Path.GetDirectoryName(original),raw));string target;if(!map.TryGetValue(source,out target))throw new IOException("Cannot map a packaged XREF path: "+source+". Use explicitly resolved paths in the source DWG.");block.UpgradeOpen();block.PathName=IssuePackageFiles.Relative(copy,target);changed=true;}tr.Commit();
     }
     if(changed)db.SaveAs(copy,false,DwgVersion.Current,db.SecurityParameters);
    }
   };
   string archive=IssuePackageFiles.Publish(plan.Request.Text("Folder"),rows[0].Data["Issue"],files,rewrite,(done,total)=>Tick(progress,"Copying issue files",done,total,false));return "Issue package created: "+archive+". Original files unchanged.";
  }
 }
}

