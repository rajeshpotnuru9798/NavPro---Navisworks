using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

namespace CivilPro.LabelOverlap
{
    public sealed class LabelWindowContext
    {
        public bool Available { get; set; }
        public bool OtherDrawing { get; set; }
        public long Revision { get; set; }
        public string Message { get; set; }
    }
    public sealed class OverlapMove
    {
        public bool Include { get; set; }
        public string Handle { get; set; }
        public string Type { get; set; }
        public string Layer { get; set; }
        public string Before => Stamp == null ? "Not applicable" : Original.ToString();
        public string After => Status == "Ready" ? Target.ToString() : "No move proposed";
        public double OffsetX => Status == "Ready" ? Target.X-Original.X : 0;
        public double OffsetY => Status == "Ready" ? Target.Y-Original.Y : 0;
        public string Status { get; set; }
        internal ObjectId Id;
        internal Point3d Original, Target;
        internal string Stamp;
    }
    public sealed class OverlapPlan
    {
        public List<OverlapMove> Rows { get; } = new List<OverlapMove>();
        public string Summary { get; internal set; }
        internal double Gap;
        internal long DrawingRevision;
        internal List<OverlapEnvelope> Envelopes = new List<OverlapEnvelope>();
    }
    internal sealed class OverlapEnvelope
    {
        internal string Handle;
        internal double MinX,MinY,MaxX,MaxY,AfterMinX,AfterMinY,AfterMaxX,AfterMaxY;
        internal bool Conflicting,Moved;
    }
}
