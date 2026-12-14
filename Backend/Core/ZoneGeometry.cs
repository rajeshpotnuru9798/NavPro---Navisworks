using System;
using System.Collections.Generic;

namespace NavPro.Backend.Core
{
    /// <summary>Plan-polygon classification. Coordinates must use one consistent model coordinate system.</summary>
    public static class ZoneGeometry
    {
        public struct Point
        {
            public double X, Y;
            public Point(double x, double y) { X = x; Y = y; }
        }

        /// <summary>Reject incomplete, degenerate and self-intersecting plan boundaries.</summary>
        public static void Validate(IReadOnlyList<Point> polygon)
        {
            if (polygon == null || polygon.Count < 3) throw new ArgumentException("A zone needs at least three vertices.");
            if (polygon.Count > 10000) throw new ArgumentException("A zone cannot have more than 10,000 vertices.");
            for (int i = 0; i < polygon.Count; i++)
            {
                var p = polygon[i];
                if (!Finite(p.X) || !Finite(p.Y) || Math.Abs(p.X) > 1e12 || Math.Abs(p.Y) > 1e12)
                    throw new ArgumentException("Zone coordinates must be finite and within supported bounds.");
                for (int j = 0; j < i; j++)
                    if (p.X == polygon[j].X && p.Y == polygon[j].Y)
                        throw new ArgumentException("A zone cannot contain duplicate vertices.");
            }
            double area = 0;
            var origin = polygon[0];
            for (int i = 1; i + 1 < polygon.Count; i++) area += Cross(origin, polygon[i], polygon[i + 1]);
            if (Math.Abs(area) <= 1e-12) throw new ArgumentException("The zone boundary has no area.");
            for (int i = 0; i < polygon.Count; i++)
                for (int j = i + 1; j < polygon.Count; j++)
                {
                    if (j == i + 1 || (i == 0 && j == polygon.Count - 1)) continue;
                    if (Intersects(polygon[i], polygon[(i + 1) % polygon.Count], polygon[j], polygon[(j + 1) % polygon.Count]))
                        throw new ArgumentException("The zone boundary cannot cross or touch itself.");
                }
        }

        private static double Cross(Point a, Point b, Point c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        private static bool OnSegment(Point a, Point b, Point p) => p.X >= Math.Min(a.X, b.X) && p.X <= Math.Max(a.X, b.X) && p.Y >= Math.Min(a.Y, b.Y) && p.Y <= Math.Max(a.Y, b.Y);
        private static bool Intersects(Point a, Point b, Point c, Point d)
        {
            double x = Cross(a, b, c), y = Cross(a, b, d), z = Cross(c, d, a), w = Cross(c, d, b);
            if (x == 0 && OnSegment(a, b, c) || y == 0 && OnSegment(a, b, d) || z == 0 && OnSegment(c, d, a) || w == 0 && OnSegment(c, d, b)) return true;
            return (x > 0) != (y > 0) && (z > 0) != (w > 0);
        }
        public static bool Overlaps(IReadOnlyList<Point> a, IReadOnlyList<Point> b)
        {
            Validate(a); Validate(b);
            for (int i = 0; i < a.Count; i++)
                for (int j = 0; j < b.Count; j++)
                    if (Intersects(a[i], a[(i + 1) % a.Count], b[j], b[(j + 1) % b.Count])) return true;
            return Contains(a, b[0].X, b[0].Y) || Contains(b, a[0].X, a[0].Y);
        }

        // Boundaries count as inside. Shared boundaries can therefore match multiple zones;
        // callers must report ambiguity instead of silently selecting an arbitrary zone.
        public static bool Contains(IReadOnlyList<Point> polygon, double x, double y, double tolerance = 1e-8)
        {
            if (polygon == null || polygon.Count < 3) throw new ArgumentException("A zone needs at least three vertices.");
            if (!Finite(x) || !Finite(y) || !Finite(tolerance) || tolerance < 0) throw new ArgumentException("Coordinates and tolerance must be finite.");
            bool inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                var a = polygon[j]; var b = polygon[i];
                if (!Finite(a.X) || !Finite(a.Y) || !Finite(b.X) || !Finite(b.Y)) throw new ArgumentException("Zone coordinates must be finite.");
                double dx = b.X - a.X, dy = b.Y - a.Y, length = Math.Sqrt(dx * dx + dy * dy);
                if (!Finite(length)) throw new ArgumentException("Zone coordinates are too large.");
                if (length > 0)
                {
                    double t = ((x - a.X) * dx + (y - a.Y) * dy) / (length * length);
                    t = Math.Max(0, Math.Min(1, t));
                    double px = x - (a.X + t * dx), py = y - (a.Y + t * dy);
                    if (px * px + py * py <= tolerance * tolerance) return true;
                }
                if ((a.Y > y) != (b.Y > y) && x < a.X + (y - a.Y) * dx / dy) inside = !inside;
            }
            return inside;
        }

        private static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
