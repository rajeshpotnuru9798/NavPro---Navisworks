using System;
using System.Collections.Generic;
using System.Linq;
using CivilPro.Models;
namespace CivilPro.Services
{
    // Detached planner: no Autodesk calls, no geometry approximation and no writes.
    public static class PressureRoutePlanner
    {
        public const double DistanceTolerance=0.000001;
        public const int MaximumSegments=2000;
        public static double Angle(RoutePoint a,RoutePoint b)=>Math.Acos(Math.Max(-1,Math.Min(1,a.Unit().Dot(b.Unit()))))*180/Math.PI;
        public static void ValidateSettings(PressureGeneratorSettings settings)
        {
            if(settings==null)throw new ArgumentException("Settings are required.");
            if(!Enum.IsDefined(typeof(PressureSourceKind),settings.SourceKind))throw new ArgumentException("Choose a supported source type.");
            if(double.IsNaN(settings.MaximumDeflectionDegrees)||double.IsInfinity(settings.MaximumDeflectionDegrees)||settings.MaximumDeflectionDegrees<0||settings.MaximumDeflectionDegrees>15)throw new ArgumentException("Maximum Deflection must be between 0 and 15 degrees; verify the selected catalog joint limit.");
            if(double.IsNaN(settings.VerticalOffset)||double.IsInfinity(settings.VerticalOffset))throw new ArgumentException("Enter a finite centreline Z offset.");
            if(double.IsNaN(settings.AlignmentElevation)||double.IsInfinity(settings.AlignmentElevation))throw new ArgumentException("Enter a finite alignment centreline elevation.");
            if(settings.CreateNetwork&&(string.IsNullOrWhiteSpace(settings.NewNetworkName)||settings.NewNetworkName.Length>128||settings.NewNetworkName.IndexOfAny(new[]{'<','>','/','\\',':',';','?','*','|','"','='})>=0))throw new ArgumentException("Enter a valid new network name (1–128 characters, without reserved punctuation).");
        }
        public static void ApplyOptions(PressureRoute route,PressureGeneratorSettings settings)
        {
            ValidateSettings(settings);var offset=new RoutePoint(0,0,settings.VerticalOffset);
            foreach(var segment in route.Segments){segment.Start=segment.Start+offset;segment.End=segment.End+offset;}
            if(settings.ReverseDirection){route.Segments.Reverse();foreach(var segment in route.Segments){var start=segment.Start;segment.Start=segment.End;segment.End=start;segment.Bulge=-segment.Bulge;}}
        }
        public static void Review(IList<PressureRoute> routes,PressureGeneratorSettings settings)
        {
            ValidateSettings(settings);if(routes==null||routes.Count==0)throw new ArgumentException("Select one or more source objects.");
            if(routes.Sum(r=>r.Segments.Count)>MaximumSegments)throw new ArgumentException("This batch exceeds 2,000 segments. Select a smaller batch.");
            var geometries=new Dictionary<string,string>(StringComparer.Ordinal);
            foreach(var route in routes)
            {
                route.BendJoints.Clear();if(!string.IsNullOrEmpty(route.Error))continue;
                try
                {
                    if(route.Segments.Count==0)throw new ArgumentException("No usable segments.");
                    var ownKeys=new List<string>();
                    for(int i=0;i<route.Segments.Count;i++)
                    {
                        var s=route.Segments[i];
                        if(!s.Start.Finite||!s.End.Finite||double.IsNaN(s.Bulge)||double.IsInfinity(s.Bulge))throw new ArgumentException("Non-finite geometry at segment "+(i+1)+".");
                        if((s.End-s.Start).Length<=DistanceTolerance)throw new ArgumentException("Zero-length segment "+(i+1)+".");
                        if(s.IsArc&&(Math.Abs(s.Start.Z-s.End.Z)>DistanceTolerance||Math.Abs(s.Bulge)>1.0000001))throw new ArgumentException("Segment "+(i+1)+": only horizontal circular arcs of at most 180° are supported; no helical approximation.");
                        string key=GeometryKey(s);string previous;
                        if(geometries.TryGetValue(key,out previous)||ownKeys.Contains(key))throw new ArgumentException("Duplicate segment "+(i+1)+" overlaps "+(previous??"this source")+".");ownKeys.Add(key);
                        if(i==0)continue;var before=route.Segments[i-1];
                        if((before.End-s.Start).Length>DistanceTolerance)throw new ArgumentException("Disconnected segments "+i+" and "+(i+1)+".");
                        double angle=Angle(before.Tangent(true),s.Tangent(false));
                        if(angle>179.9)throw new ArgumentException("U-turn at joint "+i+" is unsupported.");
                        if(angle>settings.MaximumDeflectionDegrees+0.000001)
                        {
                            if(before.IsArc||s.IsArc)throw new ArgumentException("Joint "+i+": a bend adjacent to a curve cannot be trimmed without changing the path. Provide tangent line legs.");
                            route.BendJoints.Add(i);
                        }
                    }
                    if((route.Segments[0].Start-route.Segments.Last().End).Length<=DistanceTolerance)throw new ArgumentException("Closed routes are unsupported; split at a deliberate endpoint first.");
                    foreach(string key in ownKeys)geometries.Add(key,route.Source);
                }catch(ArgumentException ex){route.Error=ex.Message;route.BendJoints.Clear();}
            }
        }
        public static string GeometryKey(PressureRouteSegment s)
        {
            Func<RoutePoint,string> point=p=>string.Join(",",new[]{p.X,p.Y,p.Z}.Select(v=>Math.Round(v/DistanceTolerance).ToString(System.Globalization.CultureInfo.InvariantCulture)));
            string a=point(s.Start),b=point(s.End);return (string.CompareOrdinal(a,b)<0?a+"/"+b:b+"/"+a)+"/"+(s.IsArc?point(s.Point(.5)):"line");
        }
    }
}

