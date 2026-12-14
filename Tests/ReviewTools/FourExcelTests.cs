using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Autodesk.Navisworks.Api;
using Autodesk.Navisworks.Api.Clash;
using NavPro.Backend.Core;
using NavPro.Backend.Models;
using NavPro.Backend.Services;
using NavPro.Frontend.Dialogs;
internal static partial class Program
{
    private static void FourExcelWorkflows()
    {
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xlsx");
        try
        {
            var doc=Fixture();var test=doc.Clash.TestsData.Tests.OfType<ClashTest>().Single();var leaf=test.Children.OfType<ClashResult>().First();
            var service=new ClashStatusImportService(doc);
            service.ExportWorkbook(path,new[]{test.Guid.ToString("D")});var report=service.ReadReport(path);
            Check(report.Records.Count>0&&report.FileType=="XLSX"&&report.Records[0].TestId==test.Guid.ToString("D"),"status workbook exports native test and clash identities");
            Check(service.Preview(report,new[]{"New","Active","Reviewed","Approved","Resolved"}).ReadyCount==0,"untouched status workbook requires no writes");
            string target=leaf.Status==ClashResultStatus.Approved?"Resolved":"Approved";EditReviewCell(path,"F2",target);
            report=service.ReadReport(path);var preview=service.Preview(report,new[]{target});
            Check(preview.ReadyCount==1&&doc.Clash.TestsData.EditCount==0,"mixed Excel status preview stages only changed row without writes");
            var previous=leaf.Status;leaf.Status=ClashResultStatus.Active;
            if(previous==ClashResultStatus.Active)leaf.Status=ClashResultStatus.Resolved;
            int transactions=doc.Transactions;Reject(()=>service.Apply(preview,"Excel Reviewer"),"status import revalidates stale current status before applying");
            Check(doc.Transactions==transactions,"stale status workbook opens no native transaction");leaf.Status=previous;
            Check(service.Apply(preview,"Excel Reviewer").Updated==1&&leaf.Status.ToString()==target,"status Excel applies one reviewed native result (adapter)");
            if(target=="Approved")Check(leaf.ApprovedBy=="Excel Reviewer","Excel approval records explicit approver metadata");
            service.ExportWorkbook(path);EditReviewCell(path,"F2","Unknown");Reject(()=>service.ReadReport(path),"status workbook rejects unsupported status text");
            service.ExportWorkbook(path);EditReviewCell(path,"F2","Approved",true);Reject(()=>service.ReadReport(path),"status workbook rejects formulas");
            service.ExportWorkbook(path);EditReviewCell(path,"B2",Guid.NewGuid().ToString("D"));report=service.ReadReport(path);Reject(()=>service.Preview(report,new[]{"New","Active","Reviewed","Approved","Resolved"}),"status workbook rejects unknown native clash identity");
            service.ExportWorkbook(path);EditReviewCell(path,"E2","tampered");report=service.ReadReport(path);Reject(()=>service.Preview(report,new[]{"New","Active","Reviewed","Approved","Resolved"}),"status workbook rejects edited original status");
            service.ExportWorkbook(path);EditReviewCell(path,"F2",leaf.Status==ClashResultStatus.New?"Active":"New");
            using(var dialog=new ClashStatusImportDialog(doc))
            {dialog.StageWorkbook(path);var grid=Descendants(dialog).OfType<DataGridView>().Single();Check(grid.Rows.Count>0&&Descendants(dialog).OfType<Button>().Single(b=>b.Text=="Import").Enabled,"Import Clash Status stages Excel rows in its existing confirmation workflow");}
            // Duplicate names remain distinct when IDs differ.
            var duplicate=new ClashResult{DisplayName=leaf.DisplayName,Status=leaf.Status,Item1=leaf.Item1,Item2=leaf.Item2};test.Children.Add(duplicate);
            service.ExportWorkbook(path);EditReviewCell(path,"F2",leaf.Status==ClashResultStatus.New?"Active":"New");
            Check(service.Preview(service.ReadReport(path),new[]{"New","Active","Reviewed","Approved","Resolved"}).ReadyCount==1,"workbook GUIDs distinguish clashes with identical display identities");

            using(var session=new ClashReviewSession(doc))
            {
                var snapshot=session.ReadSnapshot(new[]{test.Guid.ToString("D")});var source=snapshot.Clashes[0];
                ClashReviewWorkbook.WriteDescriptions(path,new[]{new DescriptionDraft{Source=source,Text="Excel draft & <review>"}});
                Check(ClashReviewWorkbook.ReadDescriptions(path,snapshot.Clashes).Single().Text=="Excel draft & <review>","description workbook preserves literal XML-special text");
                EditReviewCell(path,"F2","[MISSING Level]");Reject(()=>ClashReviewWorkbook.ReadDescriptions(path,snapshot.Clashes),"description import rejects unresolved missing-data markers");
                EditReviewCell(path,"F2",new string('x',2001));Reject(()=>ClashReviewWorkbook.ReadDescriptions(path,snapshot.Clashes),"description import rejects overlong text");
                EditReviewCell(path,"F2","Reviewed Excel draft");
                using(var dialog=new ClashDescriptionDialog(session))
                {
                    var field=typeof(ClashDescriptionDialog).GetField("snapshot",BindingFlags.NonPublic|BindingFlags.Instance);field.SetValue(dialog,snapshot);
                    var grid=Descendants(dialog).OfType<DataGridView>().Single();var rowIndex=grid.Rows.Add(true,source.TestName,source.Name,source.Description,"");grid.Rows[rowIndex].Tag=source;
                    int edits=doc.Clash.TestsData.EditCount;dialog.StageWorkbook(path,true);
                    Check((string)grid.Rows[0].Cells[4].Value=="Reviewed Excel draft"&&doc.Clash.TestsData.EditCount==edits,"description UI imports drafts without native mutations");
                    Check(((string)grid.Rows[0].Cells[5].Value).Contains("protected"),"imported description drafts are protected from regeneration");
                }
                source.Description+=" changed";Reject(()=>ClashReviewWorkbook.ReadDescriptions(path,snapshot.Clashes),"description baseline rejects changed original descriptions");
            }
            var definition=new SetWorkbookRow{PropertyId="Item/File",ValueKey="Identifier:001",Display="001",Name="Set_001",Matches=2,MatchMode="Typed equality",Scope="Property preview"};
            var definitions=new[]{definition};SetCreatorWorkbook.Write(path,definitions);EditReviewCell(path,"E2","Renamed_Set");
            Check(SetCreatorWorkbook.Read(path,definitions,new string[0])[definition.Id]=="Renamed_Set","SetCreator stages proposed name while preserving typed identifier value");
            EditReviewCell(path,"C2","Int32:1");Reject(()=>SetCreatorWorkbook.Read(path,definitions,new string[0]),"SetCreator rejects typed-value reinterpretation");
            SetCreatorWorkbook.Write(path,definitions);EditReviewCell(path,"E2","Bad/Name");Reject(()=>SetCreatorWorkbook.Read(path,definitions,new string[0]),"SetCreator enforces existing set naming policy");
            SetCreatorWorkbook.Write(path,definitions);definition.Matches=3;Reject(()=>SetCreatorWorkbook.Read(path,definitions,new string[0]),"SetCreator rejects changed match counts");definition.Matches=2;
            definition.Scope="File Name preview";Reject(()=>SetCreatorWorkbook.Read(path,definitions,new string[0]),"SetCreator rejects wrong preview option");definition.Scope="Property preview";
            Check(SetCreatorWorkbook.Read(path,definitions,new[]{"Set_001"}).Count==1,"SetCreator accepts existing names for the existing skip policy without replacing sets");
            var rows=Enumerable.Range(0,34662).Select(i=>new ClashStatusImportRecord{TestId=test.Guid.ToString("D"),ResultId=Guid.NewGuid().ToString("D"),TestName="Test",ClashName="Clash "+i,OriginalStatus="New",Status="New"}).ToList();
            ClashReviewWorkbook.WriteStatuses(path,rows);Check(ClashReviewWorkbook.ReadStatuses(path).Count==34662,"status workbook roundtrips 34662 clashes with bounded package reading");
            string csv=Path.ChangeExtension(path,".csv"),xml=Path.ChangeExtension(path,".xml");
            try
            {
                File.WriteAllText(csv,"Test,Clash,Status,Item A,Item B\r\nWater / Structure,Clash 0,Reviewed,Pipe,Beam\r\n");
                var legacy=service.ReadReport(csv);
                Check(legacy.Records.Single().TestId==null&&legacy.Records.Single().Status=="Reviewed","legacy dashboard CSV remains readable alongside Excel");
                File.WriteAllText(xml,"<exchange><batchtest><clashtests><clashtest name='Water / Structure'><clashresults><clashresult name='Clash 0' status='Reviewed'/></clashresults></clashtest></clashtests></batchtest></exchange>");
                legacy=service.ReadReport(xml);
                Check(legacy.Records.Single().ClashName=="Clash 0"&&legacy.Records.Single().Status=="Reviewed","legacy native Clash Detective XML remains readable alongside Excel");
                string xml2 = Path.Combine(Path.GetDirectoryName(xml), Guid.NewGuid() + ".xml");
                try {
                    File.WriteAllText(xml2,"<exchange><clashtest name='Water / Structure'><clashresults><clashresult name='Clash 0' status='Approved'/></clashresults></clashtest></exchange>");
                    var bulk = service.ReadReports(new[] { xml, xml2 });
                    Check(bulk.Records.Count == 2 && bulk.Records.Select(r => r.SourceFile).Distinct().Count() == 2, "bulk XML preserves report provenance");
                    var bulkPreview = new ClashStatusImportService(Fixture()).Preview(bulk, new[] { "Reviewed", "Approved" });
                    Check(bulkPreview.ConflictingRowsCount == 2 && bulkPreview.ReadyCount == 0, "conflicting XML statuses do not update a clash");
                } finally { if (File.Exists(xml2)) File.Delete(xml2); }
            }
            finally{if(File.Exists(csv))File.Delete(csv);if(File.Exists(xml))File.Delete(xml);}
        }
        finally{if(File.Exists(path))File.Delete(path);}
    }
}
