using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.Civil.ApplicationServices;
using Autodesk.Civil.DatabaseServices;
using CivilPro.Models;
namespace CivilPro.Services
{
    public sealed class StructureConnectionService
    {
        private sealed class PlannedPipe
        {
            public ObjectId Id,Network,Layer,Style;
            public bool Pressure,StartOpen,EndOpen;
            public int End;
            public Point3d StartPoint,EndPoint;
            public ObjectId StartStructure,EndStructure;
            public ObjectId[] ConnectedPart; public int[] ConnectedIndex; public bool[] PortOpen;
            public string Name;
        }
        public StructureConnectionCatalog Inspect(Document document)
        {
            var result=new StructureConnectionCatalog();
            using(document.LockDocument())using(var tr=document.Database.TransactionManager.StartTransaction())
            {
                var civil=CivilDocument.GetCivilDocument(document.Database);
                foreach(ObjectId id in civil.GetPipeNetworkIds())
                {
                    var network=(Network)tr.GetObject(id,OpenMode.ForRead);
                    result.Networks.Add(new ConnectionNetworkOption{Id=id,Name=network.Name,Kind=ConnectionNetworkKind.Gravity,Pipes=network.GetPipeIds().Count,ReadOnly=network.IsReferenceObject||network.IsReferenceSubObject});
                    foreach(ObjectId structureId in network.GetStructureIds())
                    {
                        var structure=(Structure)tr.GetObject(structureId,OpenMode.ForRead);
                        result.Structures.Add(new ConnectionStructureOption{Id=structureId,NetworkId=id,Name=structure.Name,NetworkName=network.Name,ReadOnly=network.IsReferenceObject||structure.IsReferenceObject||structure.IsReferenceSubObject});
                    }
                }
                foreach(ObjectId id in CivilDocumentPressurePipesExtension.GetPressurePipeNetworkIds(civil))
                {
                    var network=(PressurePipeNetwork)tr.GetObject(id,OpenMode.ForRead);
                    result.Networks.Add(new ConnectionNetworkOption{Id=id,Name=network.Name,Kind=ConnectionNetworkKind.Pressure,Pipes=network.GetPipeIds().Count,ReadOnly=network.IsReferenceObject||network.IsReferenceSubObject});
                }
            }
            result.Networks=result.Networks.OrderBy(n=>n.Kind).ThenBy(n=>n.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
            result.Structures=result.Structures.OrderBy(s=>s.Name,StringComparer.CurrentCultureIgnoreCase).ToList();return result;
        }
        public IList<ConnectionPipeOption> Pipes(Document document,ConnectionNetworkOption network)
        {
            var result=new List<ConnectionPipeOption>();
            using(document.LockDocument())using(var tr=document.Database.TransactionManager.StartTransaction())
            {
                var ids=network.Kind==ConnectionNetworkKind.Gravity?((Network)tr.GetObject(network.Id,OpenMode.ForRead)).GetPipeIds():((PressurePipeNetwork)tr.GetObject(network.Id,OpenMode.ForRead)).GetPipeIds();
                foreach(ObjectId id in ids)
                {
                    if(network.Kind==ConnectionNetworkKind.Gravity)
                    {var pipe=(Pipe)tr.GetObject(id,OpenMode.ForRead);result.Add(new ConnectionPipeOption{Id=id,Name=pipe.Name,StartOpen=pipe.StartStructureId.IsNull,EndOpen=pipe.EndStructureId.IsNull,ReadOnly=network.ReadOnly||pipe.IsReferenceObject||pipe.IsReferenceSubObject});}
                    else
                    {var pipe=(PressurePipe)tr.GetObject(id,OpenMode.ForRead);result.Add(new ConnectionPipeOption{Id=id,Name=pipe.Name,StartOpen=pipe.GetConnectionAt(0).Open&&pipe.GetConnectedStructureIdAt(0).IsNull,EndOpen=pipe.GetConnectionAt(1).Open&&pipe.GetConnectedStructureIdAt(1).IsNull,ReadOnly=network.ReadOnly||pipe.IsReferenceObject||pipe.IsReferenceSubObject});}
                }
            }
            return result.OrderBy(p=>p.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        private static HashSet<ObjectId> GravityConnections(Structure structure)
        {var ids=new HashSet<ObjectId>();for(int i=0;i<structure.ConnectedPipesCount;i++)ids.Add(structure.get_ConnectedPipe(i));return ids;}
        private static void Editable(Autodesk.Civil.DatabaseServices.Entity entity,Transaction tr)
        {
            if(entity.IsReferenceObject||entity.IsReferenceSubObject)throw new InvalidOperationException("Reference objects cannot be modified.");
            if(((LayerTableRecord)tr.GetObject(entity.LayerId,OpenMode.ForRead)).IsLocked)throw new InvalidOperationException("Unlock the selected network/part/structure layers before connecting.");
        }
        private static bool Finite(Point3d point)=>!double.IsNaN(point.X)&&!double.IsNaN(point.Y)&&!double.IsNaN(point.Z)&&!double.IsInfinity(point.X)&&!double.IsInfinity(point.Y)&&!double.IsInfinity(point.Z);
        public StructureConnectionResult Connect(Document document,ConnectionNetworkOption selectedNetwork,ObjectId structureId,IList<ObjectId> pipeIds,GravityConnectionEnd endChoice,Action<string,int,int,TimeSpan,bool> progress)
        {
            if(selectedNetwork==null||pipeIds==null||pipeIds.Count==0)throw new ArgumentException("Select a network, structure and at least one pipe.");
            if(!Enum.IsDefined(typeof(ConnectionNetworkKind),selectedNetwork.Kind))throw new ArgumentException("Invalid network kind.");
            var ids=pipeIds.Distinct().ToList();var watch=Stopwatch.StartNew();var result=new StructureConnectionResult{Selected=ids.Count};
            using(document.LockDocument())using(var tr=document.Database.TransactionManager.StartTransaction())
            {
                progress("Inspecting selections and existing connections",0,ids.Count,watch.Elapsed,true);
                bool pressure=selectedNetwork.Kind==ConnectionNetworkKind.Pressure;
                var network=(Autodesk.Civil.DatabaseServices.Entity)tr.GetObject(selectedNetwork.Id,OpenMode.ForRead);Editable(network,tr);
                var structure=(Structure)tr.GetObject(structureId,OpenMode.ForWrite);Editable(structure,tr);
                // A structure remains in its ORIGINAL gravity network, including
                // when the pressure API associates a pressure pipe with it.
                var owner=(Network)tr.GetObject(structure.NetworkId,OpenMode.ForRead);Editable(owner,tr);
                if(!pressure&&structure.NetworkId!=selectedNetwork.Id)throw new InvalidOperationException("Gravity mode requires a structure in the selected gravity network; the tool will not move structures between networks.");
                var networkPipes=new HashSet<ObjectId>(pressure?((PressurePipeNetwork)network).GetPipeIds().Cast<ObjectId>():((Network)network).GetPipeIds().Cast<ObjectId>());
                if(ids.Any(id=>!networkPipes.Contains(id)))throw new InvalidOperationException("A selected pipe no longer belongs to the selected network.");
                var originalGravity=GravityConnections(structure);var originalPressure=new HashSet<ObjectId>(structure.GetConnectedPressurePipeIds().Cast<ObjectId>());
                var structureOwner=structure.NetworkId;var structureLayer=structure.LayerId;var structureStyle=structure.StyleId;var structureLocation=structure.Location;
                if(!Finite(structureLocation))throw new InvalidOperationException("The structure has invalid coordinates.");
                var planned=new List<PlannedPipe>();
                foreach(var id in ids)
                {
                    var entity=(Autodesk.Civil.DatabaseServices.Entity)tr.GetObject(id,OpenMode.ForRead);Editable(entity,tr);
                    var plan=new PlannedPipe{Id=id,Network=selectedNetwork.Id,Layer=entity.LayerId,Style=entity.StyleId,Pressure=pressure};
                    if(!pressure)
                    {
                        var pipe=(Pipe)entity;plan.Name=pipe.Name;plan.StartStructure=pipe.StartStructureId;plan.EndStructure=pipe.EndStructureId;plan.StartPoint=pipe.StartPoint;plan.EndPoint=pipe.EndPoint;
                        if(plan.StartStructure==structureId||plan.EndStructure==structureId){result.AlreadyConnected++;continue;}
                        plan.End=StructureConnectionPlanner.GravityEnd(plan.StartStructure.IsNull,plan.EndStructure.IsNull,plan.StartPoint.DistanceTo(structure.Location),plan.EndPoint.DistanceTo(structure.Location),endChoice);
                    }
                    else
                    {
                        var pipe=(PressurePipe)entity;if(pipe.ConnectionCount!=2)throw new InvalidOperationException("Unexpected pressure-pipe port count.");
                        plan.Name=pipe.Name;plan.StartPoint=pipe.StartPoint;plan.EndPoint=pipe.EndPoint;plan.StartStructure=pipe.GetConnectedStructureIdAt(0);plan.EndStructure=pipe.GetConnectedStructureIdAt(1);
                        if(plan.StartStructure==structureId||plan.EndStructure==structureId){result.AlreadyConnected++;continue;}
                        plan.StartOpen=pipe.GetConnectionAt(0).Open&&plan.StartStructure.IsNull;plan.EndOpen=pipe.GetConnectionAt(1).Open&&plan.EndStructure.IsNull;
                        if(!plan.StartOpen&&!plan.EndOpen)throw new InvalidOperationException(pipe.Name+" has no open port; existing fittings/pipes/structures will not be disconnected.");
                        plan.ConnectedPart=new ObjectId[2];plan.ConnectedIndex=new int[2];plan.PortOpen=new bool[2];
                        for(int port=0;port<2;port++){var connection=pipe.GetConnectionAt(port);plan.ConnectedPart[port]=connection.Open?ObjectId.Null:connection.ConnectedId;plan.ConnectedIndex[port]=connection.Open?-1:connection.ConnectedIndex;plan.PortOpen[port]=connection.Open;}
                    }
                    if(!Finite(plan.StartPoint)||!Finite(plan.EndPoint))throw new InvalidOperationException("A selected pipe has invalid endpoint coordinates.");
                    planned.Add(plan);
                }
                if(pressure)
                {
                    // Autodesk forbids a second pipe from the SAME pipe run at
                    // one structure. Preflight both existing and planned links.
                    foreach(PressurePipeRun run in ((PressurePipeNetwork)network).PipeRuns)
                    {
                        var parts=new HashSet<ObjectId>(run.GetPartIds().Cast<ObjectId>());
                        int candidates=planned.Count(p=>parts.Contains(p.Id));
                        if(candidates>1||(candidates>0&&originalPressure.Any(id=>parts.Contains(id))))throw new InvalidOperationException("Structure already has, or would receive, multiple pipes from pipe run '"+run.Name+"'. Choose one pipe from that run.");
                    }
                }
                result.Network=network.Name;result.Structure=structure.Name;
                for(int i=0;i<planned.Count;i++)
                {
                    var plan=planned[i];progress("Connecting "+plan.Name+" — native operation",i,planned.Count,watch.Elapsed,true);
                    // Main-thread-only synchronous native calls, no DoEvents.
                    // Never force reconnect an occupied gravity end.
                    if(plan.Pressure)((PressurePipe)tr.GetObject(plan.Id,OpenMode.ForWrite)).ConnectToStructure(structureId);
                    else((Pipe)tr.GetObject(plan.Id,OpenMode.ForWrite)).ConnectToStructure(plan.End==0?ConnectorPositionType.Start:ConnectorPositionType.End,structureId,false);
                    Verify(plan,structureId,tr);progress("Verified "+plan.Name,i+1,planned.Count,watch.Elapsed,false);
                }
                // Verify AGAIN after all native calls: a later call must not
                // undo an earlier connection or disturb original attachments.
                foreach(var plan in planned)Verify(plan,structureId,tr);
                var expectedGravity=new HashSet<ObjectId>(originalGravity);var expectedPressure=new HashSet<ObjectId>(originalPressure);
                foreach(var plan in planned)(plan.Pressure?expectedPressure:expectedGravity).Add(plan.Id);
                if(!GravityConnections(structure).SetEquals(expectedGravity)||!new HashSet<ObjectId>(structure.GetConnectedPressurePipeIds().Cast<ObjectId>()).SetEquals(expectedPressure))throw new InvalidOperationException("Structure-side connection verification failed; transaction aborted.");
                if(structure.IsErased||structure.NetworkId!=structureOwner||structure.LayerId!=structureLayer||structure.StyleId!=structureStyle||!Finite(structure.Location)||structure.Location.DistanceTo(structureLocation)>0.000001)throw new InvalidOperationException("The structure moved or changed ownership/settings unexpectedly; transaction aborted.");
                if(planned.Count>0){progress("Committing verified connections — drawing not saved",planned.Count,planned.Count,watch.Elapsed,true);tr.Commit();}
                result.Connected=planned.Count;
            }
            result.Elapsed=watch.Elapsed;
            try{if(result.DrawingModified)document.Editor.Regen();}catch{}
            try{document.Editor.WriteMessage("\n[CivilPro] ConnectStructure: {0} pipes selected, {1} connected, {2} already connected → {3}. Network: {4}. Elapsed {5:g}. Drawing modified: {6}; not saved.\n",result.Selected,result.Connected,result.AlreadyConnected,result.Structure,result.Network,result.Elapsed,result.DrawingModified);}catch{}
            return result;
        }
        private static void Verify(PlannedPipe plan,ObjectId structureId,Transaction tr)
        {
            if(plan.Id.IsErased)throw new InvalidOperationException("A selected pipe was erased; transaction aborted.");
            var entity=(Autodesk.Civil.DatabaseServices.Entity)tr.GetObject(plan.Id,OpenMode.ForRead);
            if(entity.LayerId!=plan.Layer||entity.StyleId!=plan.Style)throw new InvalidOperationException("A pipe's layer/style changed unexpectedly.");
            if(!plan.Pressure)
            {
                var pipe=(Pipe)entity;
                if(!Finite(pipe.StartPoint)||!Finite(pipe.EndPoint))throw new InvalidOperationException("Native gravity connection produced invalid endpoint coordinates.");
                if(pipe.NetworkId!=plan.Network||(plan.End==0?pipe.StartStructureId:pipe.EndStructureId)!=structureId||(plan.End==0?pipe.EndStructureId:pipe.StartStructureId)!=(plan.End==0?plan.EndStructure:plan.StartStructure)||
                    (plan.End==0?pipe.EndPoint:pipe.StartPoint).DistanceTo(plan.End==0?plan.EndPoint:plan.StartPoint)>0.000001)throw new InvalidOperationException("Gravity connection/opposite-end verification failed; transaction aborted.");
            }
            else
            {
                var pipe=(PressurePipe)entity;int[] attached=Enumerable.Range(0,2).Where(port=>pipe.GetConnectedStructureIdAt(port)==structureId).ToArray();
                if(!Finite(pipe.StartPoint)||!Finite(pipe.EndPoint))throw new InvalidOperationException("Native pressure connection produced invalid endpoint coordinates.");
                if(pipe.NetworkId!=plan.Network||attached.Length!=1)throw new InvalidOperationException("Pressure connection verification failed; transaction aborted.");
                int end=attached[0],other=1-end;
                if(!(end==0?plan.StartOpen:plan.EndOpen)||pipe.GetConnectedStructureIdAt(other)!=(other==0?plan.StartStructure:plan.EndStructure)||
                    (other==0?pipe.StartPoint:pipe.EndPoint).DistanceTo(other==0?plan.StartPoint:plan.EndPoint)>0.000001)throw new InvalidOperationException("An occupied pressure port/opposite endpoint changed; transaction aborted.");
                var old=pipe.GetConnectionAt(other);
                if(old.Open!=plan.PortOpen[other]||(!old.Open&&(old.ConnectedId!=plan.ConnectedPart[other]||old.ConnectedIndex!=plan.ConnectedIndex[other])))throw new InvalidOperationException("Existing pressure-part connection changed; transaction aborted.");
            }
        }
    }
}
