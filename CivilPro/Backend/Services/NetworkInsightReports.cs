using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace CivilPro.NetworkInsights
{
    public static class NetworkInsightReports
    {
        private static InsightSheet Sheet(string name,string[] headers,double[] widths)=>new InsightSheet{Name=name,Headers=headers,Widths=widths};
        private static InsightSheet Summary(UtilitySnapshot data,string title)
        {
            var s=Sheet(title,new[]{"Setting / metric","Value","Unit / context"},new double[]{34,88,32});
            s.Rows.Add(new object[]{"Drawing",data.Drawing,"Current model snapshot"});s.Rows.Add(new object[]{"Captured UTC",data.CapturedUtc.ToString("o"),"UTC"});s.Rows.Add(new object[]{"Native length unit",data.Unit,"Civil drawing unit setting"});
            s.Rows.Add(new object[]{"Selected networks",string.Join("; ",data.SelectedNetworks),"Explicit selection; references labelled"});s.Rows.Add(new object[]{"Objects read",data.Parts.Count,"objects"});s.Rows.Add(new object[]{"Inventory failures",data.FailedParts,"Not a complete inventory if nonzero"});return s;
        }
        private static InsightSheet Schedule(UtilitySnapshot data,double factor,string lengthUnit)
        {
            var s=Sheet("Utility schedule",new[]{"Network","Network type","Part type","Name","Handle","Source","Family","Size / catalogue description","Civil material","Length","Length unit","Length basis","Inside width (model units)","Outside height (model units)","Start X","Start Y","Start centre Z","End X","End Y","End centre Z","Rim","Sump","Native minimum cover","Cover context","Rule set","Metadata notes"},new double[]{28,16,20,28,14,20,32,42,32,18,15,52,23,23,18,18,20,18,18,20,18,18,23,50,32,64});
            foreach(var p in data.Parts)s.Rows.Add(new object[]{p.Network,p.NetworkKind,p.Kind,p.Name,p.Handle,p.Reference?"Data reference":"Local",p.Family,p.Size,p.Material,p.Length.HasValue?(object)(p.Length.Value*factor):null,lengthUnit,p.LengthBasis,p.InnerWidth,p.OuterHeight,p.StartX,p.StartY,p.StartZ,p.EndX,p.EndY,p.EndZ,p.Rim,p.Sump,p.MinimumCover,p.CoverNote,p.RuleSet,p.Notes});return s;
        }
        private static string NewPath(string folder,string prefix)=>Path.Combine(folder,prefix+"_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss")+"_UTC_"+Guid.NewGuid().ToString("N").Substring(0,8)+".xlsx");
        public static string WriteReview(string folder,UtilitySnapshot data,ReviewReport report,InsightRequest request,CancellationToken token)
        {
            var summary=Summary(data,"Design review summary");summary.Rows.Add(new object[]{"Result",report.Summary,"Read-only; no automatic corrections"});summary.Rows.Add(new object[]{"Design profile",data.Profile??"Not selected","Longitudinal grade envelope"});
            summary.Rows.Add(new object[]{"Minimum gravity slope",report.Criteria.MinimumSlopePercent,"%"});summary.Rows.Add(new object[]{"Maximum gravity slope",report.Criteria.MaximumSlopePercent,"%"});summary.Rows.Add(new object[]{"Minimum cover",report.Criteria.MinimumCover,data.Unit});summary.Rows.Add(new object[]{"Minimum profile crown clearance",report.Criteria.MinimumProfileClearance,data.Unit});summary.Rows.Add(new object[]{"Profile samples per pipe",request.ProfileSamples,"Equal pipe-parameter intervals"});summary.Rows.Add(new object[]{"Maximum profile alignment offset",request.MaximumProfileOffset,data.Unit});
            summary.Rows.Add(new object[]{"Review scope","Confirmed project criteria, native reference-surface cover, model connectivity and sampled profile clearance. Pressure slopes are not tested as gravity slopes.","Not a full design/hydraulic certification"});summary.Rows.Add(new object[]{"Native rules","Assigned/custom Civil rules are not executed. ApplyRules can alter the model.","Explicitly not checked"});
            var findings=Sheet("Findings",new[]{"Status","Check","Network","Part","Handle","Actual","Limit","Unit","Details"},new double[]{24,28,28,30,14,18,18,16,95});foreach(var f in report.Findings)findings.Rows.Add(new object[]{f.Status,f.Check,f.Network,f.Part,f.Handle,f.Actual,f.Limit,f.Unit,f.Details});
            string path=NewPath(folder,"CivilPro_DesignReview");FormattedWorkbookWriter.Write(path,new[]{summary,findings,Schedule(data,1,data.Unit)},token);return path;
        }
        public static string WriteTakeoff(string folder,UtilitySnapshot data,TakeoffReport report,CancellationToken token)
        {
            var boq=Sheet("BOQ",new[]{"Network","Network type","Part type","Family","Size / catalogue description","Civil material","Source","Objects","Quantity","Unit","Measurement basis","Status"},new double[]{28,16,20,32,42,32,20,14,20,14,52,52});foreach(var r in report.Rows)boq.Rows.Add(new object[]{r.Network,r.NetworkKind,r.Kind,r.Family,r.Size,r.Material,r.Source,r.Parts,r.Quantity,r.Unit,r.Basis,r.Status});
            var notes=Summary(data,"Takeoff scope");notes.Rows.Add(new object[]{"Result",report.Summary,"Static model snapshot, not a priced estimate"});notes.Rows.Add(new object[]{"Reported length unit",report.LengthUnit,"Only length quantity is converted"});notes.Rows.Add(new object[]{"Native length conversion factor",report.Factor,"Native length × factor"});notes.Rows.Add(new object[]{"Dimensions / coordinates / elevations","Remain in native model units in Utility schedule.",data.Unit});notes.Rows.Add(new object[]{"Quantity definitions","Gravity: Pipe.Length3D. Pressure: Length3DCenterToCenter. Structures/fittings/appurtenances: existing object count. No excavation, bedding, reinforcement, wastage, deductions or rates inferred.","Different quantity units are not added together"});
            notes.Rows.Add(new object[]{"Foot definitions","Reported ft means international feet (0.3048 m); native US survey ft uses 1200/3937 m. Model-unit output retains its original foot definition.","Civil UnitZoneSettings"});
            foreach(var note in data.Notes)notes.Rows.Add(new object[]{"Inventory warning",note,"Incomplete / not quantified"});
            string path=NewPath(folder,"CivilPro_QuantityTakeoff");FormattedWorkbookWriter.Write(path,new[]{boq,Schedule(data,report.Factor,report.LengthUnit),notes},token);return path;
        }
    }
}
