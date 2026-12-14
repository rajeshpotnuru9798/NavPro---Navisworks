using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using System.Xml.Linq;
using Autodesk.Navisworks.Api;
using Autodesk.Navisworks.Api.Clash;
using NavPro.Backend.Models;
using NavPro.Backend.Services;
using NavPro.Frontend.Dialogs;
internal static partial class Program
{
    private sealed class WorkbookRenameDouble:IClashRenamerService
    {
        internal readonly List<ClashRenameItem> Items=new List<ClashRenameItem>{
            new ClashRenameItem{Id=Guid.NewGuid().ToString("D"),CurrentName="A & <Water>",NewName="A & <Water>"},
            new ClashRenameItem{Id=Guid.NewGuid().ToString("D"),CurrentName="B Structure",NewName="B Structure"}};
        internal int Writes;
        public List<ClashRenameItem> ReadTests()=>Items;
        public ClashRenameResult Apply(IEnumerable<ClashRenameItem> rows){Writes++;return new ClashRenameResult();}
    }
    private static void EditReviewCell(string path,string address,string value,bool formula=false)
    {
        using(var stream=File.Open(path,FileMode.Open,FileAccess.ReadWrite))using(var zip=new ZipArchive(stream,ZipArchiveMode.Update))
        {
            var entry=zip.GetEntry("xl/worksheets/sheet1.xml");XDocument xml;
            using(var read=entry.Open())xml=XDocument.Load(read);
            XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            var cell=xml.Descendants(ns+"c").Single(c=>(string)c.Attribute("r")==address);
            cell.RemoveNodes();cell.SetAttributeValue("t","inlineStr");
            if(formula)cell.Add(new XElement(ns+"f","CONCAT(\"New\",\" name\")"));
            cell.Add(new XElement(ns+"is",new XElement(ns+"t",new XAttribute(XNamespace.Xml+"space","preserve"),value)));
            entry.Delete();using(var write=zip.CreateEntry("xl/worksheets/sheet1.xml").Open())xml.Save(write);
        }
    }
    private static void RenameMatrixWorkbooks()
    {
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xlsx");var service=new WorkbookRenameDouble();
        try
        {
            var source=service.Items;
            ClashRenameWorkbook.Write(path,source);
            Check(ClashRenameWorkbook.Read(path,source).Select(i=>i.CurrentName).SequenceEqual(source.Select(i=>i.CurrentName)),"Renamer Excel roundtrip preserves IDs and XML-special names");
            EditReviewCell(path,"C2","Renamed Water");
            var read=ClashRenameWorkbook.Read(path,source);
            Check(read[0].NewName=="Renamed Water" && read[0].Id==source[0].Id,"Renamer reads a per-test proposed name by ID");
            ClashRenameWorkbook.Write(path,source.Take(1));EditReviewCell(path,"C2"," Renamed Water ");
            using(var form=new ClashRenamerDialog(service))
            {
                var grid=Descendants(form).OfType<DataGridView>().Single();grid.Rows[1].Cells["NewName"].Value="Pending local draft";
                form.StageWorkbook(path);
                Check((string)grid.Rows[0].Cells["NewName"].Value=="Renamed Water" && Convert.ToBoolean(grid.Rows[0].Cells["Selected"].Value) && !Convert.ToBoolean(grid.Rows[1].Cells["Selected"].Value),"Renamer import trims and checks only workbook tests");
                Check((string)grid.Rows[1].Cells["NewName"].Value=="Pending local draft" && service.Writes==0,"Renamer retains unimported draft without native writes");
                EditReviewCell(path,"C2",source[1].CurrentName);Reject(()=>form.StageWorkbook(path),"Renamer rejects a conflict with an unchecked native name");
                Check((string)grid.Rows[0].Cells["NewName"].Value=="Renamed Water","failed Renamer import retains prior staged draft");
            }
            foreach(var value in new[]{"",new string('x',256),"Bad\nName"})
            {ClashRenameWorkbook.Write(path,source);EditReviewCell(path,"C2",value);Reject(()=>ClashRenameWorkbook.Read(path,source),"Renamer rejects blank/overlong/control-character Excel name");}
            ClashRenameWorkbook.Write(path,source);EditReviewCell(path,"C2","New",true);Reject(()=>ClashRenameWorkbook.Read(path,source),"Renamer rejects formula cells");
            ClashRenameWorkbook.Write(path,source);EditReviewCell(path,"A3",source[0].Id);Reject(()=>ClashRenameWorkbook.Read(path,source),"Renamer rejects duplicate IDs");
            ClashRenameWorkbook.Write(path,source);EditReviewCell(path,"A2",Guid.NewGuid().ToString("D"));Reject(()=>ClashRenameWorkbook.Read(path,source),"Renamer rejects missing test IDs");
            ClashRenameWorkbook.Write(path,source);source[0].CurrentName="External rename";Reject(()=>ClashRenameWorkbook.Read(path,source),"Renamer rejects stale native names");source[0].CurrentName="A & <Water>";
            ClashRenameWorkbook.Write(path,source);EditReviewCell(path,"C2","Same");EditReviewCell(path,"C3","same");Reject(()=>ClashRenameWorkbook.Read(path,source),"Renamer rejects case-insensitive duplicate targets");
            EditReviewCell(path,"C2",source[1].CurrentName);EditReviewCell(path,"C3",source[0].CurrentName);
            Check(ClashRenameWorkbook.Read(path,source).Count==2,"Renamer allows a unique two-name swap in its staged plan");
            var nativeDoc=Fixture(); var nativeService=new ClashRenamerService(nativeDoc); var nativeRows=nativeService.ReadTests();
            var nativeTest=nativeDoc.Clash.TestsData.Tests.OfType<ClashTest>().Single();var children=nativeTest.Children.ToArray();
            ClashRenameWorkbook.Write(path,nativeRows);EditReviewCell(path,"C2","Excel adapter rename");
            nativeService.Apply(ClashRenameWorkbook.Read(path,nativeService.ReadTests()));
            Check(nativeTest.DisplayName=="Excel adapter rename" && children.SequenceEqual(nativeTest.Children),"Renamer workbook-to-native adapter preserves child results");

            var a=new ClashSetChoice{Set=new SelectionSet(),SourceKind="Set",Name="Water",Path="Utilities/Water",ItemCount=2};
            var b=new ClashSetChoice{Set=new SelectionSet(),SourceKind="Set",Name="Structure",Path="Structure",ItemCount=3};
            var pair=new ClashMatrixPair{A=a,B=b,TestName="Water vs Structure",Type=ClashTestType.Clearance,Tolerance=1,PrimitiveTypesA=PrimitiveTypes.Triangles,PrimitiveTypesB=PrimitiveTypes.Lines,CompositeObjectClashing=true,SelfIntersect=true,Validation="Ready"};
            var plan=new[]{pair};
            ClashMatrixWorkbook.Write(path,plan,Units.Feet);
            Check(ApprovedRuleTable.ReadWorkbook(path)[1][5]=="0.3048","matrix Excel tolerance metadata always uses Meters");
            EditReviewCell(path,"D2","New Matrix Name");
            var imported=ClashMatrixWorkbook.Read(path,plan,Units.Feet,new string[0]);
            Check(imported[0].TestName=="New Matrix Name" && pair.TestName=="Water vs Structure","matrix import clones proposed names without changing original preview");
            Check(imported[0].A==a && imported[0].B==b && imported[0].Tolerance==1 && imported[0].Type==ClashTestType.Clearance && imported[0].PrimitiveTypesB==PrimitiveTypes.Lines && imported[0].SelfIntersect && imported[0].CompositeObjectClashing,"matrix import preserves native sources type tolerance and geometry settings");
            Reject(()=>ClashRenameWorkbook.Read(path,source),"Renamer rejects a Matrix workbook without altering tests");
            Reject(()=>ClashMatrixWorkbook.Write(path,new[]{pair,pair},Units.Feet),"matrix export rejects ambiguous source pairs");
            Reject(()=>ClashMatrixWorkbook.Read(path,plan,Units.Feet,new[]{"new matrix name"}),"matrix rejects conflicts with existing test names");
            pair.Tolerance=2;Reject(()=>ClashMatrixWorkbook.Read(path,plan,Units.Feet,new string[0]),"matrix rejects changed preview profile");pair.Tolerance=1;
            EditReviewCell(path,"B2","Other source");Reject(()=>ClashMatrixWorkbook.Read(path,plan,Units.Feet,new string[0]),"matrix rejects edited source metadata");
            ClashMatrixWorkbook.Write(path,plan,Units.Feet);EditReviewCell(path,"D2","New",true);Reject(()=>ClashMatrixWorkbook.Read(path,plan,Units.Feet,new string[0]),"matrix rejects formulas");
            ClashMatrixWorkbook.Write(path,plan,Units.Feet);EditReviewCell(path,"D2","");Reject(()=>ClashMatrixWorkbook.Read(path,plan,Units.Feet,new string[0]),"matrix rejects blank names");
            ClashMatrixWorkbook.Write(path,plan,Units.Feet);EditReviewCell(path,"A2","unknown");Reject(()=>ClashMatrixWorkbook.Read(path,plan,Units.Feet,new string[0]),"matrix rejects unknown pair identities");
            Reject(()=>ClashMatrixWorkbook.Read(path,new ClashMatrixPair[0],Units.Feet,new string[0]),"matrix requires an eligible current preview");
            ClashMatrixWorkbook.Write(path,plan,Units.Feet);EditReviewCell(path,"D2","Imported matrix name");
            ClashMatrixService.Available=new List<ClashSetChoice>{a,b};
            var doc=new Document { Units=Units.Feet };
            using(var form=new ClashMatrixDialog(doc))
            {
                a.Set.TestItemCount=2;b.Set.TestItemCount=3;
                var chooseA=(CheckedListBox)typeof(ClashMatrixDialog).GetField("sideA",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(form);
                var chooseB=(CheckedListBox)typeof(ClashMatrixDialog).GetField("sideB",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(form);
                chooseA.Items.Add(a,true);chooseB.Items.Add(b,true);
                typeof(ClashMatrixDialog).GetField("plan",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(form,new List<ClashMatrixPair>{pair});
                form.StageWorkbook(path);
                var grid=Descendants(form).OfType<DataGridView>().Single();
                Check(grid.Rows.Count==1 && (string)grid.Rows[0].Cells["Test"].Value=="Imported matrix name" && !doc.Clash.TestsData.Tests.Any(),"matrix UI stages imported names without creating native tests");
                var buttons=Descendants(form).OfType<Button>().Where(x=>x.Text=="Preview matrix"||x.Text=="Export Excel"||x.Text=="Import Excel"||x.Text=="Create previewed tests").ToList();
                Check(buttons.Select(x=>x.Text).SequenceEqual(new[]{"Preview matrix","Export Excel","Import Excel","Create previewed tests"}),"matrix Excel buttons are between preview and create");
                Check(buttons.Skip(1).All(x=>x.Enabled),"matrix staged names enable Excel actions and reviewed creation");
                var task=(System.Threading.Tasks.Task)typeof(ClashMatrixDialog).GetMethod("PreviewMatrix",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(form,null);
                var watch=System.Diagnostics.Stopwatch.StartNew();
                while(!task.IsCompleted&&watch.ElapsedMilliseconds<5000){System.Windows.Forms.Application.DoEvents();System.Threading.Thread.Sleep(5);}
                Check(task.IsCompleted,"matrix re-preview completes in detached UI fixture");task.GetAwaiter().GetResult();
                Check((string)grid.Rows[0].Cells["Test"].Value=="Imported matrix name","matrix re-preview preserves Excel proposed names");
            }
            var c=new ClashSetChoice{Set=new SelectionSet{TestItemCount=4},SourceKind="Set",Name="Telecom",Path="Utilities/Telecom",ItemCount=4};
            var second=new ClashMatrixPair{A=a,B=c,TestName="Water vs Telecom",Type=pair.Type,Tolerance=pair.Tolerance,Validation="Ready"};
            ClashMatrixWorkbook.Write(path,new[]{pair,second},Units.Feet);EditReviewCell(path,"D2","A Excel imported");EditReviewCell(path,"D3","Z Excel imported");
            ConvertToExcelSharedStrings(path);
            ClashMatrixService.Available.Add(c);
            using(var form=new ClashMatrixDialog(doc))
            {
                typeof(ClashMatrixDialog).GetField("plan",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(form,new List<ClashMatrixPair>{pair,second});
                form.StageWorkbook(path);
                var grid=Descendants(form).OfType<DataGridView>().Single();
                Check(grid.Rows.Cast<DataGridViewRow>().Select(r=>(string)r.Cells["Test"].Value).SequenceEqual(new[]{"A Excel imported","Z Excel imported"}),"matrix UI imports Excel shared-string names for every pair");
                Check(grid.CurrentCell.OwningColumn.Name=="Test"&&grid.Rows.Cast<DataGridViewRow>().All(r=>r.Cells["Test"].Style.BackColor==NavPro.Frontend.Ui.DialogTheme.Selection),"matrix import focuses proposed names and highlights updated cells");
                grid.Sort(grid.Columns["Test"],System.ComponentModel.ListSortDirection.Descending);
                var editedPair=(ClashMatrixPair)grid.Rows[0].Tag;
                var currentPlan=(List<ClashMatrixPair>)typeof(ClashMatrixDialog).GetField("plan",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(form);
                var untouched=currentPlan.Single(p=>!ReferenceEquals(p,editedPair));string originalName=untouched.TestName;
                grid.Rows[0].Cells["Test"].Value="Edited after sorting";
                typeof(ClashMatrixDialog).GetMethod("ApplyEditedName",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(form,new object[]{0});
                Check(editedPair.TestName=="Edited after sorting"&&untouched.TestName==originalName,"sorted matrix edits update the tagged pair instead of the row index");
                form.StageWorkbook(path);
                Check(grid.Rows.Cast<DataGridViewRow>().All(r=>((ClashMatrixPair)r.Tag).TestName==(string)r.Cells["Test"].Value),"matrix reimport replaces sorted rows without stale edit events overwriting imported names");
                form.StageWorkbook(path);
                Check(Descendants(form).OfType<Label>().Any(l=>l.Text.StartsWith("No different names found.")),"unchanged matrix workbook reports no changed names instead of misleading success");
                var oldNames=grid.Rows.Cast<DataGridViewRow>().Select(r=>(string)r.Cells["Test"].Value).ToArray();
                EditReviewCell(path,"D2","");Reject(()=>form.StageWorkbook(path),"matrix UI rejects invalid Excel names before changing its preview");
                Check(grid.Rows.Cast<DataGridViewRow>().Select(r=>(string)r.Cells["Test"].Value).SequenceEqual(oldNames),"rejected matrix import retains all previous proposed names");
            }
        }
        finally {if(File.Exists(path))File.Delete(path);}
    }
    private static void ConvertToExcelSharedStrings(string path)
    {
        using(var stream=File.Open(path,FileMode.Open,FileAccess.ReadWrite))using(var zip=new ZipArchive(stream,ZipArchiveMode.Update))
        {
            XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            var sheet=zip.GetEntry("xl/worksheets/sheet1.xml");XDocument xml;using(var read=sheet.Open())xml=XDocument.Load(read);
            var strings=new List<string>();
            foreach(var cell in xml.Descendants(ns+"c"))
            {string value=string.Concat(cell.Descendants(ns+"t").Select(t=>t.Value));int index=strings.IndexOf(value);if(index<0){index=strings.Count;strings.Add(value);}cell.RemoveNodes();cell.SetAttributeValue("t","s");cell.Add(new XElement(ns+"v",index));}
            sheet.Delete();using(var write=zip.CreateEntry("xl/worksheets/sheet1.xml").Open())xml.Save(write);
            using(var write=zip.CreateEntry("xl/sharedStrings.xml").Open())new XDocument(new XElement(ns+"sst",strings.Select(s=>new XElement(ns+"si",new XElement(ns+"t",s))))).Save(write);
        }
    }
}
