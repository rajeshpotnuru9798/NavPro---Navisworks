using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.Civil;
using Autodesk.Civil.ApplicationServices;
using Autodesk.Civil.DatabaseServices;
using Autodesk.Civil.DatabaseServices.Styles;
using CivilPro.Models;
using CadEntity=Autodesk.AutoCAD.DatabaseServices.Entity;
namespace CivilPro.Services
{
    public sealed class PressureGeneratorChoice
    {
        public ObjectId Id,PartsListId;public string Name,Guid;public override string ToString()=>Name;
    }
    public sealed class PressureGeneratorCatalog
    {
        public List<PressureGeneratorChoice> Networks=new List<PressureGeneratorChoice>(),Lists=new List<PressureGeneratorChoice>();
        public List<PressureGeneratorChoice> Layers=new List<PressureGeneratorChoice>(),Surfaces=new List<PressureGeneratorChoice>();
        public string Units,Warning;
    }
    public sealed class PressureGeneratorSelection
    {
        public PressureGeneratorSettings Settings;public ObjectId[] Sources;
        public ObjectId NetworkId,PartsListId,OutputLayerId,SurfaceId;public string PipeGuid,BendGuid;
    }
    public sealed class PressureGeneratorService
    {
        private const string Marker="CIVILPRO_PRESSURE_GENERATOR_V1";
        private static Point3d P(RoutePoint p)=>new Point3d(p.X,p.Y,p.Z);
        private static RoutePoint P(Point3d p)=>new RoutePoint(p.X,p.Y,p.Z);
        public PressureGeneratorCatalog Inspect(Document doc)
        {
            var result=new PressureGeneratorCatalog{Units=doc.Database.Insunits.ToString()};var warnings=new List<string>();
            using(var tr=doc.Database.TransactionManager.StartTransaction())
            {
                foreach(ObjectId id in CivilDocumentPressurePipesExtension.GetPressurePipeNetworkIds(CivilDocument.GetCivilDocument(doc.Database)))
                {
                    try{var net=(PressurePipeNetwork)tr.GetObject(id,OpenMode.ForRead);if(!net.IsReferenceObject&&!net.HasPipeRun)result.Networks.Add(new PressureGeneratorChoice{Id=id,PartsListId=net.PartsListId,Name=net.Name});}catch(System.Exception ex){warnings.Add("Network "+id.Handle+": "+ex.Message);}
                }
                foreach(ObjectId id in CivilDocument.GetCivilDocument(doc.Database).GetSurfaceIds()){var surface=tr.GetObject(id,OpenMode.ForRead) as Autodesk.Civil.DatabaseServices.Surface;if(surface!=null&&!surface.IsVolumeSurface)result.Surfaces.Add(new PressureGeneratorChoice{Id=id,Name=surface.Name});}
                var layers=(LayerTable)tr.GetObject(doc.Database.LayerTableId,OpenMode.ForRead);
                foreach(ObjectId id in layers){var layer=(LayerTableRecord)tr.GetObject(id,OpenMode.ForRead);if(!layer.IsLocked&&!layer.IsDependent&&!layer.IsOff&&!layer.IsFrozen)result.Layers.Add(new PressureGeneratorChoice{Id=id,Name=layer.Name});}
                foreach(ObjectId id in PressurePartList.GetAvailablePartLists(doc.Database))
                {try{var list=(PressurePartList)tr.GetObject(id,OpenMode.ForRead);result.Lists.Add(new PressureGeneratorChoice{Id=id,Name=list.Name});}catch(System.Exception ex){warnings.Add("Parts list "+id.Handle+": "+ex.Message);}}
            }
            result.Networks=result.Networks.OrderBy(n=>n.Name).ToList();result.Lists=result.Lists.OrderBy(n=>n.Name).ToList();result.Warning=string.Join("; ",warnings);return result;
        }
        public List<PressureGeneratorChoice> Parts(Document doc,ObjectId listId,bool bends)
        {
            if(listId.IsNull)return new List<PressureGeneratorChoice>();
            using(var tr=doc.Database.TransactionManager.StartTransaction())
            {
                var list=(PressurePartList)tr.GetObject(listId,OpenMode.ForRead);
                return list.GetParts(bends?PressurePartType.Elbow:PressurePartType.PressurePipe).Where(p=>p.IsValid).Select(p=>new PressureGeneratorChoice{Guid=p.PartSizeGuid,Name=p.Description+" ["+p.PartSizeGuid+"]"}).OrderBy(p=>p.Name).ToList();
            }
        }
        public List<PressureRoute> Preview(Document doc,PressureGeneratorSelection selection)
        {
            using(var tr=doc.Database.TransactionManager.StartTransaction())return Review(doc,tr,selection);
        }
        private List<PressureRoute> Review(Document doc,Transaction tr,PressureGeneratorSelection selection)
        {
            PressureRoutePlanner.ValidateSettings(selection.Settings);
            if(doc.Database.Insunits==UnitsValue.Undefined)throw new ArgumentException("Drawing units are undefined. Set the correct INSUNITS before using this tool; no unit scale will be guessed.");
            if(selection.Sources==null||selection.Sources.Length==0)throw new ArgumentException("Select source objects first.");
            if(selection.Sources.Length>200||selection.Sources.Distinct().Count()!=selection.Sources.Length)throw new ArgumentException("Select at most 200 distinct sources.");
            var list=tr.GetObject(selection.PartsListId,OpenMode.ForRead) as PressurePartList??throw new ArgumentException("Select an available pressure parts list.");
            var pipe=list.GetPart(selection.PipeGuid);if(pipe==null||!pipe.IsValid||pipe.PartType!=PressurePartType.PressurePipe)throw new ArgumentException("Select a valid catalog pressure pipe size.");
            if(!selection.OutputLayerId.IsNull)CheckLayer(tr,selection.OutputLayerId);
            PressurePipeNetwork network=null;
            if(!selection.Settings.CreateNetwork)
            {
                network=tr.GetObject(selection.NetworkId,OpenMode.ForRead) as PressurePipeNetwork;
                if(network==null||network.IsReferenceObject||network.HasPipeRun)throw new ArgumentException("Choose a local part-based pressure network. Existing path-based networks are not mixed with generated parts.");
                if(network.PartsListId!=selection.PartsListId)throw new ArgumentException("Choose the existing network's parts list. This tool does not replace its configured list.");
                CheckLayer(tr,network.LayerId);
            }
            else foreach(ObjectId id in CivilDocumentPressurePipesExtension.GetPressurePipeNetworkIds(CivilDocument.GetCivilDocument(doc.Database)))
                if(string.Equals(((PressurePipeNetwork)tr.GetObject(id,OpenMode.ForRead)).Name,selection.Settings.NewNetworkName.Trim(),StringComparison.OrdinalIgnoreCase))throw new ArgumentException("That network name already exists. Choose it as an existing network or enter a unique name.");
            Autodesk.Civil.DatabaseServices.Surface routingSurface=null;if(selection.Settings.FollowSurface){routingSurface=tr.GetObject(selection.SurfaceId,OpenMode.ForRead) as Autodesk.Civil.DatabaseServices.Surface;if(routingSurface==null||routingSurface.IsVolumeSurface||(routingSurface.IsReferenceObject&&(!routingSurface.IsReferenceValid||routingSurface.IsReferenceStale)))throw new ArgumentException("Select a valid ground surface for routing.");}
            var routes=new List<PressureRoute>();
            foreach(var id in selection.Sources)
            {
                var route=new PressureRoute{Source="Handle "+id.Handle,Handle=id.Handle.ToString()};routes.Add(route);
                try
                {
                    var entity=tr.GetObject(id,OpenMode.ForRead) as CadEntity??throw new ArgumentException("Not a drawing entity.");
                    if(entity.OwnerId!=SymbolUtilityServices.GetBlockModelSpaceId(doc.Database))throw new ArgumentException("Select a local model-space object, outside blocks/XREFs.");
                    if(entity is Autodesk.Civil.DatabaseServices.Entity civil&&civil.IsReferenceObject)throw new ArgumentException("Reference geometry is unsupported; use a local editable source copy.");
                    ReadGeometry(tr,entity,selection.Settings,route);if(selection.Settings.FollowSurface)SurfacePressureRoutePlanner.Route(route,selection.Settings,(x,y)=>routingSurface.FindElevationAtXY(x,y));PressureRoutePlanner.ApplyOptions(route,selection.Settings);
                    if(network!=null&&HasMarker(tr,network,route))throw new ArgumentException("This source geometry was already generated into the selected network. Existing generated parts are retained.");
                }catch(System.Exception ex){route.Error=ex.Message;}
            }
            PressureRoutePlanner.Review(routes,selection.Settings);
            if(routes.Any(r=>r.BendJoints.Count>0))
            {
                if(string.IsNullOrEmpty(selection.BendGuid))throw new ArgumentException("Direction changes require a catalog elbow. Choose a bend fitting before generation.");
                var bend=list.GetPart(selection.BendGuid);if(bend==null||!bend.IsValid||bend.PartType!=PressurePartType.Elbow)throw new ArgumentException("Selected bend is not a valid catalog elbow.");
            }
            // Detect exact existing straight/curved parts, including parts created by other tools.
            if(network!=null)
            {
                var keys=new HashSet<string>();foreach(ObjectId id in network.GetPipeIds())
                {
                    var existing=(PressurePipe)tr.GetObject(id,OpenMode.ForRead);
                    if(existing.IsVerticalCurve||existing.HasVerticalSegments)continue;
                    keys.Add(PressureRoutePlanner.GeometryKey(new PressureRouteSegment{Start=P(existing.StartPoint),End=P(existing.EndPoint),Bulge=existing.IsCurve?existing.Bulge:0}));
                }
                foreach(var route in routes.Where(r=>r.Error==null))if(route.Segments.Any(s=>keys.Contains(PressureRoutePlanner.GeometryKey(s))))route.Error="An identical segment already exists in the destination network.";
            }
            return routes;
        }
        private static void CheckLayer(Transaction tr,ObjectId id){var layer=(LayerTableRecord)tr.GetObject(id,OpenMode.ForRead);if(layer.IsLocked||layer.IsDependent)throw new ArgumentException("Output layer is locked or dependent: "+layer.Name);}
        private static void Add(PressureRoute route,Point3d a,Point3d b,double bulge)
        {
            if(Math.Abs(bulge)>1e-12&&Math.Abs(a.Z-b.Z)>PressureRoutePlanner.DistanceTolerance)throw new ArgumentException("A circular plan arc has changing elevation. Helical/vertical-profile approximation is not supported.");
            if(route.Segments.Count>=PressureRoutePlanner.MaximumSegments)throw new ArgumentException("Source exceeds the 2,000-segment batch limit.");
            var segment=new PressureRouteSegment{Start=P(a),End=P(b),Bulge=bulge};int pieces=Math.Max(1,(int)Math.Ceiling(Math.Abs(4*Math.Atan(bulge))/(Math.PI/2)));
            if(pieces==1){route.Segments.Add(segment);return;}
            // Exact circular subdivision, never chord tessellation.
            for(int i=0;i<pieces;i++)route.Segments.Add(new PressureRouteSegment{Start=segment.Point((double)i/pieces),End=segment.Point((double)(i+1)/pieces),Bulge=Math.Tan(Math.Atan(bulge)/pieces)});
        }
        private static void ReadGeometry(Transaction tr,CadEntity entity,PressureGeneratorSettings settings,PressureRoute route)
        {
            if(settings.SourceKind==PressureSourceKind.Polyline)
            {
                if(entity is Polyline poly)
                {
                    if(poly.NumberOfVertices>2001)throw new ArgumentException("Polyline exceeds 2,000 segments.");
                    if(poly.Closed)throw new ArgumentException("Closed polyline: split at an intentional endpoint first.");
                    if(Math.Abs(poly.Normal.Z-1)>1e-9)throw new ArgumentException("Tilted/negative-normal 2D polylines are unsupported; use a WCS 3D polyline for straight 3D segments.");
                    for(int i=0;i<poly.NumberOfVertices-1;i++)Add(route,poly.GetPoint3dAt(i),poly.GetPoint3dAt(i+1),poly.GetBulgeAt(i));return;
                }
                if(entity is Polyline3d poly3)
                {
                    if(poly3.Closed||poly3.PolyType!=Poly3dType.SimplePoly)throw new ArgumentException("Only open, simple 3D polylines are supported (no fitted/spline polylines).");
                    var points=poly3.Cast<ObjectId>().Select(id=>((PolylineVertex3d)tr.GetObject(id,OpenMode.ForRead)).Position).ToList();for(int i=1;i<points.Count;i++)Add(route,points[i-1],points[i],0);return;
                }
                throw new ArgumentException("Select an open lightweight or simple 3D polyline.");
            }
            if(settings.SourceKind==PressureSourceKind.FeatureLine)
            {
                var line=entity as FeatureLine??throw new ArgumentException("Not a Civil 3D feature line.");
                if(line.PointsCount>2001)throw new ArgumentException("Feature line exceeds 2,000 segments.");
                if(line.Closed)throw new ArgumentException("Closed feature line: split at a deliberate endpoint first.");
                // Avoid ambiguous PI/elevation-point curve indexing and helical reconstruction.
                if(line.CurvesCount>0&&line.ElevationPointsCount>0)throw new ArgumentException("Curved feature line with intermediate elevation points: split into simple constant-elevation arcs and 3D straight legs first.");
                var points=line.GetPoints(line.CurvesCount>0?FeatureLinePointType.PIPoint:FeatureLinePointType.AllPoints);
                for(int i=1;i<points.Count;i++)Add(route,points[i-1],points[i],line.CurvesCount>0?line.GetBulge(i-1):0);return;
            }
            var alignment=entity as Alignment??throw new ArgumentException("Not a Civil 3D alignment.");
            route.Source=alignment.Name+" ["+route.Handle+"]";
            for(int i=0;i<alignment.Entities.Count;i++)
            {
                var e=alignment.Entities.GetEntityByOrder(i);
                if(e is AlignmentLine line)Add(route,new Point3d(line.StartPoint.X,line.StartPoint.Y,settings.AlignmentElevation),new Point3d(line.EndPoint.X,line.EndPoint.Y,settings.AlignmentElevation),0);
                else if(e is AlignmentArc arc)Add(route,new Point3d(arc.StartPoint.X,arc.StartPoint.Y,settings.AlignmentElevation),new Point3d(arc.EndPoint.X,arc.EndPoint.Y,settings.AlignmentElevation),Math.Tan(arc.Delta/4)*(arc.Clockwise?-1:1));
                else throw new ArgumentException("Alignment entity "+(i+1)+" ("+e.EntityType+"): spiral/compound geometry cannot be represented exactly by a pressure pipe. Split into supported lines/arcs first.");
            }
        }
        private static string Key(PressureRoute route){using(var sha=SHA256.Create())return "R"+BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(string.Join(";",route.Segments.Select(PressureRoutePlanner.GeometryKey).OrderBy(k=>k,StringComparer.Ordinal))))).Replace("-","");}
        private static bool HasMarker(Transaction tr,PressurePipeNetwork network,PressureRoute route)
        {
            if(network.ExtensionDictionary.IsNull)return false;var dict=(DBDictionary)tr.GetObject(network.ExtensionDictionary,OpenMode.ForRead);if(!dict.Contains(Marker))return false;var markers=(DBDictionary)tr.GetObject(dict.GetAt(Marker),OpenMode.ForRead);if(!markers.Contains(Key(route)))return false;var record=(Xrecord)tr.GetObject(markers.GetAt(Key(route)),OpenMode.ForRead);
            using(var data=record.Data){var links=data.AsArray().Where(v=>v.TypeCode==(int)DxfCode.SoftPointerId).ToArray();return links.Length==0||links.Any(v=>v.Value is ObjectId id&&!id.IsNull&&id.IsValid&&!id.IsErased);}
        }
        private static void Mark(Transaction tr,PressurePipeNetwork network,PressureRoute route,IEnumerable<ObjectId> parts)
        {
            if(network.ExtensionDictionary.IsNull)network.CreateExtensionDictionary();var dict=(DBDictionary)tr.GetObject(network.ExtensionDictionary,OpenMode.ForWrite);DBDictionary markers;
            if(dict.Contains(Marker))markers=(DBDictionary)tr.GetObject(dict.GetAt(Marker),OpenMode.ForWrite);else{markers=new DBDictionary();dict.SetAt(Marker,markers);tr.AddNewlyCreatedDBObject(markers,true);}
            if(markers.Contains(Key(route))){var old=(Xrecord)tr.GetObject(markers.GetAt(Key(route)),OpenMode.ForWrite);markers.Remove(Key(route));old.Erase();}
            var record=new Xrecord();markers.SetAt(Key(route),record);tr.AddNewlyCreatedDBObject(record,true);
            var values=new List<TypedValue>{new TypedValue((int)DxfCode.Text,route.Handle)};values.AddRange(parts.Select(id=>new TypedValue((int)DxfCode.SoftPointerId,id)));using(var data=new ResultBuffer(values.ToArray()))record.Data=data;
        }
        public PressureGeneratorResult Generate(Document doc,PressureGeneratorSelection selection,IList<PressureRoute> preview,Action<PressureGeneratorProgress> report)
        {
            var watch=Stopwatch.StartNew();var result=new PressureGeneratorResult();var created=new List<ObjectId>();
            using(doc.LockDocument())using(var tr=doc.Database.TransactionManager.StartTransaction())
            {
                var fresh=Review(doc,tr,selection);if(fresh.Any(r=>r.Error!=null))throw new ArgumentException(string.Join("\n",fresh.Where(r=>r.Error!=null).Select(r=>r.Source+": "+r.Error)));
                if(preview==null||fresh.Count!=preview.Count||fresh.Where((r,i)=>r.Handle!=preview[i].Handle||r.Stamp!=preview[i].Stamp).Any())throw new InvalidOperationException("Source geometry changed. Run Preview again.");
                var list=(PressurePartList)tr.GetObject(selection.PartsListId,OpenMode.ForRead);var size=list.GetPart(selection.PipeGuid);var bend=string.IsNullOrEmpty(selection.BendGuid)?null:list.GetPart(selection.BendGuid);
                ObjectId netId=selection.Settings.CreateNetwork?PressurePipeNetwork.Create(doc.Database,selection.Settings.NewNetworkName.Trim()):selection.NetworkId;
                var network=(PressurePipeNetwork)tr.GetObject(netId,OpenMode.ForWrite);if(selection.Settings.CreateNetwork)network.PartsListId=selection.PartsListId;
                CheckLayer(tr,network.PipePlanLayerId);CheckLayer(tr,network.FittingPlanLayerId);
                int total=fresh.Sum(r=>r.Segments.Count+r.BendJoints.Count+Math.Max(0,r.Segments.Count-1)),done=0;
                Action<string,bool> tick=(text,native)=>report?.Invoke(new PressureGeneratorProgress{Stage=text,Done=done,Total=total,Elapsed=watch.Elapsed,Native=native});
                foreach(var route in fresh)
                {
                    var starts=route.Segments.Select(s=>P(s.Start)).ToArray();var ends=route.Segments.Select(s=>P(s.End)).ToArray();var fittings=new Dictionary<int,PressureFitting>();
                    foreach(int joint in route.BendJoints)
                    {
                        tick("Placing catalog bend — "+route.Source+" joint "+joint,true);
                        var id=network.AddFitting(ends[joint-1],bend);var fitting=(PressureFitting)tr.GetObject(id,OpenMode.ForWrite);created.Add(id);if(!selection.OutputLayerId.IsNull)fitting.LayerId=selection.OutputLayerId;PlaceBend(fitting,ends[joint-1],(ends[joint-1]-starts[joint-1]).GetNormal(),(ends[joint]-starts[joint]).GetNormal());
                        using(var a=fitting.GetConnectionAt(0))using(var b=fitting.GetConnectionAt(1)){ends[joint-1]=a.Position;starts[joint]=b.Position;}
                        fittings.Add(joint,fitting);result.Bends++;done++;tick("Bend positioned",false);
                    }
                    var pipes=new List<PressurePipe>();
                    for(int i=0;i<route.Segments.Count;i++)
                    {
                        var s=route.Segments[i];var original=(P(s.End)-P(s.Start)).GetNormal();
                        if((ends[i]-starts[i]).Length<PressureRoutePlanner.DistanceTolerance||(!s.IsArc&&((ends[i]-starts[i]).DotProduct(original)<=0||(starts[i]-P(s.Start)).DotProduct(original)<-PressureRoutePlanner.DistanceTolerance||(P(s.End)-ends[i]).DotProduct(original)<-PressureRoutePlanner.DistanceTolerance)))throw new ArgumentException(route.Source+" segment "+(i+1)+": selected fittings exceed available leg length.");
                        tick("Creating pipe — "+route.Source+" segment "+(i+1),true);ObjectId id;
                        if(s.IsArc)id=network.AddCurvePipe(new PipeCurveGeometry(starts[i],ends[i],s.Bulge),size);
                        else using(var geometry=new LineSegment3d(starts[i],ends[i]))id=network.AddLinePipe(geometry,size);
                        var newPipe=(PressurePipe)tr.GetObject(id,OpenMode.ForWrite);if(!selection.OutputLayerId.IsNull)newPipe.LayerId=selection.OutputLayerId;pipes.Add(newPipe);created.Add(id);result.Pipes++;done++;tick("Pipe created",false);
                    }
                    for(int joint=1;joint<pipes.Count;joint++)
                    {
                        tick("Connecting and checking joint "+joint+" — "+route.Source,true);PressureFitting fitting;
                        if(fittings.TryGetValue(joint,out fitting))
                        {
                            CheckDiameter(fitting,0,pipes[joint-1],1);CheckDiameter(fitting,1,pipes[joint],0);
                            fitting.ConnectToPipe(0,pipes[joint-1].ObjectId,1);fitting.ConnectToPipe(1,pipes[joint].ObjectId,0);
                            VerifyConnection(fitting,0,pipes[joint-1],1,selection.Settings.MaximumDeflectionDegrees);VerifyConnection(fitting,1,pipes[joint],0,selection.Settings.MaximumDeflectionDegrees);
                        }
                        else{CheckDiameter(pipes[joint-1],1,pipes[joint],0);pipes[joint-1].ConnectToPipe(1,pipes[joint].ObjectId,0);VerifyConnection(pipes[joint-1],1,pipes[joint],0,selection.Settings.MaximumDeflectionDegrees);result.DirectJoints++;}
                        done++;tick("Joint verified",false);
                    }
                    if(selection.Settings.FollowSurface)
                    {
                        var ground=(Autodesk.Civil.DatabaseServices.Surface)tr.GetObject(selection.SurfaceId,OpenMode.ForRead);
                        foreach(var pipe in pipes)
                        {
                            if(Math.Abs(pipe.OuterDiameter-selection.Settings.OutsideDiameter)>Math.Max(.000001,selection.Settings.OutsideDiameter*.0001))throw new ArgumentException("Entered outside diameter differs from the actual catalog pipe diameter in drawing units. Correct it and Preview again.");
                            pipe.ReferenceSurfaceId=selection.SurfaceId;var d=pipe.EndPoint-pipe.StartPoint;double horizontal=Math.Sqrt(d.X*d.X+d.Y*d.Y),verticalRadius=pipe.OuterDiameter*.5*Math.Sqrt(1+Math.Pow(d.Z/horizontal,2));
                            for(int sample=0;sample<=4;sample++){var point=pipe.StartPoint+d*(sample/4.0);double cover=ground.FindElevationAtXY(point.X,point.Y)-point.Z-verticalRadius;if(cover<selection.Settings.SurfaceCover-.000001)throw new InvalidOperationException("Surface cover verification failed between route samples. Reduce sampling interval or lower the route; batch aborted.");}
                        }
                    }
                    for(int i=0;i<pipes.Count;i++)
                    {
                        var pipe=pipes[i];if(pipe.NetworkId!=netId||pipe.StartPoint.DistanceTo(starts[i])>PressureRoutePlanner.DistanceTolerance||pipe.EndPoint.DistanceTo(ends[i])>PressureRoutePlanner.DistanceTolerance||pipe.IsCurve!=route.Segments[i].IsArc||(pipe.IsCurve&&Math.Abs(pipe.Bulge-route.Segments[i].Bulge)>1e-8))throw new InvalidOperationException(route.Source+" segment "+(i+1)+": native operation changed the requested geometry. Batch rolled back.");
                    }
                    Mark(tr,network,route,pipes.Select(p=>p.ObjectId).Concat(fittings.Values.Select(f=>f.ObjectId)));result.Sources++;
                }
                tick("Verifying and committing — no automatic DWG save",true);result.Network=network.Name;tr.Commit();
            }
            result.CreatedHandles=created.Select(id=>id.Handle.ToString()).ToArray();result.Elapsed=watch.Elapsed;return result;
        }
        public void SelectCreated(Document doc,PressureGeneratorResult result)
        {
            var ids=new List<ObjectId>();foreach(string value in result.CreatedHandles??new string[0]){ObjectId id;if(doc.Database.TryGetObjectId(new Handle(long.Parse(value,NumberStyles.HexNumber,CultureInfo.InvariantCulture)),out id)&&id.IsValid&&!id.IsErased)ids.Add(id);}doc.Editor.SetImpliedSelection(ids.ToArray());
        }
        private static void PlaceBend(PressureFitting fitting,Point3d vertex,Vector3d incoming,Vector3d outgoing)
        {
            if(fitting.ConnectionCount!=2)throw new ArgumentException("The selected elbow must have exactly two ports.");
            using(var a=fitting.GetConnectionAt(0))using(var b=fitting.GetConnectionAt(1))
            {
                var u=a.Direction.GetNormal();var v=b.Direction.GetNormal();var x=-incoming;var y=outgoing;
                double actual=u.GetAngleTo(v),required=x.GetAngleTo(y);
                if(Math.Abs(actual-required)>0.00001)throw new ArgumentException("Selected catalog bend does not match this 3D turn (required "+((Math.PI-required)*180/Math.PI).ToString("F3",CultureInfo.InvariantCulture)+"°). Choose the matching elbow. No arbitrary-angle fitting is created.");
                var normal=u.CrossProduct(v).GetNormal();var targetNormal=x.CrossProduct(y).GetNormal();double dot=u.DotProduct(v),den=1-dot*dot;
                if(den<1e-10)throw new ArgumentException("Degenerate elbow port geometry.");var delta=b.Position-a.Position;
                double t=(delta.DotProduct(u)-dot*delta.DotProduct(v))/den;var intersection=a.Position+u*t;
                if((intersection-b.Position).CrossProduct(v).Length>PressureRoutePlanner.DistanceTolerance)throw new ArgumentException("Elbow port axes do not intersect; this catalog geometry is unsupported.");
                fitting.TransformBy(Matrix3d.AlignCoordinateSystem(intersection,u,normal.CrossProduct(u),normal,vertex,x,targetNormal.CrossProduct(x),targetNormal));
            }
            using(var a=fitting.GetConnectionAt(0))using(var b=fitting.GetConnectionAt(1))
            {
                if((a.Position-vertex).CrossProduct(incoming).Length>PressureRoutePlanner.DistanceTolerance||(b.Position-vertex).CrossProduct(outgoing).Length>PressureRoutePlanner.DistanceTolerance||(vertex-a.Position).DotProduct(incoming)<0||(b.Position-vertex).DotProduct(outgoing)<0)throw new ArgumentException("Catalog bend cannot be placed on the selected tangent legs.");
            }
        }
        private static void CheckDiameter(PressurePart first,int firstPort,PressurePart second,int secondPort)
        {
            using(var a=first.GetConnectionAt(firstPort))using(var b=second.GetConnectionAt(secondPort))
            {
                if(a.NominalDiameter<=0||b.NominalDiameter<=0||double.IsNaN(a.NominalDiameter)||double.IsNaN(b.NominalDiameter)||double.IsInfinity(a.NominalDiameter)||double.IsInfinity(b.NominalDiameter)||string.IsNullOrWhiteSpace(a.NominalDiameterUnit)||!string.Equals(a.NominalDiameterUnit,b.NominalDiameterUnit,StringComparison.OrdinalIgnoreCase)||Math.Abs(a.NominalDiameter-b.NominalDiameter)>Math.Max(1e-8,Math.Abs(a.NominalDiameter)*1e-7))throw new ArgumentException("Selected pipe and fitting connection diameters/units differ. Choose matching catalog parts; no reducer is inserted automatically.");
                if(string.IsNullOrWhiteSpace(a.JointEndType)||!string.Equals(a.JointEndType,b.JointEndType,StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Catalog joint end types differ. Choose compatible pipe and elbow connections.");
            }
        }
        private static void VerifyConnection(PressurePart first,int firstPort,PressurePart second,int secondPort,double maximum)
        {
            using(var a=first.GetConnectionAt(firstPort))using(var b=second.GetConnectionAt(secondPort))
            {
                if(a.ConnectedId!=second.ObjectId||b.ConnectedId!=first.ObjectId||a.ConnectedIndex!=secondPort||b.ConnectedIndex!=firstPort)throw new InvalidOperationException("Native pressure connection verification failed.");
                double angle=Math.Abs(Math.PI-a.Direction.GetAngleTo(b.Direction))*180/Math.PI;
                if(angle>maximum+0.0001)throw new InvalidOperationException("A connected joint exceeds Maximum Deflection. Batch rolled back.");
                CheckCatalogDeflection(a,angle);CheckCatalogDeflection(b,angle);
            }
        }
        private static void CheckCatalogDeflection(PressurePartConnection port,double degrees)
        {
            if(degrees<0.0001)return;string unit=(port.DeflectionUnit??"").ToLowerInvariant();double limit=port.Deflection;
            if(unit=="rad"||unit.Contains("radian"))limit*=180/Math.PI;else if(unit!="deg"&&!unit.Contains("degree")&&unit!="°")throw new ArgumentException("Cannot verify this catalog joint's angular unit ("+port.DeflectionUnit+"). Use zero deflection or a catalog exposing degrees/radians.");
            if(double.IsNaN(limit)||double.IsInfinity(limit)||limit<0||degrees>limit+0.0001)throw new ArgumentException("A joint exceeds the selected catalog's permitted deflection. Use a matching bend or lower Maximum Deflection.");
        }
    }
}





