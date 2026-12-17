using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.Civil.ApplicationServices;
using Autodesk.Civil.DatabaseServices;
using CadApplication=Autodesk.AutoCAD.ApplicationServices.Application;
using CivilEntity=Autodesk.Civil.DatabaseServices.Entity;
using CivilSurface=Autodesk.Civil.DatabaseServices.Surface;

namespace CivilPro.NetworkInsights
{
    /// <summary>Installed 2024 public API only. All database objects stay on the host UI thread.</summary>
    public sealed class NetworkInsightReader:INetworkInsightReader
    {
        private readonly Document document;private readonly int thread=System.Threading.Thread.CurrentThread.ManagedThreadId;
        private readonly Dictionary<string,ObjectId> networks=new Dictionary<string,ObjectId>();
        private readonly Dictionary<string,ObjectId> profiles=new Dictionary<string,ObjectId>();
        public NetworkInsightReader(Document document){this.document=document??throw new ArgumentNullException(nameof(document));}
        private void Check(){if(thread!=System.Threading.Thread.CurrentThread.ManagedThreadId||CadApplication.DocumentManager.MdiActiveDocument!=document)throw new InvalidOperationException("The active drawing changed. Close and reopen this tool.");}
        private static bool Valid(ObjectId id)=>!id.IsNull&&id.IsValid&&!id.IsErased;
        private static string Handle(ObjectId id)=>Valid(id)?id.Handle.ToString():"";
        private static bool IsReference(CivilEntity e)=>e.IsReferenceObject||e.IsReferenceSubObject;
        public InsightCatalog Inspect()
        {
            Check();networks.Clear();profiles.Clear();var result=new InsightCatalog{Drawing=System.IO.Path.GetFileName(document.Name),Unit="drawing units"};
            using(document.LockDocument())using(var tr=document.Database.TransactionManager.StartTransaction())
            {
                var civil=CivilDocument.GetCivilDocument(document.Database);
                try{var zone=civil.Settings.DrawingSettings.UnitZoneSettings;string units=zone.DrawingUnits.ToString();result.Unit=units=="Meters"?"m":units=="Feet"?(zone.ImperialToMetricConversion.ToString()=="UsSurveyFoot"?"US survey ft":"ft"):"drawing units";}catch(Exception ex){result.Notes.Add("Drawing units/foot definition unavailable: "+ex.Message);}
                Action<ObjectId,string> add=(id,kind)=>
                {
                    try{var e=(CivilEntity)tr.GetObject(id,OpenMode.ForRead);string key=kind+":"+Handle(id);networks.Add(key,id);result.Networks.Add(new NetworkChoice{Key=key,Kind=kind,Name=e.Name,Reference=IsReference(e)});}
                    catch(Exception ex){result.Notes.Add("Network inventory "+Handle(id)+": "+ex.Message);}
                };
                foreach(ObjectId id in civil.GetPipeNetworkIds())add(id,"Gravity");
                foreach(ObjectId id in CivilDocumentPressurePipesExtension.GetPressurePipeNetworkIds(civil))add(id,"Pressure");
                foreach(ObjectId id in civil.GetAlignmentIds())
                {
                    try
                    {
                        var alignment=(Alignment)tr.GetObject(id,OpenMode.ForRead);
                        foreach(ObjectId profileId in alignment.GetProfileIds())
                        {
                            try{var p=(Profile)tr.GetObject(profileId,OpenMode.ForRead);string key=Handle(profileId);profiles.Add(key,profileId);result.Profiles.Add(new ProfileChoice{Key=key,Name=p.Name,Alignment=alignment.Name,Type=p.ProfileType.ToString()});}
                            catch(Exception ex){result.Notes.Add("Profile inventory "+Handle(profileId)+": "+ex.Message);}
                        }
                    }catch(Exception ex){result.Notes.Add("Alignment/profile inventory "+Handle(id)+": "+ex.Message);}
                }
            }
            result.Networks=result.Networks.OrderBy(n=>n.Kind).ThenBy(n=>n.Name).ToList();result.Profiles=result.Profiles.OrderBy(p=>p.Alignment).ThenBy(p=>p.Name).ToList();return result;
        }
        private static string Text(Func<string> get,string field,List<string> notes){try{return get();}catch(Exception ex){notes.Add(field+": "+ex.Message);return null;}}
        private static double? Number(Func<double> get,string field,List<string> notes)
        {try{double v=get();if(InsightMath.Finite(v))return v;notes.Add(field+": nonfinite native value");}catch(Exception ex){notes.Add(field+": "+ex.Message);}return null;}
        private static string Connection(Func<ObjectId> get,List<string> notes)
        {try{var id=get();if(!id.IsNull&&!Valid(id))notes.Add("Connected object is invalid/erased.");return Handle(id);}catch(Exception ex){notes.Add("Connection: "+ex.Message);return null;}}
        private static string GravityConnection(Func<ObjectId> get,List<string> notes,Transaction tr)
        {
            try{var id=get();if(!Valid(id))return "";var structure=tr.GetObject(id,OpenMode.ForRead) as Structure;if(structure==null){notes.Add("Gravity endpoint does not reference a Structure: "+Handle(id));return "";}if(structure.PartType==PartType.StructNull){notes.Add("Endpoint connects to non-physical null structure "+Handle(id));return "";}return Handle(id);}
            catch(Exception ex){notes.Add("Gravity connection: "+ex.Message);return null;}
        }
        private static void Cover(UtilityRecord record,ObjectId surfaceId,Func<double> get,Transaction tr)
        {
            try
            {
                if(!Valid(surfaceId)){record.CoverNote="No valid reference surface assigned; native zero-surface fallback is not accepted.";return;}
                var surface=tr.GetObject(surfaceId,OpenMode.ForRead) as CivilSurface;
                if(surface==null||surface.IsVolumeSurface||(surface.IsReferenceObject&&(!surface.IsReferenceValid||surface.IsReferenceStale))){record.CoverNote="Reference surface is invalid, stale or a volume surface.";return;}
                double cover=get();if(!InsightMath.Finite(cover)){record.CoverNote="Native minimum cover is nonfinite.";return;}record.MinimumCover=cover;
            }catch(Exception ex){record.CoverNote="Reference-surface cover unavailable: "+ex.Message;}
        }
        private static void SampleProfile(UtilityRecord record,ObjectId alignmentId,Func<double,Point3d> point,Profile profile,Alignment alignment,InsightRequest request)
        {
            record.ProfileRequested=request.ProfileSamples;
            if(profile==null){record.ProfileNote="No design profile selected.";return;}
            if(!Valid(alignmentId)||alignmentId!=profile.AlignmentId){record.ProfileNote="Pipe alignment reference does not match the selected profile's alignment.";return;}
            if(point==null){record.ProfileNote="Curved pressure geometry is not sampled; no chord approximation is used.";return;}
            if(!InsightMath.Valid(record.OuterHeight)||record.OuterHeight<=0){record.ProfileNote="Outside pipe height/diameter unavailable.";return;}
            var failures=new HashSet<string>();
            for(int i=0;i<request.ProfileSamples;i++)
            {
                try
                {
                    var p=point((double)i/(request.ProfileSamples-1));double station=0,offset=0;
                    alignment.StationOffset(p.X,p.Y,ref station,ref offset);
                    if(!InsightMath.Finite(station)||!InsightMath.Finite(offset)||Math.Abs(offset)>request.MaximumProfileOffset){failures.Add("Alignment offset exceeds the confirmed limit.");continue;}
                    if(station<profile.StartingStation||station>profile.EndingStation){failures.Add("Station outside profile range.");continue;}
                    double clearance=profile.ElevationAt(station)-(p.Z+record.OuterHeight.Value/2);
                    if(!InsightMath.Finite(clearance)){failures.Add("Nonfinite profile/crown level.");continue;}
                    record.ProfileChecked++;record.ProfileClearance=record.ProfileClearance.HasValue?Math.Min(record.ProfileClearance.Value,clearance):clearance;
                }catch(Exception ex){failures.Add("Profile sample unavailable: "+ex.Message);}
            }
            record.ProfileNote=failures.Count>0?string.Join(" ",failures):"Sampled at "+request.ProfileSamples+" equal pipe-parameter intervals; profile is a longitudinal grade, not crossfall or continuous clash certification.";
        }
        public UtilitySnapshot Read(InsightRequest request,Action<InsightProgress> progress)
        {
            Check();if(request==null||request.Networks.Count==0)throw new ArgumentException("Select at least one network.");
            if(request.ProfileSamples<3||request.ProfileSamples>101||!InsightMath.Finite(request.MaximumProfileOffset)||request.MaximumProfileOffset<0)throw new ArgumentException("Profile sample count must be 3–101 and offset must be finite/nonnegative.");
            var catalog=Inspect();var result=new UtilitySnapshot{Drawing=catalog.Drawing,Unit=catalog.Unit,CapturedUtc=DateTime.UtcNow};result.Notes.AddRange(catalog.Notes);
            var selected=request.Networks.Distinct().ToList();if(selected.Any(k=>!networks.ContainsKey(k)))throw new InvalidOperationException("Selected networks changed. Refresh the inventory.");
            if(!string.IsNullOrEmpty(request.ProfileKey)&&!profiles.ContainsKey(request.ProfileKey))throw new InvalidOperationException("Selected profile changed. Refresh the inventory.");
            var watch=Stopwatch.StartNew();var seen=new HashSet<string>();
            using(document.LockDocument())using(var tr=document.Database.TransactionManager.StartTransaction())
            {
                Profile profile=null;Alignment alignment=null;
                if(!string.IsNullOrEmpty(request.ProfileKey))
                {
                    profile=(Profile)tr.GetObject(profiles[request.ProfileKey],OpenMode.ForRead);
                    if(profile.IsReferenceObject&&(!profile.IsReferenceValid||profile.IsReferenceStale))throw new InvalidOperationException("Synchronize the stale/invalid design profile reference first.");
                    alignment=(Alignment)tr.GetObject(profile.AlignmentId,OpenMode.ForRead);result.Profile=alignment.Name+" / "+profile.Name;
                }
                var work=new List<Tuple<ObjectId,NetworkChoice,ObjectId>>();
                foreach(var key in selected)
                {
                    var choice=catalog.Networks.Single(n=>n.Key==key);result.SelectedNetworks.Add(choice.ToString());
                    try
                    {
                        var entity=(CivilEntity)tr.GetObject(networks[key],OpenMode.ForRead);
                        if(entity.IsReferenceObject&&(!entity.IsReferenceValid||entity.IsReferenceStale))throw new InvalidOperationException("Stale/invalid network reference.");
                        if(choice.Kind=="Gravity")
                        {
                            var n=(Network)entity;foreach(ObjectId id in n.GetPipeIds())work.Add(Tuple.Create(id,choice,n.ObjectId));foreach(ObjectId id in n.GetStructureIds())work.Add(Tuple.Create(id,choice,n.ObjectId));
                        }
                        else
                        {
                            var n=(PressurePipeNetwork)entity;foreach(ObjectId id in n.GetPipeIds())work.Add(Tuple.Create(id,choice,n.ObjectId));foreach(ObjectId id in n.GetFittingIds())work.Add(Tuple.Create(id,choice,n.ObjectId));foreach(ObjectId id in n.GetAppurtenanceIds())work.Add(Tuple.Create(id,choice,n.ObjectId));
                        }
                    }catch(Exception ex){result.FailedParts++;result.Notes.Add(choice+": entire network inventory incomplete: "+ex.Message);}
                }
                int done=0;
                foreach(var item in work)
                {
                    try
                    {
                        if(!Valid(item.Item1))throw new InvalidOperationException("Invalid/erased part ID.");
                        string handle=Handle(item.Item1);if(!seen.Add(handle))throw new InvalidOperationException("Duplicate membership encountered; object counted once.");
                        var e=(CivilEntity)tr.GetObject(item.Item1,OpenMode.ForRead);var notes=new List<string>();
                        var r=new UtilityRecord{Handle=handle,Network=item.Item2.Name,NetworkKind=item.Item2.Kind,Name=Text(()=>e.Name,"Name",notes)??("Object "+handle),Reference=IsReference(e)||item.Item2.Reference};
                        if(e.IsReferenceObject&&(!e.IsReferenceValid||e.IsReferenceStale))throw new InvalidOperationException("Stale/invalid part reference.");
                        if(e is Part part)
                        {
                            if(part.NetworkId!=item.Item3)throw new InvalidOperationException("Part ownership differs from selected network.");
                            r.Family=Text(()=>part.PartFamilyName,"Part family",notes);r.Size=Text(()=>part.PartSizeName,"Part size",notes);r.Material=Text(()=>part.Material,"Part material",notes);r.RuleSet=Text(()=>part.RuleSetStyleName,"Rule set",notes);
                            if(part is Pipe pipe)
                            {
                                r.Kind="Pipe";r.Length=Number(()=>pipe.Length3D,"Pipe 3D length",notes);r.LengthBasis="Gravity Pipe.Length3D (pipe start to end)";
                                r.InnerWidth=Number(()=>pipe.InnerDiameterOrWidth,"Inside width",notes);r.OuterHeight=Number(()=>pipe.OuterHeight,"Outside height",notes);r.SlopePercent=Number(()=>pipe.Slope*100,"Slope percent",notes);
                                r.StartConnection=GravityConnection(()=>pipe.StartStructureId,notes,tr);r.EndConnection=GravityConnection(()=>pipe.EndStructureId,notes,tr);
                                try{var a=pipe.StartPoint;var b=pipe.EndPoint;Coordinates(r,a,b);string flow=pipe.FlowDirection.ToString();if(flow=="StartToEnd")r.AdverseFlow=b.Z>a.Z+1e-6;else if(flow=="EndToStart")r.AdverseFlow=a.Z>b.Z+1e-6;}catch(Exception ex){notes.Add("Endpoints/flow: "+ex.Message);}
                                Cover(r,pipe.RefSurfaceId,()=>pipe.MinimumCover,tr);SampleProfile(r,pipe.RefAlignmentId,t=>pipe.GetPointAtParam(t),profile,alignment,request);
                            }
                            else if(part is Structure structure)
                            {
                                r.Kind=structure.PartType==PartType.StructNull?"Null node":"Structure";r.Rim=Number(()=>structure.RimElevation,"Rim",notes);r.Sump=Number(()=>structure.SumpElevation,"Sump",notes);r.Connections=structure.ConnectedPipesCount;
                                if(r.Kind=="Null node")notes.Add("Non-physical null structure: shown in schedule but excluded from BOQ quantities.");
                            }
                            else throw new InvalidOperationException("Unsupported gravity part type.");
                        }
                        else if(e is PressurePart pressure)
                        {
                            if(pressure.NetworkId!=item.Item3)throw new InvalidOperationException("Part ownership differs from selected pressure network.");
                            r.Family=Text(()=>pressure.PartFamilyName,"Part family",notes);r.Size=Text(()=>pressure.PartDescription,"Catalogue description",notes);
                            r.Material="Not exposed as civil part material"; // Entity.Material is a rendering material, not a pipe specification.
                            if(pressure is PressurePipe pipe)
                            {
                                r.Kind="Pipe";r.Length=Number(()=>pipe.Length3DCenterToCenter,"Pipe centre-to-centre length",notes);r.LengthBasis="Pressure Pipe.Length3DCenterToCenter";
                                r.InnerWidth=Number(()=>pipe.InnerDiameter,"Inside diameter",notes);r.OuterHeight=Number(()=>pipe.OuterDiameter,"Outside diameter",notes);r.SlopePercent=Number(()=>pipe.Slope*100,"Slope percent",notes);
                                r.StartConnection=Connection(()=>pipe.StartPartId,notes);r.EndConnection=Connection(()=>pipe.EndPartId,notes);
                                var a=pipe.StartPoint;var b=pipe.EndPoint;Coordinates(r,a,b);
                                Cover(r,pipe.ReferenceSurfaceId,()=>pipe.MinimumCover,tr);
                                Func<double,Point3d> point=pipe.IsCurve||pipe.IsVerticalCurve?(Func<double,Point3d>)null:t=>new Point3d(a.X+(b.X-a.X)*t,a.Y+(b.Y-a.Y)*t,a.Z+(b.Z-a.Z)*t);
                                SampleProfile(r,pipe.ReferenceAlignmentId,point,profile,alignment,request);
                            }
                            else {r.Kind=pressure is PressureFitting?"Fitting":"Appurtenance";r.Connections=pressure.ConnectionCount;}
                        }
                        else throw new InvalidOperationException("Object is not a supported Civil network part.");
                        r.Notes=string.Join("; ",notes);result.Parts.Add(r);
                    }
                    catch(Exception ex){result.FailedParts++;result.Notes.Add(item.Item2+" / "+Handle(item.Item1)+": part not quantified/reviewed: "+ex.Message);}
                    progress?.Invoke(new InsightProgress{Stage="Reading native model (UI-thread stage; cancellation resumes afterwards)",Done=++done,Total=work.Count,Elapsed=watch.Elapsed});
                }
                // Read-only transaction: no commit, rules, geometry writes or drawing save.
            }
            return result;
        }
        private static void Coordinates(UtilityRecord r,Point3d a,Point3d b){if(new[]{a.X,a.Y,a.Z,b.X,b.Y,b.Z}.Any(v=>!InsightMath.Finite(v)))throw new InvalidOperationException("Nonfinite pipe endpoints.");r.StartX=a.X;r.StartY=a.Y;r.StartZ=a.Z;r.EndX=b.X;r.EndY=b.Y;r.EndZ=b.Z;}
    }
}
