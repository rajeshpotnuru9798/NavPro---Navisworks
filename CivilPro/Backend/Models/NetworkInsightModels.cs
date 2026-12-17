using System;
using System.Collections.Generic;
using System.Threading;

namespace CivilPro.NetworkInsights
{
    public sealed class NetworkChoice
    {
        public string Key, Name, Kind; public bool Reference;
        public override string ToString()=>Kind+" / "+Name+(Reference?" [reference]":"");
    }
    public sealed class ProfileChoice
    {
        public string Key, Name, Alignment, Type;
        public override string ToString()=>string.IsNullOrEmpty(Key)?Name:Alignment+" / "+Name+" ("+Type+")";
    }
    public sealed class InsightCatalog
    {
        public string Drawing, Unit; public List<NetworkChoice> Networks=new List<NetworkChoice>();
        public List<ProfileChoice> Profiles=new List<ProfileChoice>(); public List<string> Notes=new List<string>();
    }
    public sealed class InsightRequest
    {
        public List<string> Networks=new List<string>(); public string ProfileKey;
        public int ProfileSamples=21; public double MaximumProfileOffset=1;
    }
    public sealed class InsightProgress
    {
        public string Stage; public int Done, Total; public TimeSpan Elapsed;
    }
    public sealed class UtilityRecord
    {
        public string Handle {get;set;} public string Network {get;set;} public string NetworkKind {get;set;}
        public string Kind {get;set;} public string Name {get;set;} public string Family {get;set;}
        public string Size {get;set;} public string Material {get;set;} public bool Reference {get;set;}
        public double? Length {get;set;} public string LengthBasis {get;set;}
        public double? InnerWidth {get;set;} public double? OuterHeight {get;set;}
        public double? SlopePercent {get;set;} public bool? AdverseFlow {get;set;}
        public double? MinimumCover {get;set;} public string CoverNote {get;set;}
        public string StartConnection {get;set;} public string EndConnection {get;set;}
        public int? Connections {get;set;} public string RuleSet {get;set;}
        public double? StartX {get;set;} public double? StartY {get;set;} public double? StartZ {get;set;}
        public double? EndX {get;set;} public double? EndY {get;set;} public double? EndZ {get;set;}
        public double? Rim {get;set;} public double? Sump {get;set;}
        public double? ProfileClearance {get;set;} public int ProfileChecked {get;set;} public int ProfileRequested {get;set;}
        public string ProfileNote {get;set;} public string Notes {get;set;}
        public bool IsPipe=>Kind=="Pipe";
    }
    public sealed class UtilitySnapshot
    {
        public string Drawing, Unit, Profile; public DateTime CapturedUtc;
        public List<string> SelectedNetworks=new List<string>();
        public List<UtilityRecord> Parts=new List<UtilityRecord>(); public List<string> Notes=new List<string>();
        public int FailedParts;
    }
    public sealed class ReviewCriteria
    {
        // Examples only. The dialog requires explicit project-limit confirmation.
        public double MinimumSlopePercent=.5, MaximumSlopePercent=10, MinimumCover=.9, MinimumProfileClearance=.3;
        public void Validate()
        {
            if(!InsightMath.Finite(MinimumSlopePercent)||!InsightMath.Finite(MaximumSlopePercent)||MinimumSlopePercent<0||MaximumSlopePercent<MinimumSlopePercent||!InsightMath.Finite(MinimumCover)||MinimumCover<0||!InsightMath.Finite(MinimumProfileClearance)||MinimumProfileClearance<0)
                throw new ArgumentException("Review limits must be finite and nonnegative, with maximum slope at least minimum slope.");
        }
    }
    public sealed class ReviewFinding
    {
        public string Status {get;set;} public string Check {get;set;} public string Network {get;set;}
        public string Part {get;set;} public string Handle {get;set;} public double? Actual {get;set;}
        public double? Limit {get;set;} public string Unit {get;set;} public string Details {get;set;}
    }
    public sealed class ReviewReport
    {
        public List<ReviewFinding> Findings=new List<ReviewFinding>(); public ReviewCriteria Criteria;
        public string Summary;
    }
    public enum ReportLengthUnit { Model, Metres, Feet }
    public sealed class BoqRow
    {
        public string Network {get;set;} public string NetworkKind {get;set;} public string Kind {get;set;}
        public string Family {get;set;} public string Size {get;set;} public string Material {get;set;}
        public string Source {get;set;} public int Parts {get;set;} public double? Quantity {get;set;}
        public string Unit {get;set;} public string Basis {get;set;} public string Status {get;set;}
    }
    public sealed class TakeoffReport
    {
        public List<BoqRow> Rows=new List<BoqRow>(); public double Factor;public string LengthUnit, Summary;
    }
    public interface INetworkInsightReader
    {
        InsightCatalog Inspect();
        UtilitySnapshot Read(InsightRequest request,Action<InsightProgress> progress);
    }
    public static class InsightMath
    {
        public static bool Finite(double value)=>!double.IsNaN(value)&&!double.IsInfinity(value);
        public static bool Valid(double? value)=>value.HasValue&&Finite(value.Value);
        public static void CheckCancel(CancellationToken token)=>token.ThrowIfCancellationRequested();
    }
}
