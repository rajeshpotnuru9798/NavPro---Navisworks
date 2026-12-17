// Transactional managed doubles. Native Autodesk geometry/Undo is NOT tested.
using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.Civil.DatabaseServices;
internal static class DrawingStore
{
    public static Dictionary<int, DBObject> Objects;
    public static int Added, FailAdd, CorruptAdd, LockDepth, TransactionDepth;
    public static bool FailUpdate, CorruptUpdate, FailCommit, FailRegen;
    public static void Reset()
    {
        Added = FailAdd = CorruptAdd = LockDepth = TransactionDepth = 0; FailUpdate = CorruptUpdate = FailCommit = FailRegen = false;
        Objects = new Dictionary<int, DBObject> { [99] = new LayerTableRecord() };
        for (int i = 1; i <= 4; i++)
        {
            var alignment = new Alignment { ObjectId = new ObjectId(i), Name = "Alignment " + i };
            alignment.Entities.AddInitial(new AlignmentLine { StartPoint = new Point2d((i - 1) * 10, 0), EndPoint = new Point2d(i * 10, 0), Length = 10 });
            Objects[i] = alignment;
        }
    }
    public static Alignment Alignment(int id) => (Alignment)Objects[id];
}
namespace Autodesk.AutoCAD.Geometry
{
    public struct Point2d { public double X, Y; public Point2d(double x, double y) { X = x; Y = y; } }
    public struct Point3d { public double X, Y, Z; public Point3d(double x, double y, double z) { X = x; Y = y; Z = z; } }
}
namespace Autodesk.AutoCAD.DatabaseServices
{
    public struct ObjectId
    {
        public int Value; public ObjectId(int value) { Value = value; }
        public static bool operator ==(ObjectId a, ObjectId b) => a.Value == b.Value;
        public static bool operator !=(ObjectId a, ObjectId b) => a.Value != b.Value;
        public override bool Equals(object other) => other is ObjectId id && id.Value == Value;
        public override int GetHashCode() => Value;
        public override string ToString() => Value.ToString();
    }
    public class DBObject { public bool IsErased, IsWriteEnabled; public virtual DBObject Copy() => (DBObject)MemberwiseClone(); public void UpgradeOpen() { IsWriteEnabled = true; } }
    public sealed class LayerTableRecord : DBObject { public bool IsLocked; }
    public sealed class ObjectIdCollection : List<ObjectId> { }
    public enum OpenMode { ForRead, ForWrite }
    public sealed class Database { public TransactionManager TransactionManager { get; } = new TransactionManager(); }
    public sealed class TransactionManager { public Transaction StartTransaction() => new Transaction(); }
    public sealed class Transaction : IDisposable
    {
        private readonly Dictionary<int, DBObject> before = DrawingStore.Objects.ToDictionary(p => p.Key, p => p.Value.Copy()); private bool committed;
        public Transaction() { if (DrawingStore.LockDepth != 1) throw new Exception("Missing document lock"); DrawingStore.TransactionDepth++; }
        public DBObject GetObject(ObjectId id, OpenMode mode) { var obj = DrawingStore.Objects[id.Value]; if (mode == OpenMode.ForWrite) obj.UpgradeOpen(); return obj; }
        public void Commit() { if (DrawingStore.FailCommit) throw new InvalidOperationException("Injected commit failure"); committed = true; }
        public void Dispose() { DrawingStore.TransactionDepth--; if (!committed) DrawingStore.Objects = before; }
    }
}
namespace Autodesk.AutoCAD.ApplicationServices
{
    public sealed class Document
    {
        public Database Database { get; } = new Database(); public Editor Editor { get; } = new Editor();
        public IDisposable LockDocument() => new DocumentLock();
    }
    public sealed class DocumentLock : IDisposable { public DocumentLock() { DrawingStore.LockDepth++; } public void Dispose() { DrawingStore.LockDepth--; } }
    public sealed class Editor { public void WriteMessage(string text, params object[] values) { } public void Regen() { if (DrawingStore.FailRegen) throw new InvalidOperationException("Injected regen failure"); } }
}
namespace Autodesk.Civil.ApplicationServices
{
    public sealed class CivilDocument
    {
        public static CivilDocument GetCivilDocument(Database db) => new CivilDocument();
        public ObjectIdCollection GetAlignmentIds() { var ids = new ObjectIdCollection(); ids.AddRange(DrawingStore.Objects.Values.OfType<Alignment>().Where(a => !a.IsErased).Select(a => a.ObjectId)); return ids; }
    }
}
namespace Autodesk.Civil { public enum SpiralType { Clothoid } }
namespace Autodesk.Civil.DatabaseServices
{
    public enum SpiralDirectionType { DirectionRight, DirectionLeft }
    public class AlignmentEntity
    {
        public int EntityId, EntityAfter; public string EntityType => GetType().Name;
        public virtual int SubEntityCount => 0;
        public virtual AlignmentSubEntity this[int index] => throw new NotSupportedException();
        public virtual AlignmentEntity Copy() => (AlignmentEntity)MemberwiseClone();
    }
    public class AlignmentCurve : AlignmentEntity { public Point2d StartPoint, EndPoint; public double Length; }
    public sealed class AlignmentLine : AlignmentCurve { }
    public sealed class AlignmentArc : AlignmentCurve { public Point2d CenterPoint; public double Radius; public bool Clockwise, GreaterThan180; }
    public sealed class AlignmentSpiral : AlignmentCurve
    { public Point2d SPIPoint; public double RadiusIn, RadiusOut, StartDirection, EndDirection; public SpiralDirectionType Direction; public Autodesk.Civil.SpiralType SpiralDefinition; }
    public class AlignmentSubEntity { public Point2d StartPoint, EndPoint; public double Length; public string SubEntityType => GetType().Name; }
    public sealed class AlignmentSubEntityLine : AlignmentSubEntity { }
    public sealed class AlignmentSubEntityArc : AlignmentSubEntity { public Point2d CenterPoint; public double Radius; public bool Clockwise, GreaterThan180; }
    public sealed class AlignmentSubEntitySpiral : AlignmentSubEntity
    { public Point2d SPIPoint; public double RadiusIn, RadiusOut, StartDirection, EndDirection; public SpiralDirectionType Direction; public Autodesk.Civil.SpiralType SpiralDefinition; }
    public sealed class Composite : AlignmentEntity
    {
        public List<AlignmentSubEntity> Pieces = new List<AlignmentSubEntity>();
        public override int SubEntityCount => Pieces.Count; public override AlignmentSubEntity this[int index] => Pieces[index];
    }
    public sealed class AlignmentEntityCollection
    {
        public List<AlignmentEntity> Items = new List<AlignmentEntity>();
        public int Count => Items.Count; public int FirstEntity => Items.First().EntityId; public int LastEntity => Items.Last().EntityId;
        public AlignmentEntity EntityAtId(int id) => Items.Single(e => e.EntityId == id);
        public AlignmentEntityCollection Copy() => new AlignmentEntityCollection { Items = Items.Select(e => e.Copy()).ToList() };
        public void AddInitial(AlignmentEntity entity) { if (Count > 0) Items.Last().EntityAfter = Count + 1; entity.EntityId = Count + 1; Items.Add(entity); }
        private T Add<T>(int previous, T curve) where T : AlignmentCurve
        {
            if (DrawingStore.LockDepth != 1 || DrawingStore.TransactionDepth != 1 || previous != LastEntity) throw new InvalidOperationException("Invalid lock/transaction/previous entity");
            DrawingStore.Added++; if (DrawingStore.Added == DrawingStore.FailAdd) throw new InvalidOperationException("Injected native add failure");
            if (DrawingStore.Added == DrawingStore.CorruptAdd) curve.Length += 1;
            AddInitial(curve); return curve;
        }
        public AlignmentLine AddFixedLine(int previous, Point3d a, Point3d b) => Add(previous, new AlignmentLine { StartPoint = new Point2d(a.X, a.Y), EndPoint = new Point2d(b.X, b.Y), Length = Math.Sqrt((b.X-a.X)*(b.X-a.X)+(b.Y-a.Y)*(b.Y-a.Y)) });
        public AlignmentArc AddFixedCurve(int previous, Point3d a, Point3d b, double radius, bool clockwise, bool major)
        {
            double dx=b.X-a.X, dy=b.Y-a.Y, chord=Math.Sqrt(dx*dx+dy*dy), h=Math.Sqrt(radius*radius-chord*chord/4);
            double sign=clockwise ? -1 : 1; if (major) sign=-sign;
            return Add(previous, new AlignmentArc { StartPoint=new Point2d(a.X,a.Y), EndPoint=new Point2d(b.X,b.Y), CenterPoint=new Point2d((a.X+b.X)/2-sign*dy/chord*h,(a.Y+b.Y)/2+sign*dx/chord*h),
                Radius=radius, Clockwise=clockwise, GreaterThan180=major, Length=radius*(major ? 2*Math.PI-2*Math.Asin(chord/(2*radius)) : 2*Math.Asin(chord/(2*radius))) });
        }
        // A fake cannot validate native spiral reconstruction. Deliberately refuse.
        public AlignmentSpiral AddFixedSpiral(int p, Point3d a, Point3d pi, double ri, double ro, double len, bool cw, Autodesk.Civil.SpiralType type) => throw new InvalidOperationException("No native spiral test implementation");
    }
    public sealed class Alignment : DBObject
    {
        public ObjectId ObjectId, LayerId = new ObjectId(99), StyleId = new ObjectId(98);
        public string Name; public bool IsReferenceObject, IsOffsetAlignment, IsConnectedAlignment, HasRoundabout, IsSiteless = true;
        public double StartingStation=100, ReferencePointStation=100; public Point2d ReferencePoint=new Point2d(0,0);
        public AlignmentEntityCollection Entities = new AlignmentEntityCollection();
        public double Length => Entities.Items.OfType<AlignmentCurve>().Sum(e=>e.Length);
        public override DBObject Copy() { var copy=(Alignment)MemberwiseClone(); copy.Entities=Entities.Copy(); return copy; }
        public void Update()
        {
            if (DrawingStore.FailUpdate) throw new InvalidOperationException("Injected update failure");
            if (DrawingStore.CorruptUpdate) ((AlignmentCurve)Entities.Items[0]).Length += 1;
        }
    }
}
