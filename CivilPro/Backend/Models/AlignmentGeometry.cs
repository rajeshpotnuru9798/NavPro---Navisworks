using System;
using System.Collections.Generic;

namespace CivilPro.Models
{
    // SDK-independent geometry snapshots: no live Civil wrappers escape a transaction.
    public struct AlignmentPoint
    {
        public readonly double X, Y;
        public AlignmentPoint(double x, double y) { X = x; Y = y; }
        public double DistanceTo(AlignmentPoint other) => Math.Sqrt((X - other.X) * (X - other.X) + (Y - other.Y) * (Y - other.Y));
    }
    public enum AlignmentSegmentKind { Line, Arc, Spiral }
    public sealed class AlignmentSegment
    {
        public AlignmentSegmentKind Kind;
        public AlignmentPoint Start, End, Center, SpiralPi;
        public double Length, Radius, RadiusIn, RadiusOut, StartDirection, EndDirection;
        public bool Clockwise, GreaterThan180;
        public int SpiralDefinition;
        public AlignmentSegment Reverse()
        {
            var reversed = (AlignmentSegment)MemberwiseClone();
            reversed.Start = End; reversed.End = Start;
            reversed.Clockwise = !Clockwise;
            reversed.RadiusIn = RadiusOut; reversed.RadiusOut = RadiusIn;
            reversed.StartDirection = EndDirection + Math.PI; reversed.EndDirection = StartDirection + Math.PI;
            return reversed;
        }
    }
    public sealed class AlignmentGeometry
    {
        public string Key, Name;
        public List<AlignmentSegment> Segments = new List<AlignmentSegment>();
    }
    public sealed class AlignmentSourcePlan
    {
        public AlignmentGeometry Source;
        public bool Reversed;
        public List<AlignmentSegment> Segments;
    }
    public sealed class AlignmentMergePlan
    {
        public List<AlignmentSourcePlan> Sources = new List<AlignmentSourcePlan>();
        public int SegmentCount;
    }
    public sealed class AlignmentMergeResult
    {
        public int SourcesMerged, SegmentsAdded, SourcesReversed;
        public string Destination;
        public TimeSpan Elapsed;
    }
}
