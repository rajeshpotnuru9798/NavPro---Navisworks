using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CivilPro.Revizto
{
    public sealed class ReviztoChoice
    {
        public string Uuid { get; set; }
        public string Title { get; set; }
        public string Revision { get; set; }
        public override string ToString() => Title;
    }
    public sealed class ClashSide
    {
        public string Model { get; set; }
        public string ObjectId { get; set; }
    }
    public sealed class ClashPoint
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }
        public string Source { get; set; }
    }
    public sealed class ReviztoClash
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Status { get; set; }
        public string Assignee { get; set; }
        public string TestUuid { get; set; }
        public string TestName { get; set; }
        public ClashSide A { get; set; }
        public ClashSide B { get; set; }
        public ClashPoint Coordinates { get; set; }
        public string MatchStatus { get; set; } = "Not located";
    }
    public sealed class DrawingIdentity
    {
        public string Name { get; set; }
        public string Fingerprint { get; set; }
        public string Version { get; set; }
        public string Units { get; set; }
        public double FeetToDrawingUnits { get; set; }
    }
    public sealed class ClashMappingEntry
    {
        public string Model { get; set; }
        public string ReviztoObjectId { get; set; }
        public string Handle { get; set; }
        public string DrawingVersion { get; set; }
        public string Discipline { get; set; }
    }
    public sealed class ClashMapping
    {
        public int SchemaVersion { get; set; } = 1;
        public string ProjectUuid { get; set; }
        public string DrawingFingerprint { get; set; }
        public string PublishedProjectRevision { get; set; }
        public List<ClashMappingEntry> Entries { get; set; } = new List<ClashMappingEntry>();
    }
    public sealed class CoordinateAlignment
    {
        public double Scale { get; set; }
        public double OffsetX { get; set; }
        public double OffsetY { get; set; }
        public double OffsetZ { get; set; }
        public double RotationDegrees { get; set; }
        public bool Confirmed { get; set; }
        public ClashPoint Transform(ClashPoint point)
        {
            if (!Confirmed) throw new InvalidOperationException("Confirm the Revizto-to-drawing coordinate alignment first.");
            if (point == null) throw new InvalidOperationException("This clash has no coordinates in the API response.");
            if (!Finite(Scale) || Scale <= 0 || !Finite(RotationDegrees) || !Finite(OffsetX) || !Finite(OffsetY) || !Finite(OffsetZ)) throw new ArgumentException("Use finite coordinate settings and a positive feet-to-drawing scale.");
            double angle=RotationDegrees*Math.PI/180;
            var result=new ClashPoint { X=Scale*(point.X*Math.Cos(angle)-point.Y*Math.Sin(angle))+OffsetX,
                Y=Scale*(point.X*Math.Sin(angle)+point.Y*Math.Cos(angle))+OffsetY,Z=Scale*point.Z+OffsetZ,Source=point.Source };
            if(!Finite(result.X)||!Finite(result.Y)||!Finite(result.Z))throw new ArgumentException("Coordinate conversion overflowed.");
            return result;
        }
        public static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }
    public static class ClashMatchPolicy
    {
        public static string ObjectKey(string id)
        {
            long parsed;
            if(string.IsNullOrWhiteSpace(id)||!long.TryParse(id,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out parsed))throw new ArgumentException("Revizto object IDs must be signed 64-bit decimal strings, not CAD handles.");
            return parsed.ToString(CultureInfo.InvariantCulture);
        }
        public static string GuidKey(string value)
        {
            Guid guid;if(!Guid.TryParse(value,out guid)||guid==Guid.Empty)throw new ArgumentException("A valid nonempty GUID is required.");return guid.ToString("D");
        }
        public static void Validate(ClashMapping mapping)
        {
            if(mapping==null||mapping.SchemaVersion!=1||mapping.Entries==null)throw new ArgumentException("Unsupported CivilPro mapping format.");
            GuidKey(mapping.ProjectUuid);GuidKey(mapping.DrawingFingerprint);
            if(mapping.Entries.Count>50000)throw new ArgumentException("Mapping exceeds 50,000 entries; use a smaller mapping.");
            var keys=new HashSet<string>(StringComparer.Ordinal);
            foreach(var entry in mapping.Entries)
            {
                if(entry==null||string.IsNullOrWhiteSpace(entry.Model))throw new ArgumentException("Every mapping needs the exact Revizto source model name.");
                entry.ReviztoObjectId=ObjectKey(entry.ReviztoObjectId);GuidKey(entry.DrawingVersion);
                long handle;if(!long.TryParse(entry.Handle,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out handle)||handle<=0)throw new ArgumentException("Mapping handles must be positive hexadecimal CAD handles.");
                if(!keys.Add(entry.Model+"\n"+entry.ReviztoObjectId))throw new ArgumentException("Duplicate or ambiguous model/object mapping: "+entry.Model+" / "+entry.ReviztoObjectId);
            }
        }
        public static ClashMappingEntry Match(ClashMapping map,string project,DrawingIdentity drawing,ClashSide side)
        {
            if(side==null||string.IsNullOrEmpty(side.ObjectId))return null;
            if(map==null)throw new InvalidOperationException("No drawing mapping is loaded. Map side A/B or load a publishing mapping.");
            if(drawing==null)throw new InvalidOperationException("Open a drawing first.");
            if(GuidKey(map.ProjectUuid)!=GuidKey(project))throw new InvalidOperationException("Mapping belongs to another Revizto project.");
            if(GuidKey(map.DrawingFingerprint)!=GuidKey(drawing.Fingerprint))throw new InvalidOperationException("No matching object in this drawing: mapping fingerprint differs.");
            var matches=map.Entries.Where(e=>e.Model==side.Model && e.ReviztoObjectId==ObjectKey(side.ObjectId)).ToList();
            if(matches.Count>1)throw new InvalidOperationException("Ambiguous object mapping. No entity was selected.");
            if(matches.Count==0)return null;
            if(GuidKey(matches[0].DrawingVersion)!=GuidKey(drawing.Version))throw new InvalidOperationException("Drawing version changed since mapping. Review/remap this object before locating.");
            return matches[0];
        }
    }
    public sealed class ReviztoProgress
    {
        public string Stage { get; set; }
        public int Completed { get; set; }
        public int Total { get; set; }
        public TimeSpan Elapsed { get; set; }
    }
}
