// Runs the REAL service against transactional in-memory SDK doubles.
// This checks orchestration/guards, not Autodesk native behavior or geometry.
using System;
using System.Collections.Generic;
using System.Linq;
using CivilPro.Services;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.Civil.DatabaseServices;
using Autodesk.AutoCAD.ApplicationServices;

internal static class Store
{
    public static Dictionary<int, Entity> Entities;
    public static int FailMove, FailErase;
    public static bool Cascade;
    public static void Reset()
    {
        FailMove = FailErase = 0; Cascade = false;
        Entities = new Dictionary<int, Entity>();
        for (int i = 1; i <= 4; i++) Entities[i] = new Network { ObjectId = new ObjectId(i), Name = "Network " + i };
        Entities[11] = new Part { ObjectId = new ObjectId(11), NetworkId = new ObjectId(1), Name = "Existing" };
        Entities[21] = new Part { ObjectId = new ObjectId(21), NetworkId = new ObjectId(2), Name = "Pipe A" };
        Entities[22] = new Part { ObjectId = new ObjectId(22), NetworkId = new ObjectId(2), Name = "Structure A", Structure = true };
        Entities[31] = new Part { ObjectId = new ObjectId(31), NetworkId = new ObjectId(3), Name = "Pipe B" };
        Entities[41] = new Part { ObjectId = new ObjectId(41), NetworkId = new ObjectId(4), Name = "Unselected" };
    }
}
namespace Autodesk.AutoCAD.DatabaseServices
{
    public struct ObjectId
    {
        public int Value;
        public ObjectId(int value) { Value = value; }
        public bool IsErased => Store.Entities[Value].IsErased;
        public static bool operator ==(ObjectId a, ObjectId b) => a.Value == b.Value;
        public static bool operator !=(ObjectId a, ObjectId b) => a.Value != b.Value;
        public override bool Equals(object other) => other is ObjectId id && Value == id.Value;
        public override int GetHashCode() => Value;
    }
    public sealed class ObjectIdCollection : List<ObjectId> { }
    public enum OpenMode { ForRead, ForWrite }
    public sealed class Database { public TransactionManager TransactionManager { get; } = new TransactionManager(); }
    public sealed class TransactionManager { public Transaction StartTransaction() => new Transaction(); }
    public sealed class Transaction : IDisposable
    {
        private readonly Dictionary<int, Entity> snapshot = Store.Entities.ToDictionary(p => p.Key, p => p.Value.Copy());
        private bool committed;
        public Entity GetObject(ObjectId id, OpenMode mode)
        { var entity = Store.Entities[id.Value]; if (entity.IsErased) throw new InvalidOperationException("Erased object opened"); return entity; }
        public void Commit() { committed = true; }
        public void Dispose() { if (!committed) Store.Entities = snapshot; }
    }
}
namespace Autodesk.AutoCAD.ApplicationServices
{
    public sealed class Document
    {
        public Database Database { get; } = new Database();
        public Editor Editor { get; } = new Editor();
        public IDisposable LockDocument() => new DocumentLock();
    }
    public sealed class DocumentLock : IDisposable { public void Dispose() { } }
    public sealed class Editor { public void WriteMessage(string text, params object[] values) { } public void Regen() { } }
}
namespace Autodesk.Civil.ApplicationServices
{
    public sealed class CivilDocument
    {
        public static CivilDocument GetCivilDocument(Database db) => new CivilDocument();
        public ObjectIdCollection GetPipeNetworkIds() { var ids = new ObjectIdCollection(); ids.AddRange(Store.Entities.Values.OfType<Network>().Where(n => !n.IsErased).Select(n => n.ObjectId)); return ids; }
    }
}
namespace Autodesk.Civil.DatabaseServices
{
    public class Entity
    {
        public ObjectId ObjectId; public string Name; public bool IsReferenceObject, IsErased;
        public Entity Copy() => (Entity)MemberwiseClone();
    }
    public sealed class Part : Entity { public ObjectId NetworkId; public bool Structure; }
    public sealed class Network : Entity
    {
        private ObjectIdCollection Parts(bool structures)
        { var ids = new ObjectIdCollection(); ids.AddRange(Store.Entities.Values.OfType<Part>().Where(p => !p.IsErased && p.NetworkId == ObjectId && p.Structure == structures).Select(p => p.ObjectId)); return ids; }
        public ObjectIdCollection GetPipeIds() => Parts(false);
        public ObjectIdCollection GetStructureIds() => Parts(true);
        public void MoveParts(ObjectIdCollection parts, ObjectId target)
        { if (ObjectId.Value == Store.FailMove) throw new InvalidOperationException("Injected move failure"); foreach (var id in parts) ((Part)Store.Entities[id.Value]).NetworkId = target; }
        public void Erase()
        {
            if (ObjectId.Value == Store.FailErase) throw new InvalidOperationException("Injected erase failure");
            if (GetPipeIds().Count + GetStructureIds().Count != 0) throw new InvalidOperationException("Nonempty source erased");
            IsErased = true;
            if (Store.Cascade) Store.Entities[21].IsErased = true;
        }
    }
}
internal static class Program
{
    private static int checks;
    private static void Check(bool condition, string label) { if (!condition) throw new Exception("FAIL: " + label); checks++; Console.WriteLine("PASS: " + label); }
    private static void Merge(params int[] sources) => new PipeNetworkMergeService().Merge(new Document(), new ObjectId(1), sources.Select(i => new ObjectId(i)).ToList(), (_, __, ___, ____) => { });
    private static void MustFail(Action action, string label) { try { action(); } catch (InvalidOperationException) { Check(true, label); return; } catch (ArgumentException) { Check(true, label); return; } throw new Exception("FAIL: " + label); }
    private static void Restored(string label) => Check(!Store.Entities[2].IsErased && !Store.Entities[3].IsErased && ((Part)Store.Entities[21]).NetworkId.Value == 2 && ((Part)Store.Entities[31]).NetworkId.Value == 3 && !Store.Entities[21].IsErased, label);
    private static int Main()
    {
        try
        {
            Store.Reset(); Merge(2, 3);
            Check(Store.Entities[2].IsErased && Store.Entities[3].IsErased, "Only selected merged sources erased");
            Check(!Store.Entities[1].IsErased && !Store.Entities[4].IsErased && ((Part)Store.Entities[41]).NetworkId.Value == 4, "Destination and unselected network retained");
            Check(new[] { 11, 21, 22, 31 }.All(i => !Store.Entities[i].IsErased && ((Part)Store.Entities[i]).NetworkId.Value == 1), "Existing and moved pipes/structures retained");
            Store.Reset(); Store.FailMove = 3; MustFail(() => Merge(2, 3), "Later move failure detected"); Restored("Earlier moves rolled back");
            Store.Reset(); Store.FailErase = 3; MustFail(() => Merge(2, 3), "Later source erasure failure detected"); Restored("Earlier erasure and all moves rolled back");
            Store.Reset(); Store.Cascade = true; MustFail(() => Merge(2, 3), "Post-erasure cascade guard detects part loss"); Restored("Cascade, erasure and ownership rolled back");
            Store.Reset(); Store.Entities[2].IsReferenceObject = true; MustFail(() => Merge(2), "Referenced source rejected"); Restored("Reference rejection leaves sources unchanged");
            Store.Reset(); Store.Entities[21].Name = "Existing"; MustFail(() => Merge(2), "Duplicate part name rejected"); Restored("Name conflict leaves sources unchanged");
            Store.Reset(); MustFail(() => Merge(1, 2), "Destination cannot be selected for deletion"); Restored("Invalid target selection leaves drawing unchanged");
            Store.Reset(); Merge(2, 2); Check(Store.Entities[2].IsErased && !Store.Entities[3].IsErased, "Duplicate source IDs processed once");
            Console.WriteLine(checks + " orchestration checks passed; Autodesk native behavior NOT tested."); return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
