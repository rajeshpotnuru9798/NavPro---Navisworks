using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
namespace CivilPro.Models
{
    public enum PressureSourceKind { Polyline, FeatureLine, Alignment }
    public struct RoutePoint
    {
        public double X,Y,Z;
        public RoutePoint(double x,double y,double z){X=x;Y=y;Z=z;}
        public static RoutePoint operator +(RoutePoint a,RoutePoint b)=>new RoutePoint(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
        public static RoutePoint operator -(RoutePoint a,RoutePoint b)=>new RoutePoint(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
        public static RoutePoint operator *(RoutePoint a,double b)=>new RoutePoint(a.X*b,a.Y*b,a.Z*b);
        public double Length=>Math.Sqrt(X*X+Y*Y+Z*Z);
        public double Dot(RoutePoint b)=>X*b.X+Y*b.Y+Z*b.Z;
        public RoutePoint Unit(){if(Length<1e-12)throw new ArgumentException("Zero direction vector.");return this*(1/Length);}
        public bool Finite=>!(double.IsNaN(X)||double.IsNaN(Y)||double.IsNaN(Z)||double.IsInfinity(X)||double.IsInfinity(Y)||double.IsInfinity(Z));
        public override string ToString()=>string.Join(",",new[]{X,Y,Z}.Select(v=>v.ToString("R",CultureInfo.InvariantCulture)));
    }
    public sealed class PressureRouteSegment
    {
        public RoutePoint Start,End;
        public double Bulge;
        public bool IsArc=>Math.Abs(Bulge)>1e-12;
        public RoutePoint Point(double t)
        {
            if(!IsArc)return Start+(End-Start)*t;
            var chord=End-Start;double k=(1-Bulge*Bulge)/(4*Bulge);
            var center=new RoutePoint((Start.X+End.X)/2-chord.Y*k,(Start.Y+End.Y)/2+chord.X*k,Start.Z);
            double radius=(Start-center).Length,angle=Math.Atan2(Start.Y-center.Y,Start.X-center.X)+4*Math.Atan(Bulge)*t;
            return new RoutePoint(center.X+radius*Math.Cos(angle),center.Y+radius*Math.Sin(angle),Start.Z);
        }
        public RoutePoint Tangent(bool end)
        {
            var d=(End-Start).Unit();if(!IsArc)return d;
            double a=2*Math.Atan(Bulge)*(end?1:-1);
            return new RoutePoint(d.X*Math.Cos(a)-d.Y*Math.Sin(a),d.X*Math.Sin(a)+d.Y*Math.Cos(a),0).Unit();
        }
        public string Stamp=>Start+"|"+End+"|"+Bulge.ToString("R",CultureInfo.InvariantCulture);
    }
    public sealed class PressureRoute
    {
        public string Source,Handle,Error;
        public List<PressureRouteSegment> Segments=new List<PressureRouteSegment>();
        public List<int> BendJoints=new List<int>();
        public string Stamp=>string.Join(";",Segments.Select(s=>s.Stamp));
        public override string ToString()=>Source;
    }
    public sealed class PressureGeneratorSettings
    {
        public PressureSourceKind SourceKind;
        public double MaximumDeflectionDegrees=3,AlignmentElevation,VerticalOffset;
        public bool ReverseDirection,SelectCreatedParts=true,FollowSurface;
        public double SurfaceCover=.9,OutsideDiameter=.3,SampleSpacing=5,CurveTolerance=.02;
        public string NewNetworkName="CivilPro Pressure Network";
        public bool CreateNetwork=true;
    }
    public sealed class PressureGeneratorProgress
    {
        public string Stage;public int Done,Total;public TimeSpan Elapsed;public bool Native;
    }
    public sealed class PressureGeneratorResult
    {
        public int Sources,Pipes,Bends,DirectJoints;public string Network;public TimeSpan Elapsed;public string[] CreatedHandles;
    }
}


