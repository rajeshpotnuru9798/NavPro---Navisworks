using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
namespace CivilPro.Workflows
{
 public enum WorkflowKind { XrefPathManager,DrawingIssuePackageManager,TrenchQuantityCalculator,CrossingAnnotationAssistant,PressureFittingAuditor,UtilityClearanceChecker,PipeCoverManager,BatchProfileBuilder,PlanProfileSheetAssistant,EarthworkZoneQuantities,SurfaceChangeComparator,SurfaceQualityChecker,SmartNetworkRenamer,PipeLoweringDesigner,NetworkImportFromExcel,BatchPartsSwapper,BatchPipeSlopeEditor,DisconnectedNetworkFinder }
 public enum WorkflowFieldType { Text,Number,Boolean,Choice,Folder,File,Files }
 public sealed class WorkflowChoice { public string Key,Name;public override string ToString()=>Name; }
 public sealed class WorkflowField
 {
  public string Key,Label,Value,Help;public WorkflowFieldType Type;public double Minimum=-1000000,Maximum=1000000;public int Decimals=3;public List<WorkflowChoice> Choices=new List<WorkflowChoice>();
 }
 public sealed class WorkflowDefinition
 {
  public WorkflowKind Kind;public string Title,Help,Panel,Command,Parent;public bool CanApply,CanPick=true,UsesSources=true;public string Action="Apply checked rows";public List<WorkflowField> Fields=new List<WorkflowField>();
 }
 public sealed class WorkflowRequest
 {
  public WorkflowKind Kind;public List<string> Sources=new List<string>();public Dictionary<string,string> Values=new Dictionary<string,string>(StringComparer.Ordinal);
  public string Text(string key,string fallback=""){string value;return Values.TryGetValue(key,out value)?value:fallback;}
  public bool Flag(string key,bool fallback=false){bool value;return bool.TryParse(Text(key),out value)?value:fallback;}
  public double Number(string key,double fallback=0){string text=Text(key);if(text.Length==0)return fallback;double n;if(!double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out n)||!WorkflowMath.Finite(n))throw new ArgumentException("Enter a finite number for "+key+".");return n;}
  public WorkflowRequest Copy()=>new WorkflowRequest{Kind=Kind,Sources=Sources.ToList(),Values=new Dictionary<string,string>(Values,StringComparer.Ordinal)};
  public string Stamp=>Kind+"|"+string.Join(";",Sources.OrderBy(s=>s,StringComparer.Ordinal))+"|"+string.Join(";",Values.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>p.Key+"="+p.Value));
 }
 public sealed class WorkflowCatalog { public string Drawing,Units,Notes;public List<WorkflowChoice> Sources=new List<WorkflowChoice>();public List<WorkflowField> Fields=new List<WorkflowField>(); }
 public sealed class WorkflowRow
 {
  public bool Include{get;set;}=true;public string Key{get;set;}public string Name{get;set;}public string Status{get;set;}="Ready";public string Before{get;set;}public string After{get;set;}public double? Quantity{get;set;}public string Unit{get;set;}public string ObjectType{get;set;}public string Style{get;set;}public string Details{get;set;}public double? X{get;set;}public double? Y{get;set;}public double? Z{get;set;}
  public Dictionary<string,string> Data=new Dictionary<string,string>(StringComparer.Ordinal);
  public bool Ready=>Status=="Ready";
  public string Stamp=>Key+"|"+Name+"|"+Status+"|"+Before+"|"+After+"|"+Quantity+"|"+string.Join(";",Data.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>p.Key+"="+p.Value));
 }
 public sealed class WorkflowPlan
 {
  public WorkflowRequest Request;public List<WorkflowRow> Rows=new List<WorkflowRow>();public string Summary,Notes,DrawingStamp;
  public string Signature=>WorkflowMath.Hash(DrawingStamp+"|"+Request.Stamp+"|"+string.Join("\n",Rows.Select(r=>r.Stamp)));
 }
 public sealed class WorkflowProgress {public string Stage;public int Done,Total;public TimeSpan Elapsed;public bool Native;}
 public interface INativeWorkflowHandoff { bool CloseAfterApply {get;} }
 public interface IWorkflowHost:IDisposable
 {
  WorkflowCatalog Catalog(WorkflowRequest request);IList<string> Pick(IntPtr owner,WorkflowKind kind);WorkflowPlan Preview(WorkflowRequest request,Action<WorkflowProgress> progress);string Apply(WorkflowPlan plan,IList<string> checkedKeys,Action<WorkflowProgress> progress);void Zoom(WorkflowRow row);string Export(WorkflowPlan plan,string path);void Template(string path);
 }
 public struct WPoint
 {
  public double X,Y,Z;public WPoint(double x,double y,double z){X=x;Y=y;Z=z;}
  public static WPoint operator +(WPoint a,WPoint b)=>new WPoint(a.X+b.X,a.Y+b.Y,a.Z+b.Z);public static WPoint operator -(WPoint a,WPoint b)=>new WPoint(a.X-b.X,a.Y-b.Y,a.Z-b.Z);public static WPoint operator *(WPoint a,double f)=>new WPoint(a.X*f,a.Y*f,a.Z*f);
  public double Dot(WPoint p)=>X*p.X+Y*p.Y+Z*p.Z;public double Length=>Math.Sqrt(Dot(this));public WPoint Unit()=>Length>1e-12?this*(1/Length):throw new ArgumentException("Zero direction.");
  public override string ToString()=>X.ToString("R",CultureInfo.InvariantCulture)+","+Y.ToString("R",CultureInfo.InvariantCulture)+","+Z.ToString("R",CultureInfo.InvariantCulture);
  public static WPoint Parse(string text){var p=text.Split(',');if(p.Length!=3)throw new FormatException("Invalid point.");return new WPoint(double.Parse(p[0],CultureInfo.InvariantCulture),double.Parse(p[1],CultureInfo.InvariantCulture),double.Parse(p[2],CultureInfo.InvariantCulture));}
 }
 public static class WorkflowMath
 {
  public static bool Finite(double n)=>!double.IsNaN(n)&&!double.IsInfinity(n);
  public static string N(double n)=>n.ToString("R",CultureInfo.InvariantCulture);
  public static string Hash(string text){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-","");}
  public static void Positive(double n,string name,bool zero=false){if(!Finite(n)||(zero?n<0:n<=0))throw new ArgumentException(name+" must be "+(zero?"nonnegative":"positive")+" and finite.");}
  public static bool Crossing(WPoint a,WPoint b,WPoint c,WPoint d,out double first,out double second)
  {
   var u=b-a;var v=d-c;double denominator=u.X*v.Y-u.Y*v.X;first=second=0;if(Math.Abs(denominator)<1e-12)return false;var w=c-a;first=(w.X*v.Y-w.Y*v.X)/denominator;second=(w.X*u.Y-w.Y*u.X)/denominator;return first>=0&&first<=1&&second>=0&&second<=1;
  }
  public static bool Inside(IList<WPoint> polygon,double x,double y)
  {
   bool inside=false;for(int i=0,j=polygon.Count-1;i<polygon.Count;j=i++){var a=polygon[i];var b=polygon[j];if((a.Y>y)!=(b.Y>y)&&x<(b.X-a.X)*(y-a.Y)/(b.Y-a.Y)+a.X)inside=!inside;}return inside;
  }
  public static double TrenchArea(double depth,double bottomWidth,double sideSlope){Positive(depth,"Excavation depth",true);Positive(bottomWidth,"Trench width");Positive(sideSlope,"Side slope",true);return depth*(bottomWidth+sideSlope*depth);}
  public static double Integrate(IList<double> areas,double length)
  {if(areas==null||areas.Count<2)throw new ArgumentException("At least two samples are required.");Positive(length,"Length");double total=0;for(int i=1;i<areas.Count;i++){Positive(areas[i-1],"Area",true);Positive(areas[i],"Area",true);total+=(areas[i-1]+areas[i])*.5*length/(areas.Count-1);}return total;}
  public static List<WPoint> Lowering(WPoint start,WPoint end,double centerFraction,double bottomLength,double depth,double angleDegrees)
  {
   Positive(bottomLength,"Lowered length");Positive(depth,"Lowering depth");if(angleDegrees<=0||angleDegrees>=90)throw new ArgumentException("Transition angle must be between 0 and 90 degrees.");if(centerFraction<=0||centerFraction>=1)throw new ArgumentException("Centre fraction must be between 0 and 1.");
   var delta=end-start;double horizontal=Math.Sqrt(delta.X*delta.X+delta.Y*delta.Y);Positive(horizontal,"Horizontal pipe length");double transition=depth/Math.Tan(angleDegrees*Math.PI/180),center=centerFraction*horizontal;double[] distances={0,center-bottomLength/2-transition,center-bottomLength/2,center+bottomLength/2,center+bottomLength/2+transition,horizontal};
   if(distances[1]<=0||distances[4]>=horizontal)throw new ArgumentException("Lowering and transitions do not fit within the selected pipe.");var result=distances.Select(d=>start+delta*(d/horizontal)).ToList();result[2]=result[2]+new WPoint(0,0,-depth);result[3]=result[3]+new WPoint(0,0,-depth);return result;
  }
  public static string SafeName(string name)
  {if(string.IsNullOrWhiteSpace(name)||name.Length>128||name.IndexOfAny("<>/\\:;?*|\"=".ToCharArray())>=0||name.Any(char.IsControl))throw new ArgumentException("Use a nonempty name up to 128 characters without reserved punctuation.");return name.Trim();}
  public static void ValidateSelection(WorkflowPlan plan,IList<string> keys)
  {if(plan==null||keys==null||keys.Count==0||keys.Distinct().Count()!=keys.Count||keys.Any(k=>!plan.Rows.Any(r=>r.Key==k&&r.Ready)))throw new ArgumentException("Choose checked Ready rows from the current preview.");}
 }
}



