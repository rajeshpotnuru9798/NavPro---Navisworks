using System;
using System.Collections.Generic;

namespace CivilPro.BatchAnnotation
{
    // Conservative WCS XY envelopes, not a text/leader or paper-space layout engine.
    public struct LabelBox
    {
        public double MinX,MinY,MaxX,MaxY;
        public LabelBox(double minX,double minY,double maxX,double maxY)
        {
            if(!Finite(minX)||!Finite(minY)||!Finite(maxX)||!Finite(maxY)||maxX<minX||maxY<minY||maxX-minX<=1e-9||maxY-minY<=1e-9)throw new ArgumentException("Unavailable/degenerate label extents.");
            MinX=minX;MinY=minY;MaxX=maxX;MaxY=maxY;
        }
        private static bool Finite(double v)=>!double.IsNaN(v)&&!double.IsInfinity(v);
        public bool Conflicts(LabelBox other,double gap)=>MinX<other.MaxX+gap&&MaxX+gap>other.MinX&&MinY<other.MaxY+gap&&MaxY+gap>other.MinY;
    }
    public static class LabelCollisionPlanner
    {
        // Deterministic nearest-ring search; bounded 48 trials, not an unbounded solver.
        public static IEnumerable<Tuple<double,double>> Offsets(double distance)
        {
            if(double.IsNaN(distance)||double.IsInfinity(distance)||distance<=0)throw new ArgumentException("Positive finite search radius required.");
            for(int ring=1;ring<=6;ring++)for(int i=0;i<8;i++)
            {double a=i*Math.PI/4,r=distance*ring/6;yield return Tuple.Create(r*Math.Cos(a),r*Math.Sin(a));}
        }
        public static bool Clear(LabelBox box,IEnumerable<LabelBox> obstacles,double gap)
        {
            if(double.IsNaN(gap)||double.IsInfinity(gap)||gap<0)throw new ArgumentException("Finite nonnegative gap required.");
            foreach(var other in obstacles)if(box.Conflicts(other,gap))return false;return true;
        }
    }
}
