using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
namespace CivilPro.Workflows
{
 public sealed class RenameItem {public string Key,Type,Scope,Name,Style,ReadOnlyReason;}
 public static class SmartRenamePolicy
 {
  public const string Existing="Existing object name",AssignedStyle="Assigned style name",AllTypes="All named Civil objects";
  public static string Replace(string value,string find,string replace,bool matchCase)
  {if(string.IsNullOrEmpty(find))return value;var result=new StringBuilder();int start=0,index;while((index=value.IndexOf(find,start,matchCase?StringComparison.Ordinal:StringComparison.OrdinalIgnoreCase))>=0){result.Append(value,start,index-start).Append(replace);start=index+find.Length;}return result.Append(value,start,value.Length-start).ToString();}
  static string Slot(string scope,string name)=>scope+"\0"+name;
  public static List<WorkflowRow> Preview(IList<RenameItem> all,WorkflowRequest request)
  {
   string mode=request.Text("NameSource",Existing);if(mode!=Existing&&mode!=AssignedStyle)throw new ArgumentException("Choose an existing-name or assigned-style naming source.");string type=request.Text("ObjectType",AllTypes);if(all.GroupBy(x=>x.Key).Any(g=>g.Count()>1))throw new ArgumentException("Duplicate inventory identities.");var lookup=all.ToDictionary(x=>x.Key,StringComparer.OrdinalIgnoreCase);var rows=new List<WorkflowRow>();
   foreach(string key in request.Sources){RenameItem item;if(!lookup.TryGetValue(key,out item)){rows.Add(new WorkflowRow{Key=key,Name=key,Status="Blocked",Include=false,Details="Object is no longer in the named-object inventory."});continue;}var row=new WorkflowRow{Key=key,Name=item.Name,Before=item.Name,ObjectType=item.Type,Style=item.Style,Details="Object name only. Style definition, geometry and numbering properties are retained."};row.Data["Scope"]=item.Scope;row.Data["Style"]=item.Style??"";row.Data["Type"]=item.Type;row.Data["Handles"]=key;
    try{if(type!=AllTypes&&type!=item.Type)throw new ArgumentException("Object is outside the selected object type.");if(!string.IsNullOrEmpty(item.ReadOnlyReason))throw new ArgumentException(item.ReadOnlyReason);string basis=mode==AssignedStyle?item.Style:item.Name;if(mode==AssignedStyle&&string.IsNullOrWhiteSpace(basis))throw new ArgumentException("No readable assigned style for this object; use existing-name mode.");string target=request.Text("Prefix")+Replace(basis??"",request.Text("Find"),request.Text("Replace"),request.Flag("MatchCase"))+request.Text("Suffix");row.After=WorkflowMath.SafeName(target);if(row.After!=target)throw new ArgumentException("The proposed name begins or ends with whitespace; edit the inputs.");row.Data["TargetName"]=row.After;if(string.Equals(row.Before,row.After,StringComparison.Ordinal)){row.Status="Unchanged";row.Include=false;}}
    catch(Exception ex){row.Status="Blocked";row.Include=false;row.Details=ex.Message;}rows.Add(row);
   }
   var moving=new HashSet<string>(rows.Where(x=>x.Ready).Select(x=>x.Key),StringComparer.OrdinalIgnoreCase);var occupied=new HashSet<string>(all.Where(x=>!moving.Contains(x.Key)).Select(x=>Slot(x.Scope,x.Name??"")),StringComparer.OrdinalIgnoreCase);
   foreach(var row in rows.Where(x=>x.Ready).OrderBy(x=>x.Data["Scope"],StringComparer.Ordinal).ThenBy(x=>x.Key,StringComparer.Ordinal)){
    string target=row.After;if(!occupied.Add(Slot(row.Data["Scope"],target))){if(!request.Flag("NumberDuplicates",true)){row.Status="Blocked";row.Include=false;row.Details="Proposed name conflicts with another object or selected row. Enable duplicate numbering or change the inputs.";occupied.Add(Slot(row.Data["Scope"],row.Before??""));continue;}int n=1;string next;do{next=target+"-"+(n++).ToString("D3");WorkflowMath.SafeName(next);}while(!occupied.Add(Slot(row.Data["Scope"],next)));row.After=next;row.Data["TargetName"]=next;row.Details+=" Duplicate result numbered automatically.";}
   }
   // A blocked row retains its original name; do not permit another row to take that name.
   var fixedNames=new HashSet<string>(all.Where(x=>!rows.Any(r=>r.Key==x.Key&&r.Ready)).Select(x=>Slot(x.Scope,x.Name??"")),StringComparer.OrdinalIgnoreCase);bool changed;do{changed=false;foreach(var row in rows.Where(x=>x.Ready))if(fixedNames.Contains(Slot(row.Data["Scope"],row.After))){row.Status="Blocked";row.Include=false;row.Details="Name is retained by an unchanged/blocked object. Adjust names and preview again.";fixedNames.Add(Slot(row.Data["Scope"],row.Before??""));changed=true;}}while(changed);
   return rows;
  }
  public static void ValidateApply(IList<RenameItem> inventory,IList<WorkflowRow> rows)
  {var keys=new HashSet<string>(rows.Select(x=>x.Key),StringComparer.OrdinalIgnoreCase);if(keys.Count!=rows.Count||rows.Any(x=>!x.Ready))throw new ArgumentException("Choose unique Ready rows.");var occupied=new HashSet<string>(inventory.Where(x=>!keys.Contains(x.Key)).Select(x=>Slot(x.Scope,x.Name??"")),StringComparer.OrdinalIgnoreCase);foreach(var row in rows){var item=inventory.SingleOrDefault(x=>x.Key==row.Key)??throw new ArgumentException("Named object is missing.");if(!string.IsNullOrEmpty(item.ReadOnlyReason)||item.Name!=row.Before||item.Scope!=row.Data["Scope"]||!occupied.Add(Slot(item.Scope,row.Data["TargetName"])))throw new ArgumentException("A checked rename conflicts with an unchecked/changed object. Preview again.");}}
 }
}
