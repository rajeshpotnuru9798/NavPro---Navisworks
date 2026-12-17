using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace CivilPro.NwcExport
{
 public sealed class NwcItem { public string Handle{get;set;} public string Category{get;set;} public string Type{get;set;} public string Layer{get;set;} }
 public static class NwcPolicy
 {
  public static string Category(IEnumerable<string> hierarchy)
  {
   var names=hierarchy.ToArray();
   foreach(string name in names){switch(name){case "PressurePipe":return "Pressure Pipes";case "PressureFitting":return "Pressure Fittings";case "PressureAppurtenance":return "Appurtenances";case "Pipe":return "Gravity Pipes";case "Structure":return "Structures";case "Surface":return "Surfaces";case "Alignment":return "Alignments";case "FeatureLine":return "Feature Lines";case "Corridor":return "Corridors";case "Grading":return "Grading";case "Solid3d":return "3D Solids";case "BlockReference":return "Blocks / XREFs (whole insertion)";case "Label":case "LabelBase":case "MText":case "DBText":case "Dimension":return "Labels / Text / Dimensions";case "Polyline":case "Polyline2d":case "Polyline3d":case "Line":case "Arc":case "Spline":case "Circle":return "Lines / Polylines / Curves";case "SubDMesh":case "PolyFaceMesh":case "Face":return "Meshes / Faces";}}
   return names.Contains("CivilEntity")?"Other Civil elements":"Other model-space elements";
  }
  public static IList<NwcItem> Filter(IEnumerable<NwcItem> items,ISet<string> categories)=>items.Where(x=>categories.Contains(x.Category)).GroupBy(x=>x.Handle,StringComparer.OrdinalIgnoreCase).Select(x=>x.First()).ToList();
  public static string Output(string folder,string filename)
  {
   if(string.IsNullOrWhiteSpace(folder)||!Directory.Exists(folder))throw new ArgumentException("Choose an existing output folder.");
   filename=(filename??"").Trim();if(filename.EndsWith(".nwc",StringComparison.OrdinalIgnoreCase))filename=filename.Substring(0,filename.Length-4);
   if(filename.Length==0||filename.Length>120||filename.IndexOfAny(Path.GetInvalidFileNameChars())>=0||filename.EndsWith(".")||filename.EndsWith(" "))throw new ArgumentException("Enter a valid NWC file name (maximum 120 characters, without a folder).");
   string stem=filename.Split('.')[0].ToUpperInvariant();if(new[]{"CON","PRN","AUX","NUL","COM1","COM2","COM3","COM4","COM5","COM6","COM7","COM8","COM9","LPT1","LPT2","LPT3","LPT4","LPT5","LPT6","LPT7","LPT8","LPT9"}.Contains(stem))throw new ArgumentException("This file name is reserved by Windows.");
   string path=Path.Combine(Path.GetFullPath(folder),filename+".nwc");if(File.Exists(path)||Directory.Exists(path))throw new ArgumentException("An output with that name already exists. Choose another name; existing files are never overwritten.");return path;
  }
  public static void VerifyScope(IEnumerable<string> expected,IEnumerable<string> actual)
  {var a=new HashSet<string>(expected,StringComparer.OrdinalIgnoreCase);var b=new HashSet<string>(actual,StringComparer.OrdinalIgnoreCase);if(a.Count==0||!a.SetEquals(b))throw new InvalidOperationException("The temporary drawing does not contain exactly the selected model-space objects. Civil dependencies may have added objects. Export stopped; reduce the selection or export with Autodesk NWCOUT directly.");}
 }
}
