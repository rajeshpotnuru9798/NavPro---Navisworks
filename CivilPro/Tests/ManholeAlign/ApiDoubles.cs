// Managed SDK doubles for REAL service tests. NOT native Civil 3D geometry/rollback proof.
using System;
using System.Collections.Generic;
using System.Linq;
namespace Autodesk.AutoCAD.Geometry
{
 public struct Point3d{public double X,Y,Z;public Point3d(double x,double y,double z){X=x;Y=y;Z=z;}}
}
namespace Autodesk.AutoCAD.DatabaseServices
{
 public struct ObjectId:IEquatable<ObjectId>{public int Value;public ObjectId(int value){Value=value;}public bool IsNull=>Value==0;public bool IsValid=>Value>0;public bool IsErased=>false;public bool Equals(ObjectId other)=>Value==other.Value;public override bool Equals(object other)=>other is ObjectId id&&Equals(id);public override int GetHashCode()=>Value;public static bool operator==(ObjectId a,ObjectId b)=>a.Equals(b);public static bool operator!=(ObjectId a,ObjectId b)=>!a.Equals(b);}
 public sealed class ObjectIdCollection:List<ObjectId>{}
 public enum OpenMode{ForRead,ForWrite}
 public class DBObject{public ObjectId ObjectId;public virtual DBObject Copy()=> (DBObject)MemberwiseClone();}
 public class LayerTableRecord:DBObject{public bool IsLocked;}
 public sealed class Database
 {
  public Dictionary<int,DBObject> Objects=new Dictionary<int,DBObject>();public TransactionManager TransactionManager;public int Writes;
  public Database(){TransactionManager=new TransactionManager(this);}
 }
 public sealed class TransactionManager{private readonly Database database;public TransactionManager(Database d){database=d;}public Transaction StartTransaction()=>new Transaction(database);}
 public sealed class Transaction:IDisposable
 {
  private readonly Database database;private readonly Dictionary<int,DBObject> working;
  public Transaction(Database d){database=d;working=d.Objects.ToDictionary(p=>p.Key,p=>p.Value.Copy());TestWorld.Current=working;TestWorld.Transactions++;}
  public DBObject GetObject(ObjectId id,OpenMode mode){if(mode==OpenMode.ForWrite)database.Writes++;return working[id.Value];}
  public void Commit(){if(TestWorld.FailCommit)throw new InvalidOperationException("Simulated commit failure");database.Objects=working;TestWorld.Commits++;}
  public void Dispose(){TestWorld.Current=null;TestWorld.Transactions--;}
 }
}
namespace Autodesk.AutoCAD.EditorInput
{
 public sealed class PromptStringOptions{public bool AllowSpaces;public PromptStringOptions(string message){}}
 public sealed class Editor
 {
  public void Regen(){if(TestWorld.FailRegen)throw new InvalidOperationException("Regen failed");}
  public void UpdateScreen(){}
  public void WriteMessage(string text,params object[] args){}
  public IDisposable StartUserInteraction(IntPtr handle){TestWorld.Interactions++;return new Interaction();}
  public void GetString(PromptStringOptions options){}
  private sealed class Interaction:IDisposable{public void Dispose(){}}
 }
}
namespace Autodesk.AutoCAD.ApplicationServices
{
 public sealed class Document
 {
  public Autodesk.AutoCAD.DatabaseServices.Database Database=new Autodesk.AutoCAD.DatabaseServices.Database();public Autodesk.AutoCAD.EditorInput.Editor Editor=new Autodesk.AutoCAD.EditorInput.Editor();
  public IDisposable LockDocument(){TestWorld.Locks++;return new Lock();}private sealed class Lock:IDisposable{public void Dispose(){TestWorld.Locks--;}}
 }
 public static class Application{public static readonly Documents DocumentManager=new Documents();}
 public sealed class Documents{public Document MdiActiveDocument;}
}
namespace Autodesk.Civil{public sealed class PointNotOnEntityException:Exception{}}
namespace Autodesk.Civil.ApplicationServices
{
 public sealed class CivilDocument
 {
  public static CivilDocument GetCivilDocument(Autodesk.AutoCAD.DatabaseServices.Database database)=>new CivilDocument();
  public Autodesk.AutoCAD.DatabaseServices.ObjectIdCollection GetSurfaceIds()=>Ids<Autodesk.Civil.DatabaseServices.Surface>();
  public Autodesk.AutoCAD.DatabaseServices.ObjectIdCollection GetPipeNetworkIds()=>Ids<Autodesk.Civil.DatabaseServices.Network>();
  private Autodesk.AutoCAD.DatabaseServices.ObjectIdCollection Ids<T>(){var result=new Autodesk.AutoCAD.DatabaseServices.ObjectIdCollection();result.AddRange(TestWorld.Current.Where(p=>p.Value is T).Select(p=>new Autodesk.AutoCAD.DatabaseServices.ObjectId(p.Key)));return result;}
 }
}
namespace Autodesk.Civil.DatabaseServices
{
 using Autodesk.AutoCAD.DatabaseServices;using Autodesk.AutoCAD.Geometry;
 public class Entity:DBObject{public bool IsReferenceObject,IsReferenceSubObject;public ObjectId LayerId=new ObjectId(99),StyleId;public string Name;}
 public class Surface:Entity{public bool IsVolumeSurface,IsReferenceValid=true,IsReferenceStale;public double FindElevationAtXY(double x,double y){if(x==99)throw new Autodesk.Civil.PointNotOnEntityException();return TestWorld.Grade;}}
 public sealed class TinSurface:Surface{}
 public sealed class GridSurface:Surface{}
 public enum PartType{StructNull,StructJunction,StructInletOutlet}
 public enum StructureControlSumpType{ByDepth,ByElevation}
 public sealed class Network:Entity
 {
  public ObjectIdCollection Pipes=new ObjectIdCollection(),Structures=new ObjectIdCollection();public ObjectIdCollection GetPipeIds()=>Pipes;public ObjectIdCollection GetStructureIds()=>Structures;
  public override DBObject Copy(){var n=(Network)MemberwiseClone();n.Pipes=new ObjectIdCollection();n.Pipes.AddRange(Pipes);n.Structures=new ObjectIdCollection();n.Structures.AddRange(Structures);return n;}
 }
 public sealed class Pipe:Entity{public ObjectId NetworkId,StartStructureId,EndStructureId;public Point3d StartPoint,EndPoint;public double OuterHeight=1,InnerDiameterOrWidth=0.8;}
 public sealed class Structure:Entity
 {
  public bool InvalidFamily;public ObjectId NetworkId,PartFamilyId,RefSurfaceId,RefAlignmentId,RuleSetStyleId;public string PartFamilyName{get{if(InvalidFamily)throw new InvalidOperationException("Part Family is invalid");return "Circular manhole";}}public string PartSizeName="1200";public Point3d Location;public double SumpElevation=5,Rotation,SurfaceAdjustmentValue,VerticalPipeClearance=0.2;public bool AutomaticRimSurfaceAdjustment=true,OverrideRuleSet;public PartType PartType=PartType.StructJunction;public StructureControlSumpType ControlSumpBy;
  public List<ObjectId> Pipes=new List<ObjectId>();public ObjectIdCollection Pressure=new ObjectIdCollection();private double rim=10;
  public double RimElevation{get=>rim;set{if(TestWorld.FailSetter==ObjectId.Value)throw new InvalidOperationException("Setter failed");double delta=value-rim;rim=value;Location=new Point3d(Location.X,Location.Y,value);if(ControlSumpBy==StructureControlSumpType.ByDepth)SumpElevation+=delta;if(TestWorld.MovePipe){var p=(Pipe)TestWorld.Current[20];p.StartPoint=new Point3d(p.StartPoint.X,p.StartPoint.Y,p.StartPoint.Z+1);}if(TestWorld.CorruptSump)SumpElevation+=1;}}
  public int ConnectedPipesCount=>Pipes.Count;public ObjectId get_ConnectedPipe(int i)=>Pipes[i];public ObjectIdCollection GetConnectedPressurePipeIds()=>Pressure;
  public override DBObject Copy(){var s=(Structure)MemberwiseClone();s.Pipes=new List<ObjectId>(Pipes);s.Pressure=new ObjectIdCollection();s.Pressure.AddRange(Pressure);return s;}
 }
}
namespace CivilPro.ManholeAlign
{
 public sealed class ManholePreviewGraphics:IDisposable{public void Show(IEnumerable<ManholeProposal> rows,double height){TestWorld.Markers+=rows.Count();}public void Dispose(){TestWorld.GraphicsDisposed++;}}
}
internal static class TestWorld
{
 public static Dictionary<int,Autodesk.AutoCAD.DatabaseServices.DBObject> Current;public static double Grade=11;public static int FailSetter,Locks,Transactions,Commits,Interactions,Markers,GraphicsDisposed;public static bool FailCommit,FailRegen,MovePipe,CorruptSump;
}
