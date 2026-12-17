using System;
using System.Collections.Generic;
using System.Linq;

namespace NavPro.Backend.Core
{
    /// <summary>Projects a horizontal polyline onto a single-valued triangulated surface, retaining triangle-edge breaks.</summary>
    public static class NavRouteGeometry
    {
        private const double Epsilon = 1e-9;
        public static bool IntersectsRouteBounds(CoverTriangle triangle, IList<CoverPoint> points)
        {
            if (triangle == null || points == null || points.Count < 2) return false;
            for (int i = 1; i < points.Count; i++)
            {
                var a = points[i-1]; var b = points[i];
                if (triangle.MaxX >= Math.Min(a.X,b.X) - Epsilon && triangle.MinX <= Math.Max(a.X,b.X) + Epsilon && triangle.MaxY >= Math.Min(a.Y,b.Y) - Epsilon && triangle.MinY <= Math.Max(a.Y,b.Y) + Epsilon) return true;
            }
            return false;
        }
        public static List<CoverPoint> Project(IList<CoverPoint> points, IList<CoverTriangle> surface, double offset)
        {
            if (points == null || points.Count < 2) throw new InvalidOperationException("Pick at least two route points.");
            if (surface == null || surface.Count == 0) throw new InvalidOperationException("Select a triangulated surface.");
            if ((long)(points.Count - 1) * surface.Count > 20000000) throw new InvalidOperationException("Route and surface are too complex; select a smaller surface or fewer route points.");
            if (double.IsNaN(offset) || double.IsInfinity(offset)) throw new InvalidOperationException("Offset must be finite.");
            // Check ambiguity on the route itself. Multiple coincident faces are safe only
            // when they produce the same elevation across the complete covered interval.
            var result = new List<CoverPoint>();
            for (int i = 1; i < points.Count; i++)
            {
                var a = points[i - 1]; var b = points[i]; double dx = b.X - a.X, dy = b.Y - a.Y;
                if (double.IsNaN(dx) || double.IsNaN(dy) || double.IsInfinity(dx) || double.IsInfinity(dy) || dx * dx + dy * dy <= 1e-18) throw new InvalidOperationException("Route points must have distinct finite horizontal positions.");
                var pieces = new List<Tuple<double, double, CoverTriangle>>();
                foreach (var t in surface)
                {
                    if (Math.Abs(t.TwiceArea) < 1e-12) continue; // vertical faces cannot define Z as a function of XY
                    double start = 0, end = 1; double sign = Math.Sign(t.TwiceArea);
                    var vertices = new[] { t.A, t.B, t.C };
                    for (int e = 0; e < 3 && start <= end; e++)
                    {
                        var p = vertices[e]; var q = vertices[(e + 1) % 3];
                        double f0 = sign * ((q.X - p.X) * (a.Y - p.Y) - (q.Y - p.Y) * (a.X - p.X));
                        double fd = sign * ((q.X - p.X) * dy - (q.Y - p.Y) * dx);
                        if (Math.Abs(fd) < 1e-14) { if (f0 < -Epsilon) { start = 1; end = 0; } continue; }
                        double cut = -f0 / fd;
                        if (fd > 0) start = Math.Max(start, cut); else end = Math.Min(end, cut);
                    }
                    start = Math.Max(0, start); end = Math.Min(1, end);
                    if (end - start > Epsilon) pieces.Add(Tuple.Create(start, end, t));
                }
                var boundaries = pieces.SelectMany(p => new[] { p.Item1, p.Item2 }).Concat(new[] { 0.0, 1.0 }).OrderBy(x => x).ToList();
                var unique = new List<double>(); foreach (var x in boundaries) if (unique.Count == 0 || x - unique[unique.Count - 1] > Epsilon) unique.Add(x);
                for (int n = 1; n < unique.Count; n++)
                {
                    double lo = unique[n - 1], hi = unique[n], mid = (lo + hi) / 2;
                    var covering = pieces.Where(p => p.Item1 <= mid && p.Item2 >= mid).ToList();
                    if (covering.Count == 0) throw new InvalidOperationException("The route crosses a gap in the selected surface; add or select the missing surface.");
                    var face = covering[0].Item3;
                    var start = new CoverPoint(a.X + dx * lo, a.Y + dy * lo, 0); var end = new CoverPoint(a.X + dx * hi, a.Y + dy * hi, 0);
                    double startHeight = face.Height(start), endHeight = face.Height(end);
                    foreach (var alternate in covering.Skip(1))
                        if (Math.Abs(alternate.Item3.Height(start) - startHeight) > 1e-6 || Math.Abs(alternate.Item3.Height(end) - endHeight) > 1e-6)
                            throw new InvalidOperationException("Multiple surface elevations overlap on the route. Select only the intended road or grading surface.");
                    start.Z = startHeight + offset; end.Z = endHeight + offset;
                    if (result.Count > 0 && Math.Abs(result[result.Count - 1].Z - start.Z) > 1e-6) throw new InvalidOperationException("The selected surface has a discontinuity along the route.");
                    if (result.Count == 0) result.Add(start); result.Add(end);
                }
            }
            return result;
        }
    }
}
