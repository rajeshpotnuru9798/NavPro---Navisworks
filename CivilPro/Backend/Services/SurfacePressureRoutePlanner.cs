using System;
using System.Collections.Generic;
using System.Linq;
using CivilPro.Models;
namespace CivilPro.Services
{
 public static class SurfacePressureRoutePlanner
 {
  public static void Route(PressureRoute route,PressureGeneratorSettings settings,Func<double,double,double> elevation)
  {
   if(!settings.FollowSurface)return;if(elevation==null)throw new ArgumentException("Choose a valid ground surface.");
   foreach(double value in new[]{settings.SurfaceCover,settings.OutsideDiameter,settings.SampleSpacing,settings.CurveTolerance})if(double.IsNaN(value)||double.IsInfinity(value))throw new ArgumentException("Surface routing inputs must be finite.");if(settings.SurfaceCover<0||settings.OutsideDiameter<=0||settings.SampleSpacing<=0||settings.CurveTolerance<=0)throw new ArgumentException("Cover must be nonnegative; diameter, spacing and curve tolerance must be positive.");if(settings.VerticalOffset>0)throw new ArgumentException("Positive Z offset would reduce required surface cover. Use zero or a negative additional offset in surface mode.");
   var points=new List<RoutePoint>();foreach(var segment in route.Segments)
   {
    double chord=(segment.End-segment.Start).Length;int count=Math.Max(1,(int)Math.Ceiling(chord/settings.SampleSpacing));
    if(segment.IsArc){double angle=Math.Abs(4*Math.Atan(segment.Bulge)),radius=chord/(2*Math.Sin(angle/2)),maxAngle=2*Math.Acos(Math.Max(-1,Math.Min(1,1-settings.CurveTolerance/radius)));if(maxAngle<1e-9)throw new ArgumentException("Curve tolerance requires an impractically dense route.");count=Math.Max(count,(int)Math.Ceiling(angle/maxAngle));}
    if(points.Count+count+1>PressureRoutePlanner.MaximumSegments+1)throw new ArgumentException("Surface routing exceeds 2,000 segments. Increase interval/tolerance or shorten selection.");for(int i=points.Count==0?0:1;i<=count;i++){var p=segment.Point((double)i/count);double ground=elevation(p.X,p.Y);if(double.IsNaN(ground)||double.IsInfinity(ground))throw new ArgumentException("Surface has an invalid elevation.");points.Add(new RoutePoint(p.X,p.Y,ground));}
   }
   if(points.Count<2)throw new ArgumentException("Surface route has fewer than two vertices.");double maxGrade=0;for(int i=1;i<points.Count;i++){var d=points[i]-points[i-1];double horizontal=Math.Sqrt(d.X*d.X+d.Y*d.Y);if(horizontal<1e-8)throw new ArgumentException("Vertical-only plan segments are not surface-routable.");maxGrade=Math.Max(maxGrade,Math.Abs(d.Z/horizontal));}double crownAllowance=settings.OutsideDiameter*.5*Math.Sqrt(1+maxGrade*maxGrade);route.Segments.Clear();for(int i=1;i<points.Count;i++)route.Segments.Add(new PressureRouteSegment{Start=new RoutePoint(points[i-1].X,points[i-1].Y,points[i-1].Z-settings.SurfaceCover-crownAllowance),End=new RoutePoint(points[i].X,points[i].Y,points[i].Z-settings.SurfaceCover-crownAllowance)});
  }
 }
}
