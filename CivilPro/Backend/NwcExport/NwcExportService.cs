using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using CadApp=Autodesk.AutoCAD.ApplicationServices.Application;
using CadException=Autodesk.AutoCAD.Runtime.Exception;
namespace CivilPro.NwcExport
{
 public sealed class NwcExportService
 {
  static NwcItem Item(Entity entity)
  {var hierarchy=new List<string>();for(Type t=entity.GetType();t!=null;t=t.BaseType)hierarchy.Add(t.FullName=="Autodesk.Civil.DatabaseServices.Entity"?"CivilEntity":t.Name);return new NwcItem{Handle=entity.Handle.ToString(),Category=NwcPolicy.Category(hierarchy),Type=entity.GetType().Name,Layer=entity.Layer};}
  static bool Eligible(Entity entity,ObjectId model)=>entity!=null&&!entity.IsErased&&entity.OwnerId==model&&!(entity is ProxyEntity)&&!(entity is Viewport);
  public IList<NwcItem> Inspect(Document doc)
  {var list=new List<NwcItem>();using(doc.LockDocument())using(var tr=doc.Database.TransactionManager.StartTransaction()){var space=(BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database),OpenMode.ForRead);foreach(ObjectId id in space){var entity=tr.GetObject(id,OpenMode.ForRead,false) as Entity;if(Eligible(entity,space.ObjectId))list.Add(Item(entity));}}return list;}
  public IList<NwcItem> Select(Document doc,IntPtr owner,ISet<string> categories,bool all)
  {
   if(categories.Count==0)throw new ArgumentException("Check at least one element type.");if(all)return NwcPolicy.Filter(Inspect(doc),categories);
   using(var interaction=doc.Editor.StartUserInteraction(owner))
   {
    var result=doc.Editor.GetSelection(new PromptSelectionOptions{MessageForAdding="\nSelect model-space elements for NWC Export (checked types only): ",AllowDuplicates=false});if(result.Status!=PromptStatus.OK)return null;
    var list=new List<NwcItem>();using(doc.LockDocument())using(var tr=doc.Database.TransactionManager.StartTransaction()){ObjectId model=SymbolUtilityServices.GetBlockModelSpaceId(doc.Database);foreach(ObjectId id in result.Value.GetObjectIds()){var entity=tr.GetObject(id,OpenMode.ForRead,false) as Entity;if(Eligible(entity,model))list.Add(Item(entity));}}var filtered=NwcPolicy.Filter(list,categories);doc.Editor.WriteMessage("\n[CivilPro] NWC Export: {0} matching objects retained from {1} picked. Other types, paper-space and proxy entities excluded.\n",filtered.Count,result.Value.Count);return filtered;
   }
  }
  static void Stage(Document source,IList<NwcItem> items,string path)
  {
   using(source.LockDocument())using(var tr=source.Database.TransactionManager.StartTransaction())using(var target=new Database(true,true))
   {
    ObjectId sourceModel=SymbolUtilityServices.GetBlockModelSpaceId(source.Database);var ids=new ObjectIdCollection();foreach(var item in items){ObjectId id=source.Database.GetObjectId(false,new Handle(Convert.ToInt64(item.Handle,16)),0);var entity=tr.GetObject(id,OpenMode.ForRead,false) as Entity;if(!Eligible(entity,sourceModel)||Item(entity).Category!=item.Category)throw new InvalidOperationException("Selection changed or no longer belongs to model space. Pick objects again.");ids.Add(id);}
    ObjectId targetModel=SymbolUtilityServices.GetBlockModelSpaceId(target);using(var map=new IdMapping())
    {
     source.Database.WblockCloneObjects(ids,targetModel,map,DuplicateRecordCloning.Replace,false);var expected=new List<string>();foreach(ObjectId id in ids){var pair=map[id];if(!pair.IsCloned||pair.Value.IsNull)throw new InvalidOperationException("A selected element could not be copied for NWC conversion. No export created.");expected.Add(pair.Value.Handle.ToString());}
     using(var check=target.TransactionManager.StartTransaction())
     {
      var model=(BlockTableRecord)check.GetObject(targetModel,OpenMode.ForRead);NwcPolicy.VerifyScope(expected,model.Cast<ObjectId>().Select(x=>x.Handle.ToString()));
      // Absolute XREF paths keep whole selected insertions resolvable from the temporary folder.
      foreach(ObjectId id in (BlockTable)check.GetObject(target.BlockTableId,OpenMode.ForRead)){var block=(BlockTableRecord)check.GetObject(id,OpenMode.ForRead);if(!block.IsFromExternalReference||block.IsDependent)continue;if(block.IsUnloaded)throw new InvalidOperationException("Reload the selected XREF insertion before exporting it.");string raw=block.PathName;if(!Path.IsPathRooted(raw)){if(string.IsNullOrWhiteSpace(source.Database.Filename))throw new InvalidOperationException("Save the source drawing before exporting a relative XREF insertion.");raw=Path.Combine(Path.GetDirectoryName(source.Database.Filename),raw);}raw=Path.GetFullPath(raw);if(!File.Exists(raw))throw new FileNotFoundException("Resolve the selected XREF before exporting it.",raw);block.UpgradeOpen();block.PathName=raw;}
      check.Commit();
     }
    }
    target.Insunits=source.Database.Insunits;target.SaveAs(path,DwgVersion.Current);
   }
  }
  public async Task Export(Document source,IList<NwcItem> items,string output,Action<string> progress=null)
  {
   if(items==null||items.Count==0)throw new ArgumentException("Select at least one object.");if(items.Select(x=>x.Handle).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=items.Count)throw new ArgumentException("Duplicate selected handles.");
   output=NwcPolicy.Output(Path.GetDirectoryName(output),Path.GetFileName(output));var watch=Stopwatch.StartNew();Document temporary=null;string owned=Path.Combine(Path.GetTempPath(),"CivilPro-Nwc-"+Guid.NewGuid().ToString("N"));string pending=Path.Combine(Path.GetDirectoryName(output),".CivilPro-"+Guid.NewGuid().ToString("N")+".nwc");var manager=CadApp.DocumentManager;bool closed=false;
   Directory.CreateDirectory(owned);
   try
   {
    source.Editor.WriteMessage("\n[CivilPro] NWC Export: preparing {0} selected objects. Native progress/remaining time is indeterminate.\n",items.Count);
    progress?.Invoke("Copying selected elements and checking export scope");
    string drawing=Path.Combine(owned,Path.GetFileNameWithoutExtension(output)+".dwg");Stage(source,items,drawing);temporary=manager.Open(drawing,false);manager.MdiActiveDocument=temporary;
    progress?.Invoke("Exporting NWC with Autodesk Navisworks exporter");
    System.Exception conversionError=null;
    await manager.ExecuteInCommandContextAsync(async unused=>
    {
     object fileDia=null,cmdDia=null;
     try{fileDia=CadApp.GetSystemVariable("FILEDIA");cmdDia=CadApp.GetSystemVariable("CMDDIA");CadApp.SetSystemVariable("FILEDIA",0);CadApp.SetSystemVariable("CMDDIA",0);temporary.Editor.WriteMessage("\n[CivilPro] Converting temporary selection drawing with Autodesk NWCOUT. Native conversion cannot safely be interrupted by CivilPro.\n");await temporary.Editor.CommandAsync("_NWCOUT",pending);}
     catch(System.Exception ex){conversionError=ex;}
     finally{try{if(fileDia!=null)CadApp.SetSystemVariable("FILEDIA",fileDia);if(cmdDia!=null)CadApp.SetSystemVariable("CMDDIA",cmdDia);}catch(System.Exception ex){conversionError=conversionError??ex;}}
    },null);
    if(conversionError!=null)throw new InvalidOperationException("Autodesk NWC conversion did not complete: "+conversionError.Message,conversionError);
    if(!File.Exists(pending)||new FileInfo(pending).Length==0)throw new IOException("Autodesk NWCOUT did not create a non-empty NWC file. Verify the matching Autodesk Navisworks NWC Export Utility is enabled, review the command history and exporter settings, then retry.");
    progress?.Invoke("Verifying output and restoring source drawing");
    temporary.CloseAndDiscard();closed=true;temporary=null;manager.MdiActiveDocument=source;
    File.Move(pending,output);source.Editor.WriteMessage("\n[CivilPro] NWC Export completed: {0}\nSelected objects: {1} | Elapsed: {2:g}. Source drawing not saved or modified. Inspect the NWC in Navisworks to confirm converted geometry.\n",output,items.Count,watch.Elapsed);
   }
   finally
   {
    if(temporary!=null){try{temporary.CloseAndDiscard();closed=true;}catch{source.Editor.WriteMessage("\n[CivilPro] Temporary selection drawing remains open; close it without saving. Working folder: {0}\n",owned);}}
    try{manager.MdiActiveDocument=source;}catch{ }
    // Only delete the exact GUID-owned files/folder. Never delete a user output or an open document's files.
    if(File.Exists(pending))try{File.Delete(pending);}catch{ }
    if(temporary==null||closed)try{Directory.Delete(owned,true);}catch{source.Editor.WriteMessage("\n[CivilPro] Temporary export files retained at {0}\n",owned);}
   }
  }
 }
}


