using System;
using System.Collections.Generic;
using System.Linq;

namespace CivilPro.BatchAnnotation
{
    public static class BatchTypes
    {
        public static readonly string[] All={"Pipe Networks","Pressure Pipe Networks","Structures","Appurtenances","Fittings","Grading","Corridor","Surfaces"};
        public static bool Terrain(string type)=>type=="Corridor"||type=="Surfaces";
        public static string StyleGroup(string type,string mode)=>Terrain(type)?mode:type;
    }
    public sealed class BatchStyle
    {
        public string Key{get;set;}public string Group{get;set;}public string Name{get;set;}
        public override string ToString()=>Name;
    }
    public sealed class BatchElement
    {
        public string Key{get;set;}public string Type{get;set;}public string Name{get;set;}public string Parent{get;set;}public string Problem{get;set;}
        public override string ToString()=>Name+" — "+Parent+(string.IsNullOrEmpty(Problem)?"":" [blocked: "+Problem+"]");
    }
    public sealed class BatchCatalog
    {
        public List<BatchElement> Elements=new List<BatchElement>();public List<BatchStyle> Styles=new List<BatchStyle>();public List<string> Notes=new List<string>();public List<string> Layers=new List<string>();
    }
    public sealed class BatchOptions
    {
        public string Type,Style,CurveStyle,Marker,Layer,Mode="Spot elevation";
        public List<string> Elements=new List<string>();public double Ratio=.5,Spacing=20,OffsetX=2,OffsetY=2,DirectionDegrees=0,DuplicateTolerance=.01;
        public int Limit=1000;public bool SkipExisting=true;
        public bool AvoidOverlaps=true,ArrangeExisting=true;public double LabelGap=.5,SearchRadius=25;
        public void Validate()
        {
            if(AvoidOverlaps&&(double.IsNaN(LabelGap)||double.IsInfinity(LabelGap)||LabelGap<0||double.IsNaN(SearchRadius)||double.IsInfinity(SearchRadius)||SearchRadius<=0))throw new ArgumentException("Label gap must be finite/nonnegative; search radius must be finite/positive (model units).");
            if(!BatchTypes.All.Contains(Type)||Elements.Count==0||Elements.Distinct().Count()!=Elements.Count)throw new ArgumentException("Choose an element type and distinct checked objects.");
            if(string.IsNullOrEmpty(Style))throw new ArgumentException("Choose a compatible label style.");
            if(Type=="Grading"&&string.IsNullOrEmpty(CurveStyle))throw new ArgumentException("Choose both general line and curve label styles.");
            if(BatchTypes.Terrain(Type)&&Mode=="Spot elevation"&&string.IsNullOrEmpty(Marker))throw new ArgumentException("Choose a marker style for spot elevations.");
            if(BatchTypes.Terrain(Type)&&Mode!="Spot elevation"&&Mode!="Slope")throw new ArgumentException("Choose spot elevation or slope.");
            if(new[]{Ratio,Spacing,OffsetX,OffsetY,DirectionDegrees,DuplicateTolerance}.Any(v=>double.IsNaN(v)||double.IsInfinity(v))||Ratio<=0||Ratio>=1||Spacing<=0||DuplicateTolerance<=0||Limit<1||Limit>10000)throw new ArgumentException("Use finite values: relative position strictly between 0 and 1, positive spacing/tolerance, and batch limit 1–10000.");
        }
    }
    public sealed class BatchPlacement
    {
        public bool Include{get;set;}public string Element{get;set;}public string Name{get;set;}public string Type{get;set;}public double Ratio{get;set;}
        public double X{get;set;}public double Y{get;set;}public double Z{get;set;}public string Status{get;set;}
        public string GeometryStamp{get;set;}
        public string LayoutResult{get;set;}
        public string ExistingLabel{get;set;}public string ExistingStamp{get;set;}
        public string Action=>string.IsNullOrEmpty(ExistingLabel)?"Create new":"Rearrange existing";
        public string Identity=>Element+"|"+Type+"|"+ExistingLabel+"|"+Ratio.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+"|"+X.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+"|"+Y.ToString("R",System.Globalization.CultureInfo.InvariantCulture);
    }
    public sealed class BatchPlan
    {
        public BatchOptions Options;public List<BatchPlacement> Rows=new List<BatchPlacement>();public List<string> Notes=new List<string>();
        public string LayoutSummary;
        public string Summary=>Rows.Count(r=>r.Status=="Ready")+" ready; "+Rows.Count(r=>r.Status!="Ready")+" skipped/blocked. Preview only; drawing unchanged.";
    }
    public static class BatchPlanner
    {
        public static IEnumerable<Tuple<double,double>> Grid(double minX,double minY,double maxX,double maxY,double spacing,int limit)
        {
            if(new[]{minX,minY,maxX,maxY,spacing}.Any(v=>double.IsInfinity(v)||double.IsNaN(v))||spacing<=0||maxX<minX||maxY<minY||limit<1)throw new ArgumentException("Invalid terrain bounds or grid settings.");
            double nx=Math.Floor((maxX-minX)/spacing)+1,ny=Math.Floor((maxY-minY)/spacing)+1;
            if(nx*ny>limit)throw new InvalidOperationException("Terrain grid exceeds the batch limit. Increase spacing or select fewer surfaces; no silently truncated grid.");
            for(int i=0;i<(int)nx;i++)for(int j=0;j<(int)ny;j++)yield return Tuple.Create(minX+i*spacing,minY+j*spacing);
        }
        public static void ValidateChecked(BatchPlan plan,IList<BatchPlacement> selected)
        {
            plan.Options.Validate();if(selected.Count==0)throw new InvalidOperationException("Check at least one ready preview row.");
            if(selected.Count>plan.Options.Limit||selected.Any(r=>r.Status!="Ready"||!plan.Rows.Contains(r))||selected.Select(r=>r.Identity).Distinct().Count()!=selected.Count)throw new InvalidOperationException("Invalid/duplicate checked preview rows. Preview again.");
        }
    }
}
