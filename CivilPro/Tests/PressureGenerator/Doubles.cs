using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using CivilPro.Models;
namespace Autodesk.AutoCAD.DatabaseServices { public struct ObjectId { readonly int value; public ObjectId(int v){value=v;} public static ObjectId Null=>default;public static bool operator ==(ObjectId a,ObjectId b)=>a.value==b.value;public static bool operator !=(ObjectId a,ObjectId b)=>!(a==b);public override bool Equals(object o)=>o is ObjectId id&&id==this;public override int GetHashCode()=>value;} }
namespace Autodesk.AutoCAD.EditorInput {
 public enum PromptStatus { OK,Cancel } public class PromptSelectionOptions{public string MessageForAdding{get;set;}}
 public class SelectionSet{public ObjectId[] GetObjectIds()=>new[]{new ObjectId(12)};} public class PromptSelectionResult{public PromptStatus Status=>PromptStatus.OK;public SelectionSet Value=>new SelectionSet();}
 public class Editor {class Scope:IDisposable{public void Dispose(){}} public IDisposable StartUserInteraction(IntPtr handle)=>new Scope();public PromptSelectionResult GetSelection(PromptSelectionOptions options)=>new PromptSelectionResult();public void WriteMessage(string text,params object[] args){} }
}
namespace Autodesk.AutoCAD.ApplicationServices { public class Document{public Autodesk.AutoCAD.EditorInput.Editor Editor=new Autodesk.AutoCAD.EditorInput.Editor();} }
namespace CivilPro.Services {
 public class PressureGeneratorChoice{public ObjectId Id,PartsListId;public string Name,Guid;public override string ToString()=>Name;}
 public class PressureGeneratorCatalog{public List<PressureGeneratorChoice> Networks=new List<PressureGeneratorChoice>(),Lists=new List<PressureGeneratorChoice>();public List<PressureGeneratorChoice> Layers=new List<PressureGeneratorChoice>(),Surfaces=new List<PressureGeneratorChoice>();public string Units,Warning;}
 public class PressureGeneratorSelection{public PressureGeneratorSettings Settings;public ObjectId[] Sources;public ObjectId NetworkId,PartsListId,OutputLayerId,SurfaceId;public string PipeGuid,BendGuid;}
 public class PressureGeneratorService {
  public void SelectCreated(Autodesk.AutoCAD.ApplicationServices.Document d,PressureGeneratorResult result){}
  public bool Block;
  public List<PressureGeneratorChoice> Parts(Autodesk.AutoCAD.ApplicationServices.Document d,ObjectId id,bool bend)=>new List<PressureGeneratorChoice>{new PressureGeneratorChoice{Guid=bend?"bend":"pipe",Name=bend?"Fixture elbow":"Fixture pressure pipe"}};
  public List<PressureRoute> Preview(Autodesk.AutoCAD.ApplicationServices.Document d,PressureGeneratorSelection s)=>new List<PressureRoute>{new PressureRoute{Source="UI fixture",Handle="C",Error=Block?"Unsupported test geometry":null,Segments=new List<PressureRouteSegment>{new PressureRouteSegment{Start=new RoutePoint(0,0,0),End=new RoutePoint(10,0,0)}}}};
  public PressureGeneratorResult Generate(Autodesk.AutoCAD.ApplicationServices.Document d,PressureGeneratorSelection s,IList<PressureRoute> p,Action<PressureGeneratorProgress> progress){throw new InvalidOperationException("Native generation is intentionally unavailable in UI fixtures.");}
 }
}


