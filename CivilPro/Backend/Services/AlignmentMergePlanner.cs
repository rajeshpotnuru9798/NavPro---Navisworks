using System;
using System.Collections.Generic;
using System.Linq;
using CivilPro.Models;

namespace CivilPro.Services
{
    /// <summary>Plan an unambiguous END extension, never a best-fit/tessellated approximation.</summary>
    public static class AlignmentMergePlanner
    {
        // Numeric endpoint tolerance in drawing units, not a gap-closing/snap setting.
        // No coordinates are moved and no bridging lines are inserted.
        public const double EndpointTolerance = 0.000001;
        public static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
        public static bool Near(AlignmentPoint a, AlignmentPoint b) => a.DistanceTo(b) <= EndpointTolerance;
        public static double ValueTolerance(double value) => Math.Max(EndpointTolerance, Math.Abs(value) * 1e-8);
        public static bool SameNumber(double a, double b) => a.Equals(b) || (Finite(a) && Finite(b) && Math.Abs(a - b) <= ValueTolerance(a));
        public static bool SameAngle(double a, double b) => Math.Abs(Math.IEEERemainder(a - b, 2 * Math.PI)) <= 1e-8;
        public static bool SameShape(AlignmentSegment a, AlignmentSegment b)
        {
            if (a.Kind != b.Kind || !Near(a.Start, b.Start) || !Near(a.End, b.End) || !SameNumber(a.Length, b.Length)) return false;
            if (a.Kind == AlignmentSegmentKind.Line) return true;
            if (a.Clockwise != b.Clockwise) return false;
            if (a.Kind == AlignmentSegmentKind.Arc) return Near(a.Center, b.Center) && SameNumber(a.Radius, b.Radius) && a.GreaterThan180 == b.GreaterThan180;
            return Near(a.SpiralPi, b.SpiralPi) && SameNumber(a.RadiusIn, b.RadiusIn) && SameNumber(a.RadiusOut, b.RadiusOut) &&
                a.SpiralDefinition == b.SpiralDefinition && SameAngle(a.StartDirection, b.StartDirection) && SameAngle(a.EndDirection, b.EndDirection);
        }
        public static void Validate(AlignmentGeometry geometry)
        {
            if (geometry == null || string.IsNullOrEmpty(geometry.Key) || geometry.Segments.Count == 0)
                throw new InvalidOperationException("Every alignment must have a nonempty connected horizontal path.");
            for (int i = 0; i < geometry.Segments.Count; i++)
            {
                var segment = geometry.Segments[i];
                if (!Finite(segment.Start.X) || !Finite(segment.Start.Y) || !Finite(segment.End.X) || !Finite(segment.End.Y) ||
                    !Finite(segment.Length) || segment.Length <= EndpointTolerance || Near(segment.Start, segment.End))
                    throw new InvalidOperationException(geometry.Name + " contains invalid, zero-length or closed geometry.");
                if (segment.Kind == AlignmentSegmentKind.Arc && (!Finite(segment.Radius) || segment.Radius <= 0 || !Finite(segment.Center.X) || !Finite(segment.Center.Y)))
                    throw new InvalidOperationException(geometry.Name + " contains an invalid circular curve.");
                if (segment.Kind == AlignmentSegmentKind.Spiral && (!Finite(segment.SpiralPi.X) || !Finite(segment.SpiralPi.Y) ||
                    !Finite(segment.StartDirection) || !Finite(segment.EndDirection) || double.IsNaN(segment.RadiusIn) || double.IsNaN(segment.RadiusOut) ||
                    segment.RadiusIn < 0 || segment.RadiusOut < 0))
                    throw new InvalidOperationException(geometry.Name + " contains unsupported spiral parameters.");
                if (i > 0 && !Near(geometry.Segments[i - 1].End, segment.Start))
                    throw new InvalidOperationException(geometry.Name + " contains disconnected geometry; no changes committed.");
            }
            if (Near(geometry.Segments[0].Start, geometry.Segments.Last().End))
                throw new InvalidOperationException(geometry.Name + " is a closed path, not an end extension.");
        }
        public static AlignmentMergePlan Plan(AlignmentGeometry destination, IList<AlignmentGeometry> sources)
        {
            Validate(destination);
            if (sources == null || sources.Count == 0) throw new ArgumentException("Select at least one source alignment.");
            if (sources.Any(s => s == null || s.Key == destination.Key) || sources.Select(s => s.Key).Distinct().Count() != sources.Count)
                throw new ArgumentException("Choose distinct source alignments different from the destination.");
            foreach (var source in sources) Validate(source);
            var all = destination.Segments.Concat(sources.SelectMany(s => s.Segments)).ToList();
            // Reject duplicate/overlapping source geometry, including prior merges.
            // A transverse geometric crossing is not automatically a branch.
            for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++)
                    if (Overlap(all[i], all[j])) throw new InvalidOperationException("Selected geometry overlaps or duplicates an existing segment. No changes committed.");
            var plan = new AlignmentMergePlan(); var remaining = sources.ToList();
            var end = destination.Segments.Last().End;
            var visited = new List<AlignmentPoint> { destination.Segments[0].Start };
            visited.AddRange(destination.Segments.Select(s => s.End));
            while (remaining.Count > 0)
            {
                var candidates = remaining.Where(s => Near(s.Segments[0].Start, end) || Near(s.Segments.Last().End, end)).ToList();
                if (candidates.Count != 1)
                    throw new InvalidOperationException(candidates.Count == 0 ? "Sources do not form a connected extension of the destination END. Gaps are not bridged." : "Multiple sources meet the same endpoint (branch/ambiguous route). Select one continuous route.");
                var source = candidates[0]; bool reverse = !Near(source.Segments[0].Start, end);
                var segments = reverse ? source.Segments.AsEnumerable().Reverse().Select(s => s.Reverse()).ToList() : source.Segments.ToList();
                foreach (var segment in segments)
                {
                    if (visited.Any(p => Near(p, segment.End))) throw new InvalidOperationException("The selected route returns to an existing endpoint (loop/branch). No changes committed.");
                    visited.Add(segment.End);
                }
                plan.Sources.Add(new AlignmentSourcePlan { Source = source, Reversed = reverse, Segments = segments });
                plan.SegmentCount += segments.Count; end = segments.Last().End; remaining.Remove(source);
            }
            return plan;
        }
        private static bool Overlap(AlignmentSegment a, AlignmentSegment b)
        {
            if (SameShape(a, b) || SameShape(a, b.Reverse())) return true;
            if (a.Kind != b.Kind) return false;
            if (a.Kind == AlignmentSegmentKind.Line)
            {
                double dx = a.End.X - a.Start.X, dy = a.End.Y - a.Start.Y, length = a.Start.DistanceTo(a.End);
                double Cross(AlignmentPoint p) => Math.Abs(dx * (p.Y - a.Start.Y) - dy * (p.X - a.Start.X)) / length;
                if (Cross(b.Start) > EndpointTolerance || Cross(b.End) > EndpointTolerance) return false;
                double Position(AlignmentPoint p) => ((p.X - a.Start.X) * dx + (p.Y - a.Start.Y) * dy) / length;
                double b1 = Position(b.Start), b2 = Position(b.End);
                return Math.Min(length, Math.Max(b1, b2)) - Math.Max(0, Math.Min(b1, b2)) > EndpointTolerance;
            }
            if (a.Kind == AlignmentSegmentKind.Arc && Near(a.Center, b.Center) && SameNumber(a.Radius, b.Radius))
            {
                double Angle(AlignmentPoint p, AlignmentPoint c) => Math.Atan2(p.Y - c.Y, p.X - c.X);
                double Positive(double angle) { angle %= 2 * Math.PI; return angle < 0 ? angle + 2 * Math.PI : angle; }
                double startA = Angle(a.Clockwise ? a.End : a.Start, a.Center), startB = Angle(b.Clockwise ? b.End : b.Start, b.Center);
                double sweepA = a.Length / a.Radius, sweepB = b.Length / b.Radius, offset = Positive(startB - startA);
                for (int turn = -1; turn <= 1; turn++)
                { double left = offset + turn * 2 * Math.PI; if (Math.Min(sweepA, left + sweepB) - Math.Max(0, left) > EndpointTolerance / a.Radius) return true; }
            }
            return false;
        }
    }
}
