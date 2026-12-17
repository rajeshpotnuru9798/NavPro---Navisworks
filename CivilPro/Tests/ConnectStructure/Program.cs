// REAL service with managed transaction/SDK doubles. Not native geometry/Undo tests.
using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.Civil.DatabaseServices;
using CivilPro.Models;
using CivilPro.Services;
internal static class Drawing
{
    public static Dictionary<int,DBObject> Objects;
    public static int FailPipe;public static bool CorruptOpposite,CorruptCoordinates,DropExisting,FailCommit,FailRegen;
    public static int LockDepth,TransactionDepth;
    public static void Reset()
    {
        FailPipe=LockDepth=TransactionDepth=0;CorruptOpposite=CorruptCoordinates=DropExisting=FailCommit=FailRegen=false;
        Objects=new Dictionary<int,DBObject>{[99]=new LayerTableRecord(),[1]=new Network{ObjectId=new ObjectId(1),Name="Gravity A",Pipes=new ObjectIdCollection{new ObjectId(12),new ObjectId(13)},Structures=new ObjectIdCollection{new ObjectId(11)}},[2]=new Network{ObjectId=new ObjectId(2),Name="Gravity B",Structures=new ObjectIdCollection{new ObjectId(21)}},[3]=new PressurePipeNetwork{ObjectId=new ObjectId(3),Name="Pressure",Pipes=new ObjectIdCollection{new ObjectId(31),new ObjectId(32)}}};
        foreach(int id in new[]{11,21})Objects[id]=new Structure{ObjectId=new ObjectId(id),NetworkId=new ObjectId(id==11?1:2),Name="Structure "+id,Location=new Point3d(0,0,0)};
        foreach(int id in new[]{12,13})Objects[id]=new Pipe{ObjectId=new ObjectId(id),NetworkId=new ObjectId(1),Name="Gravity pipe "+id,StartPoint=new Point3d(1,0,0),EndPoint=new Point3d(10,0,0)};
        foreach(int id in new[]{31,32})Objects[id]=new PressurePipe{ObjectId=new ObjectId(id),NetworkId=new ObjectId(3),Name="Pressure pipe "+id,StartPoint=new Point3d(1,0,0),EndPoint=new Point3d(10,0,0)};
    }
    public static T Get<T>(int id)where T:DBObject=>(T)Objects[id];
    public static void Native(int id)
    {if(LockDepth!=1||TransactionDepth!=1)throw new Exception("Missing lock/transaction");if(id==FailPipe)throw new InvalidOperationException("Injected native connection failure");}
}
namespace Autodesk.AutoCAD.Geometry
{
    public struct Point3d
    {public double X,Y,Z;public Point3d(double x,double y,double z){X=x;Y=y;Z=z;}public double DistanceTo(Point3d p)=>Math.Sqrt((X-p.X)*(X-p.X)+(Y-p.Y)*(Y-p.Y)+(Z-p.Z)*(Z-p.Z));}
}
namespace Autodesk.AutoCAD.DatabaseServices
{
    public struct ObjectId
    {
        public int Value;public ObjectId(int value){Value=value;}public static ObjectId Null=>new ObjectId(0);public bool IsNull=>Value==0;public bool IsErased=>Drawing.Objects[Value].IsErased;
        public static bool operator ==(ObjectId a,ObjectId b)=>a.Value==b.Value;public static bool operator !=(ObjectId a,ObjectId b)=>a.Value!=b.Value;
        public override bool Equals(object o)=>o is ObjectId id&&id.Value==Value;public override int GetHashCode()=>Value;
    }
    public class DBObject{public bool IsErased;public virtual DBObject Copy()=>(DBObject)MemberwiseClone();}
    public sealed class LayerTableRecord:DBObject{public bool IsLocked;}
    public sealed class ObjectIdCollection:List<ObjectId>{}
    public enum OpenMode{ForRead,ForWrite}
    public sealed class Database{public TransactionManager TransactionManager{get;}=new TransactionManager();}
    public sealed class TransactionManager{public Transaction StartTransaction()=>new Transaction();}
    public sealed class Transaction:IDisposable
    {
        private readonly Dictionary<int,DBObject> snapshot=Drawing.Objects.ToDictionary(p=>p.Key,p=>p.Value.Copy());private bool committed;
        public Transaction(){Drawing.TransactionDepth++;}
        public DBObject GetObject(ObjectId id,OpenMode mode)=>Drawing.Objects[id.Value];
        public void Commit(){if(Drawing.FailCommit)throw new InvalidOperationException("Injected commit failure");committed=true;}
        public void Dispose(){Drawing.TransactionDepth--;if(!committed)Drawing.Objects=snapshot;}
    }
}
namespace Autodesk.AutoCAD.ApplicationServices
{
    public sealed class Document{public Database Database{get;}=new Database();public Editor Editor{get;}=new Editor();public IDisposable LockDocument()=>new DocLock();}
    public sealed class DocLock:IDisposable{public DocLock(){Drawing.LockDepth++;}public void Dispose(){Drawing.LockDepth--;}}
    public sealed class Editor{public void WriteMessage(string s,params object[] args){}public void Regen(){if(Drawing.FailRegen)throw new InvalidOperationException("Injected regen failure");}}
}
namespace Autodesk.Civil.ApplicationServices
{
    public sealed class CivilDocument
    {
        public static CivilDocument GetCivilDocument(Database d)=>new CivilDocument();
        public ObjectIdCollection GetPipeNetworkIds(){var ids=new ObjectIdCollection();ids.AddRange(Drawing.Objects.Values.OfType<Network>().Select(n=>n.ObjectId));return ids;}
    }
}
namespace Autodesk.Civil.DatabaseServices
{
    public class Entity:DBObject{public ObjectId ObjectId,LayerId=new ObjectId(99),StyleId=new ObjectId(98);public string Name;public bool IsReferenceObject,IsReferenceSubObject;}
    public sealed class Network:Entity{public ObjectIdCollection Pipes=new ObjectIdCollection(),Structures=new ObjectIdCollection();public ObjectIdCollection GetPipeIds()=>Pipes;public ObjectIdCollection GetStructureIds()=>Structures;}
    public sealed class PressurePipeNetwork:Entity{public ObjectIdCollection Pipes=new ObjectIdCollection();public List<PressurePipeRun> PipeRuns=new List<PressurePipeRun>();public ObjectIdCollection GetPipeIds()=>Pipes;}
    public sealed class PressurePipeRun{public string Name="Run";public ObjectIdCollection Parts=new ObjectIdCollection();public ObjectIdCollection GetPartIds()=>Parts;}
    public static class CivilDocumentPressurePipesExtension
    {public static ObjectIdCollection GetPressurePipeNetworkIds(Autodesk.Civil.ApplicationServices.CivilDocument civil){var ids=new ObjectIdCollection();ids.AddRange(Drawing.Objects.Values.OfType<PressurePipeNetwork>().Select(n=>n.ObjectId));return ids;}}
    public sealed class Structure:Entity
    {
        public ObjectId NetworkId;public Point3d Location;public HashSet<ObjectId> Gravity=new HashSet<ObjectId>(),Pressure=new HashSet<ObjectId>();
        public int ConnectedPipesCount=>Gravity.Count;public ObjectId get_ConnectedPipe(int i)=>Gravity.ElementAt(i);
        public ObjectIdCollection GetConnectedPressurePipeIds(){var ids=new ObjectIdCollection();ids.AddRange(Pressure);return ids;}
        public override DBObject Copy(){var c=(Structure)MemberwiseClone();c.Gravity=new HashSet<ObjectId>(Gravity);c.Pressure=new HashSet<ObjectId>(Pressure);return c;}
    }
    public enum ConnectorPositionType{Start,End}
    public sealed class Pipe:Entity
    {
        public ObjectId NetworkId,StartStructureId,EndStructureId;public Point3d StartPoint,EndPoint;
        public void ConnectToStructure(ConnectorPositionType end,ObjectId target,bool force)
        {
            Drawing.Native(ObjectId.Value);if(force)throw new Exception("Force must be false");var structure=Drawing.Get<Structure>(target.Value);
            if(end==ConnectorPositionType.Start){if(!StartStructureId.IsNull)throw new Exception("Occupied start overwritten");StartStructureId=target;StartPoint=structure.Location;}else{if(!EndStructureId.IsNull)throw new Exception("Occupied end overwritten");EndStructureId=target;EndPoint=structure.Location;}
            if(Drawing.DropExisting)structure.Gravity.Clear();structure.Gravity.Add(ObjectId);
            if(Drawing.CorruptCoordinates)EndPoint=new Point3d(double.NaN,0,0);
        }
    }
    public sealed class PressurePartConnection{public bool Open=true;public ObjectId ConnectedId;public int ConnectedIndex=-1;public PressurePartConnection Copy()=>(PressurePartConnection)MemberwiseClone();}
    public sealed class PressurePipe:Entity
    {
        public ObjectId NetworkId;public Point3d StartPoint,EndPoint;public int ConnectionCount=>2;
        public ObjectId[] Structures=new ObjectId[2];public PressurePartConnection[] Ports={new PressurePartConnection(),new PressurePartConnection()};
        public PressurePartConnection GetConnectionAt(int port)=>Ports[port];public ObjectId GetConnectedStructureIdAt(int port)=>Structures[port];
        public void ConnectToStructure(ObjectId target)
        {
            Drawing.Native(ObjectId.Value);var structure=Drawing.Get<Structure>(target.Value);int port=Ports[0].Open&&Structures[0].IsNull?0:1;
            if(!Ports[port].Open||!Structures[port].IsNull)throw new Exception("Occupied pressure port overwritten");
            Structures[port]=target;Ports[port].Open=false;Ports[port].ConnectedId=target;if(port==0)StartPoint=structure.Location;else EndPoint=structure.Location;structure.Pressure.Add(ObjectId);
            if(Drawing.CorruptOpposite)Ports[1-port].Open=!Ports[1-port].Open;
        }
        public override DBObject Copy(){var c=(PressurePipe)MemberwiseClone();c.Structures=(ObjectId[])Structures.Clone();c.Ports=Ports.Select(p=>p.Copy()).ToArray();return c;}
    }
}
internal static class Program
{
    private static int checks;private static void Check(bool condition,string text){if(!condition)throw new Exception("FAIL: "+text);checks++;Console.WriteLine("PASS: "+text);}
    private static void Fails(Action action,string text){try{action();}catch(InvalidOperationException){Check(true,text);return;}catch(ArgumentException){Check(true,text);return;}throw new Exception("FAIL: "+text);}
    private static StructureConnectionResult Connect(bool pressure,int target,params int[] pipes)=>new StructureConnectionService().Connect(new Document(),new ConnectionNetworkOption{Id=new ObjectId(pressure?3:1),Kind=pressure?ConnectionNetworkKind.Pressure:ConnectionNetworkKind.Gravity},new ObjectId(target),pipes.Select(i=>new ObjectId(i)).ToList(),GravityConnectionEnd.NearestOpen,(_,__,___,____,_____)=>{});
    private static void Restored(string text)=>Check(Drawing.Get<Pipe>(12).StartStructureId.IsNull&&Drawing.Get<Structure>(11).Gravity.Count==0&&Drawing.LockDepth==0&&Drawing.TransactionDepth==0,text);
    private static int Main()
    {
        try
        {
            Check(StructureConnectionPlanner.GravityEnd(true,true,1,2,GravityConnectionEnd.NearestOpen)==0,"Nearest open start chosen");
            Check(StructureConnectionPlanner.GravityEnd(false,true,1,2,GravityConnectionEnd.NearestOpen)==1,"Occupied nearer end is never chosen");
            Check(StructureConnectionPlanner.GravityEnd(true,false,1,2,GravityConnectionEnd.NearestOpen)==0,"Sole open start chosen");
            Check(StructureConnectionPlanner.GravityEnd(true,true,1,2,GravityConnectionEnd.End)==1,"Explicit end honored");
            Fails(()=>StructureConnectionPlanner.GravityEnd(false,true,1,2,GravityConnectionEnd.Start),"Occupied explicit start blocked");
            Fails(()=>StructureConnectionPlanner.GravityEnd(false,false,1,2,GravityConnectionEnd.NearestOpen),"Fully occupied pipe blocked");
            Fails(()=>StructureConnectionPlanner.GravityEnd(true,true,double.NaN,2,GravityConnectionEnd.NearestOpen),"Nonfinite distances blocked");
            Drawing.Reset();var result=Connect(false,11,12,13);Check(result.Connected==2&&Drawing.Get<Structure>(11).Gravity.Count==2,"Gravity batch uses real service with both-sided verification");
            Check(Drawing.Get<Pipe>(12).EndPoint.X==10&&Drawing.Get<Pipe>(12).NetworkId.Value==1&&Drawing.Get<Structure>(11).NetworkId.Value==1,"Opposite endpoint and memberships retained");
            result=Connect(false,11,12,12);Check(result.Selected==1&&result.AlreadyConnected==1&&!result.DrawingModified,"Duplicate selection deduplicated and already-connected pipe skipped");
            Drawing.Reset();Drawing.FailPipe=13;Fails(()=>Connect(false,11,12,13),"Later native failure detected");Restored("Earlier connection rolled back");
            Drawing.Reset();Drawing.DropExisting=true;Fails(()=>Connect(false,11,12,13),"Lost earlier structure-side link detected");Restored("Structure-link loss rolled back");
            Drawing.Reset();Drawing.FailCommit=true;Fails(()=>Connect(false,11,12),"Commit failure detected");Restored("Commit failure rolled back");
            Drawing.Reset();Drawing.Get<Structure>(11).Location=new Point3d(double.NaN,0,0);Fails(()=>Connect(false,11,12),"Invalid target coordinates blocked");Restored("Invalid target leaves pipes unchanged");
            Drawing.Reset();Drawing.CorruptCoordinates=true;Fails(()=>Connect(false,11,12),"Nonfinite native endpoint detected");Restored("Nonfinite native geometry rolled back");
            Drawing.Reset();Drawing.Get<Pipe>(13).IsReferenceObject=true;Fails(()=>Connect(false,11,12,13),"Reference pipe blocked in preflight");Restored("All preflight guards leave drawing unchanged");
            Drawing.Reset();Drawing.Get<LayerTableRecord>(99).IsLocked=true;Fails(()=>Connect(false,11,12),"Locked layer rejected");
            Drawing.Reset();Fails(()=>Connect(false,21,12),"Cross-network gravity connection blocked without membership transfer");
            Drawing.Reset();Fails(()=>Connect(false,11,31),"Wrong-network/type pipe ID blocked");
            Drawing.Reset();Drawing.Get<Pipe>(12).StartStructureId=new ObjectId(21);Connect(false,11,12);Check(Drawing.Get<Pipe>(12).StartStructureId.Value==21&&Drawing.Get<Pipe>(12).EndStructureId.Value==11,"Occupied opposite gravity attachment preserved");
            Drawing.Reset();result=Connect(true,21,31,32);Check(result.Connected==2&&Drawing.Get<Structure>(21).Pressure.Count==2,"Pressure pipes associate with an existing gravity structure");
            Check(Drawing.Get<PressurePipe>(31).NetworkId.Value==3&&Drawing.Get<Structure>(21).NetworkId.Value==2,"Pressure and structure retain different owners");
            Drawing.Reset();Drawing.Get<PressurePipe>(31).Ports[0].Open=false;Drawing.Get<PressurePipe>(31).Ports[0].ConnectedId=new ObjectId(32);Drawing.Get<PressurePipe>(31).Ports[0].ConnectedIndex=1;Connect(true,21,31);
            Check(Drawing.Get<PressurePipe>(31).Ports[0].ConnectedId.Value==32&&Drawing.Get<PressurePipe>(31).Structures[1].Value==21,"Existing pressure-part connection retained at opposite port");
            Drawing.Reset();Drawing.CorruptOpposite=true;Fails(()=>Connect(true,21,31),"Pressure opposite-port corruption detected");Check(Drawing.Get<PressurePipe>(31).Structures.All(id=>id.IsNull)&&Drawing.Get<Structure>(21).Pressure.Count==0,"Pressure corruption rolled back");
            Drawing.Reset();Drawing.Get<PressurePipe>(31).Ports[0].Open=Drawing.Get<PressurePipe>(31).Ports[1].Open=false;Fails(()=>Connect(true,21,31),"Closed pressure ports not force-disconnected");
            Drawing.Reset();Drawing.Get<PressurePipeNetwork>(3).PipeRuns.Add(new PressurePipeRun{Parts=new ObjectIdCollection{new ObjectId(31),new ObjectId(32)}});Fails(()=>Connect(true,21,31,32),"Two planned pipes from same run blocked");
            Drawing.Reset();Drawing.Get<PressurePipeNetwork>(3).PipeRuns.Add(new PressurePipeRun{Parts=new ObjectIdCollection{new ObjectId(31),new ObjectId(32)}});Drawing.Get<Structure>(21).Pressure.Add(new ObjectId(31));Fails(()=>Connect(true,21,32),"Existing same-run structure connection blocks second pipe");
            Drawing.Reset();Drawing.FailRegen=true;Check(Connect(false,11,12).Connected==1,"Postcommit regen failure not mislabeled rollback");
            Drawing.Reset();var catalog=new StructureConnectionService().Inspect(new Document());Check(catalog.Networks.Count==3&&catalog.Structures.Count==2,"Catalog enumerates gravity/pressure networks and structures");
            Check(new StructureConnectionService().Pipes(new Document(),catalog.Networks.Single(n=>n.Kind==ConnectionNetworkKind.Pressure)).Count==2,"Pressure selection inventory works with doubles");
            Console.WriteLine(checks+" planner/transaction orchestration checks passed. Autodesk native connection, geometry/rules, profiles and Undo NOT tested.");return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
