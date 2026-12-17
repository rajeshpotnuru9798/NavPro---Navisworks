using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace CivilPro.NetworkInsights
{
    public static class DesignReviewEngine
    {
        public static ReviewReport Analyze(UtilitySnapshot data,ReviewCriteria limits,CancellationToken token)
        {
            if(data==null)throw new ArgumentNullException(nameof(data));limits.Validate();
            var report=new ReviewReport{Criteria=limits};
            foreach(var part in data.Parts)
            {
                token.ThrowIfCancellationRequested();
                Action<string,string,double?,double?,string,string> add=(status,check,actual,limit,unit,detail)=>report.Findings.Add(new ReviewFinding{Status=status,Check=check,Actual=actual,Limit=limit,Unit=unit,Details=detail,Network=part.Network,Part=part.Name,Handle=part.Handle});
                if(part.IsPipe)
                {
                    if(part.NetworkKind=="Gravity")
                    {
                        if(!InsightMath.Valid(part.SlopePercent))add("Not checked","Slope",null,null,"%","Slope could not be read.");
                        else if(part.SlopePercent<limits.MinimumSlopePercent||part.SlopePercent>limits.MaximumSlopePercent)add("Violation","Slope",part.SlopePercent,part.SlopePercent<limits.MinimumSlopePercent?limits.MinimumSlopePercent:limits.MaximumSlopePercent,"%","Outside confirmed project slope range.");
                        else add("Within limits","Slope",part.SlopePercent,null,"%","Within confirmed project slope range.");
                        if(part.AdverseFlow==true)add("Violation","Flow direction",null,null,"","Pipe centreline rises in its assigned flow direction.");
                        if(!part.AdverseFlow.HasValue)add("Not checked","Flow direction",null,null,"","Assigned flow direction or endpoint levels unavailable/bidirectional.");
                    }
                    // An uphill pressure pipe is not an erroneous gravity slope.
                    if(!InsightMath.Valid(part.MinimumCover))add("Not checked","Cover",null,limits.MinimumCover,data.Unit,part.CoverNote??"Valid reference-surface cover unavailable.");
                    else add(part.MinimumCover<limits.MinimumCover?"Violation":"Within limits","Cover",part.MinimumCover,limits.MinimumCover,data.Unit,"Native minimum cover against the pipe's reference surface.");
                    if(part.StartConnection==null||part.EndConnection==null)add("Not checked","Connections",null,null,"","One or more connection IDs could not be read.");
                    else if(part.StartConnection.Length==0||part.EndConnection.Length==0)add("Review","Missing structure / open end",null,null,"",part.NetworkKind=="Gravity"?"A pipe end has no valid connected structure; confirm whether an outfall is intentional.":"An open pressure connection was found; a gravity manhole is not required for every pressure pipe.");
                    else add("Within limits","Connections",null,null,"","Both pipe ends have valid connected objects; hydraulic correctness not assessed.");
                    if(part.ProfileChecked==part.ProfileRequested&&part.ProfileChecked>0&&InsightMath.Valid(part.ProfileClearance))
                        add(part.ProfileClearance<limits.MinimumProfileClearance?"Violation":"Within sampled limits","Design profile",part.ProfileClearance,limits.MinimumProfileClearance,data.Unit,"Minimum sampled profile-to-pipe-crown clearance. "+part.ProfileNote);
                    else
                    {
                        // Partial samples can reveal a violation, but can never certify a pass.
                        if(InsightMath.Valid(part.ProfileClearance)&&part.ProfileClearance<limits.MinimumProfileClearance)add("Violation","Design profile",part.ProfileClearance,limits.MinimumProfileClearance,data.Unit,"Violation among available samples; coverage incomplete. "+part.ProfileNote);
                        add("Not checked","Design profile coverage",null,null,data.Unit,part.ProfileChecked+"/"+part.ProfileRequested+" samples checked. "+part.ProfileNote);
                    }
                }
                else if(part.Kind=="Structure")
                {
                    if(part.Connections==0)add("Review","Unconnected structure",0,null,"each","No attached gravity pipes; confirm whether intentional.");
                    if(!InsightMath.Valid(part.Rim)||!InsightMath.Valid(part.Sump))add("Not checked","Structure levels",null,null,data.Unit,"Rim/sump metadata unavailable.");
                    else if(part.Rim<=part.Sump)add("Violation","Structure levels",part.Rim-part.Sump,0,data.Unit,"Rim must be above sump for a usable structure.");
                }
                if(part.NetworkKind=="Gravity"&&string.IsNullOrWhiteSpace(part.RuleSet))add("Review","Rule assignment",null,null,"","No readable rule-set assignment; project checks above are not full native rule validation.");
                if(!string.IsNullOrWhiteSpace(part.Notes))add("Not checked","Metadata",null,null,"",part.Notes);
            }
            foreach(var note in data.Notes)report.Findings.Add(new ReviewFinding{Status="Not checked",Check="Inventory / scope",Details=note});
            report.Findings.Add(new ReviewFinding{Status="Not checked",Check="Native Civil rule evaluation",Details="Assigned Civil rule sets/custom rules are not executed or certified. ApplyRules can change geometry; only the confirmed slope, cover, connectivity, structure-level and sampled profile criteria are evaluated."});
            report.Summary=data.Parts.Count+" parts reviewed; "+report.Findings.Count(f=>f.Status=="Violation")+" violations, "+report.Findings.Count(f=>f.Status=="Review")+" review items, "+report.Findings.Count(f=>f.Status=="Not checked")+" incomplete/not-checked results; "+data.FailedParts+" inventory failures. Drawing unchanged.";
            return report;
        }
    }
    public static class QuantityTakeoffEngine
    {
        public static TakeoffReport Build(UtilitySnapshot data,ReportLengthUnit target,CancellationToken token)
        {
            if(data==null)throw new ArgumentNullException(nameof(data));
            bool metres=data.Unit=="m",feet=data.Unit=="ft",survey=data.Unit=="US survey ft";
            if(target!=ReportLengthUnit.Model&&!metres&&!feet&&!survey)throw new ArgumentException("Civil drawing units are unknown. Use explicitly labelled model units; do not guess a conversion.");
            double nativeMetres=survey?1200.0/3937:feet?.3048:1;
            var report=new TakeoffReport{Factor=target==ReportLengthUnit.Model?1:target==ReportLengthUnit.Metres?nativeMetres:nativeMetres/.3048,LengthUnit=target==ReportLengthUnit.Model?data.Unit:target==ReportLengthUnit.Metres?"m":"ft"};
            var unique=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var part in data.Parts)if(string.IsNullOrEmpty(part.Handle)||!unique.Add(part.Handle))throw new ArgumentException("Duplicate or blank object handle in takeoff snapshot; refresh the model inventory.");
            // Unknown metadata is isolated by handle, not silently merged into a plausible BOQ item.
            var groups=data.Parts.Where(p=>p.Kind!="Null node").GroupBy(p=>new{p.Network,p.NetworkKind,p.Kind,p.Family,p.Size,p.Material,p.Reference,p.LengthBasis,Width=p.InnerWidth,Unknown=string.IsNullOrWhiteSpace(p.Family)||string.IsNullOrWhiteSpace(p.Size)?p.Handle:""});
            foreach(var group in groups)
            {
                token.ThrowIfCancellationRequested();var first=group.First();bool complete=!first.IsPipe||group.All(p=>InsightMath.Valid(p.Length)&&p.Length>=0);
                double? qty=complete?(first.IsPipe?group.Sum(p=>p.Length.Value)*report.Factor:group.Count()):(double?)null;
                if(qty.HasValue&&!InsightMath.Finite(qty.Value))throw new InvalidOperationException("Quantity aggregation overflow. Review the source lengths.");
                report.Rows.Add(new BoqRow{Network=first.Network,NetworkKind=first.NetworkKind,Kind=first.Kind,Family=first.Family,Size=first.Size,Material=first.Material,Source=first.Reference?"Data reference":"Local",Parts=group.Count(),Quantity=qty,Unit=first.IsPipe?report.LengthUnit:"each",Basis=first.IsPipe?first.LengthBasis:"Existing model objects",Status=!complete?"Incomplete: length unavailable":group.Any(p=>!string.IsNullOrWhiteSpace(p.Notes))?"Quantity available; metadata warnings":"Available"});
            }
            report.Rows=report.Rows.OrderBy(r=>r.NetworkKind).ThenBy(r=>r.Network).ThenBy(r=>r.Kind).ThenBy(r=>r.Family).ThenBy(r=>r.Size).ToList();
            report.Summary=data.Parts.Count+" model objects; "+report.Rows.Count+" BOQ groups; "+report.Rows.Count(r=>!r.Quantity.HasValue)+" incomplete groups; "+data.FailedParts+" unreadable parts; "+data.Parts.Count(p=>p.Kind=="Null node")+" non-physical null nodes excluded. No rates, excavation, wastage or fittings deductions inferred.";
            return report;
        }
    }
}
