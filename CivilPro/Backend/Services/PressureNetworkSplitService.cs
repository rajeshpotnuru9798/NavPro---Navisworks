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
using CivilAlignment = Autodesk.Civil.DatabaseServices.Alignment;
namespace CivilPro.Services
{
    /// <summary>Experimental, public-API only. Runtime testing on a DWG COPY is required.</summary>
    public sealed class PressureNetworkSplitService
    {
        private sealed class PartState
        {
            public ObjectId Id, Layer, Style, Surface, Alignment;
            public string Name;
            public bool Pipe;
            public double Length;
            public Point3d Start, End;
            public List<Tuple<ObjectId,int>> Ports = new List<Tuple<ObjectId,int>>();
            public List<Point3d> Positions = new List<Point3d>();
        }
        public IList<PressureNetworkOption> Inspect(Document document) { using(var inspector=new PressureNetworkMergeService(document)) return inspector.Inspect(); }
        public IList<PressureRunOption> Runs(Document document, ObjectId networkId)
        {
            var result = new List<PressureRunOption>();
            using(document.LockDocument()) using(var tr=document.Database.TransactionManager.StartTransaction())
            {
                var network=(PressurePipeNetwork)tr.GetObject(networkId,OpenMode.ForRead);
                foreach(PressurePipeRun run in network.PipeRuns)
                {
                    var alignment=(CivilAlignment)tr.GetObject(run.AlignmentId,OpenMode.ForRead);
                    result.Add(new PressureRunOption {Name=run.Name,Length=alignment.Length,Pipes=run.GetPartIds().Cast<ObjectId>().Count(id=>tr.GetObject(id,OpenMode.ForRead) is PressurePipe)});
                }
            }
            return result;
        }
        private static List<ObjectId> Parts(PressurePipeNetwork n) => n.GetPipeIds().Cast<ObjectId>().Concat(n.GetFittingIds().Cast<ObjectId>()).Concat(n.GetAppurtenanceIds().Cast<ObjectId>()).ToList();
        private static List<PartState> Snapshot(PressurePipeNetwork n, Transaction tr)
        {
            var result=new List<PartState>();
            foreach(var id in Parts(n))
            {
                var part=(PressurePart)tr.GetObject(id,OpenMode.ForRead);
                if(part.IsReferenceObject || part.IsReferenceSubObject) throw new InvalidOperationException("Referenced pressure parts cannot be split.");
                if(((LayerTableRecord)tr.GetObject(part.LayerId,OpenMode.ForRead)).IsLocked) throw new InvalidOperationException("Unlock all selected network part layers before splitting.");
                var state=new PartState {Id=id,Layer=part.LayerId,Style=part.StyleId,Surface=part.ReferenceSurfaceId,Alignment=part.ReferenceAlignmentId,Name=part.Name,Pipe=part is PressurePipe};
                if(part is PressurePipe pipe) { state.Start=pipe.StartPoint; state.End=pipe.EndPoint; state.Length=pipe.Length3DCenterToCenter; }
                for(int i=0;i<part.ConnectionCount;i++)
                { var port=part.GetConnectionAt(i); state.Ports.Add(Tuple.Create(port.Open?ObjectId.Null:port.ConnectedId,port.Open?-1:port.ConnectedIndex)); state.Positions.Add(port.Position); }
                result.Add(state);
            }
            return result;
        }
        private static string Name(string original, int suffix, HashSet<string> used)
        {
            var safe=new string(original.Select(c=>"\\\",/;?*:= ".Contains(c)?'_':c).ToArray()).Trim('_'); if(safe.Length==0) safe="Pressure"; if(safe.Length>60) safe=safe.Substring(0,60);
            string candidate=safe+"_Split_"+suffix.ToString("00"); int index=1;
            while(!used.Add(candidate)) candidate=safe+"_Split_"+suffix.ToString("00")+"_"+(index++);
            return candidate;
        }
        private static bool Near(Point3d a,Point3d b) => a.DistanceTo(b)<=0.000001;
        public string Split(Document document,PressureSplitOptions options,Action<string,int,int,TimeSpan,bool> progress)
        {
            if(document==null || options==null) throw new ArgumentNullException("document/options");
            if(!Enum.IsDefined(typeof(PressureSplitOutput),options.Output) || !Enum.IsDefined(typeof(PressureSplitBalance),options.Balance)) throw new ArgumentException("Invalid split mode.");
            PressureSplitPlanner.ValidateCount(options.Count); var watch=Stopwatch.StartNew(); string summary;
            using(document.LockDocument()) using(var tr=document.Database.TransactionManager.StartTransaction())
            {
                var network=(PressurePipeNetwork)tr.GetObject(options.NetworkId,OpenMode.ForWrite);
                if(network.IsReferenceObject || network.IsReferenceSubObject) throw new InvalidOperationException("Read-only reference networks cannot be split.");
                if(((LayerTableRecord)tr.GetObject(network.LayerId,OpenMode.ForRead)).IsLocked) throw new InvalidOperationException("The network layer is locked.");
                progress("Inspecting parts and dependencies",0,0,watch.Elapsed,true);
                var before=Snapshot(network,tr); if(before.Count==0) throw new InvalidOperationException("The selected pressure network is empty.");
                summary=options.Output==PressureSplitOutput.PipeRuns ? SplitRun(network,before,tr,options,watch,progress) : SplitNetworks(document,network,before,tr,options,watch,progress);
                progress("Committing changes — drawing not saved",1,1,watch.Elapsed,true); tr.Commit();
            }
            try { document.Editor.Regen(); } catch { }
            summary+=" Elapsed "+watch.Elapsed.ToString(@"hh\:mm\:ss")+". Drawing updated, not saved. Review labels/profiles/connectivity before saving.";
            try { document.Editor.WriteMessage("\n[CivilPro] SplitPressureNetworks: {0}\n",summary); } catch { }
            return summary;
        }
        private static string SplitRun(PressurePipeNetwork network,List<PartState> before,Transaction tr,PressureSplitOptions options,Stopwatch watch,Action<string,int,int,TimeSpan,bool> progress)
        {
            if(!network.HasPipeRun) throw new InvalidOperationException("Pipe-run mode requires a path-based network with existing pipe runs. Part-based networks are not automatically converted.");
            var run=network.PipeRuns.Cast<PressurePipeRun>().SingleOrDefault(r=>r.Name==options.RunName);
            if(run==null) throw new InvalidOperationException("Select an existing pipe run.");
            var alignment=(CivilAlignment)tr.GetObject(run.AlignmentId,OpenMode.ForRead);
            if(alignment.StationEquations.Count!=0) throw new InvalidOperationException("Runs with station equations are not supported in this test version.");
            if(alignment.IsReferenceObject || ((LayerTableRecord)tr.GetObject(alignment.LayerId,OpenMode.ForRead)).IsLocked) throw new InvalidOperationException("The run alignment is referenced or on a locked layer.");
            var used=new HashSet<string>(network.PipeRuns.Cast<PressurePipeRun>().Select(r=>r.Name),StringComparer.OrdinalIgnoreCase);
            int originalCount=network.PipeRuns.Count; double originalLength=alignment.Length, originalPipeLength=before.Where(p=>p.Pipe).Sum(p=>p.Length);
            var referenceProfile=run.ReferenceProfileId; var offsetType=run.VerticalOffsetType; double verticalOffset=run.VerticalOffset; bool hadProfile=!run.ProfileId.IsNull;
            var unselected=network.PipeRuns.Cast<PressurePipeRun>().Where(r=>r.Name!=run.Name).Select(r=>Tuple.Create(r.Name,r.AlignmentId,((CivilAlignment)tr.GetObject(r.AlignmentId,OpenMode.ForRead)).Length)).ToList();
            var ends=new List<double>();
            if(options.Balance==PressureSplitBalance.PipeCount)
                foreach(ObjectId id in run.GetPartIds())
                {
                    if(!(tr.GetObject(id,OpenMode.ForRead) is PressurePipe pipe)) continue;
                    double a=0,b=0,offset=0; alignment.StationOffset(pipe.StartPoint.X,pipe.StartPoint.Y,ref a,ref offset); alignment.StationOffset(pipe.EndPoint.X,pipe.EndPoint.Y,ref b,ref offset);
                    ends.Add(Math.Max(a,b)-alignment.StartingStation);
                }
            var cuts=PressureSplitPlanner.RunCuts(originalLength,ends.ToArray(),options.Count,options.Balance,options.ManualBreaks);
            // Capture every point before modifying the original alignment. Break
            // splits from start to point; descending cuts always target the original run.
            var points=cuts.Select(d=> {double x=0,y=0; alignment.PointLocation(alignment.StartingStation+d,0,ref x,ref y); return new Point2d(x,y);}).ToArray();
            var resulting=new List<PressurePipeRun>{run};
            for(int i=points.Length-1;i>=0;i--)
            {
                int done=points.Length-1-i; progress("Breaking selected pipe run — native operation",done,points.Length,watch.Elapsed,true);
                // Synchronous Autodesk call: no worker thread, DoEvents or midcall cancellation.
                var created=run.Break(points[i],Name(options.RunName,done+2,used));
                if(created==null) throw new InvalidOperationException("Autodesk did not return a new pipe run."); resulting.Add(created);
                progress("Created pipe run "+created.Name,done+1,points.Length,watch.Elapsed,false);
            }
            if(network.PipeRuns.Count!=originalCount+options.Count-1) throw new InvalidOperationException("Unexpected resulting run count; transaction aborted.");
            double actualLength=resulting.Sum(r=>((CivilAlignment)tr.GetObject(r.AlignmentId,OpenMode.ForRead)).Length);
            foreach(var resultRun in resulting)
                if(resultRun.ReferenceProfileId!=referenceProfile || resultRun.VerticalOffsetType!=offsetType || Math.Abs(resultRun.VerticalOffset-verticalOffset)>0.000001 || (hadProfile&&resultRun.ProfileId.IsNull))
                    throw new InvalidOperationException("Run reference-profile/offset verification failed; transaction aborted.");
            if(Math.Abs(actualLength-originalLength)>Math.Max(0.001,originalLength*1e-7)) throw new InvalidOperationException("Resulting path lengths do not match the original; transaction aborted.");
            foreach(var other in unselected)
            {
                var existing=network.PipeRuns.Cast<PressurePipeRun>().SingleOrDefault(r=>r.Name==other.Item1);
                if(existing==null || existing.AlignmentId!=other.Item2 || Math.Abs(((CivilAlignment)tr.GetObject(existing.AlignmentId,OpenMode.ForRead)).Length-other.Item3)>0.001) throw new InvalidOperationException("An unselected run changed; transaction aborted.");
            }
            var after=Snapshot(network,tr);
            if(after.Any(p=>((PressurePart)tr.GetObject(p.Id,OpenMode.ForRead)).NetworkId!=network.ObjectId) || Math.Abs(after.Where(p=>p.Pipe).Sum(p=>p.Length)-originalPipeLength)>Math.Max(0.01,originalPipeLength*1e-7))
                throw new InvalidOperationException("Network ownership/pipe-length verification failed; transaction aborted.");
            return "Selected run split into "+options.Count+" runs in the SAME network; other runs retained. Native Break may create/split pipes, alignments and profiles. These checks do not certify design/profile fidelity.";
        }
        private static string SplitNetworks(Document document,PressurePipeNetwork network,List<PartState> before,Transaction tr,PressureSplitOptions options,Stopwatch watch,Action<string,int,int,TimeSpan,bool> progress)
        {
            if(network.HasPipeRun || network.PipeRuns.Count!=0) throw new InvalidOperationException("Separate-network mode is limited to part-based networks. Path-based network transfer is blocked to preserve pipe runs.");
            var states=before.ToDictionary(p=>p.Id); var neighbors=before.ToDictionary(p=>p.Id,p=>p.Ports.Where(port=>!port.Item1.IsNull).Select(port=>port.Item1).Distinct().ToList());
            if(neighbors.Any(p=>p.Value.Count>2 || p.Value.Count!=states[p.Key].Ports.Count(port=>!port.Item1.IsNull) || p.Value.Any(id=>!states.ContainsKey(id)))) throw new InvalidOperationException("This test version requires a simple part-based chain without branches, parallel loops or external connections.");
            foreach(var state in before)
            {
                var part=(PressurePart)tr.GetObject(state.Id,OpenMode.ForRead);
                if(part.GetProfileViewsDisplayingMe().Count>0) throw new InvalidOperationException("Parts displayed in profile views are blocked in separate-network test mode; use a simplified drawing copy.");
                for(int i=0;i<state.Ports.Count;i++)
                {
                    var port=state.Ports[i]; if(port.Item1.IsNull) continue;
                    if(port.Item2<0 || port.Item2>=states[port.Item1].Ports.Count || states[port.Item1].Ports[port.Item2].Item1!=state.Id || states[port.Item1].Ports[port.Item2].Item2!=i)
                        throw new InvalidOperationException("Non-reciprocal connections detected; transaction aborted.");
                }
            }
            var endpoint=before.Where(p=>neighbors[p.Id].Count<=1).OrderBy(p=>p.Id.Handle.Value).FirstOrDefault();
            if(endpoint==null) throw new InvalidOperationException("Closed-loop networks are not supported.");
            var ordered=new List<PartState>(); var visited=new HashSet<ObjectId>(); var current=endpoint;
            while(current!=null)
            { if(!visited.Add(current.Id)) throw new InvalidOperationException("Loop detected."); ordered.Add(current); var next=neighbors[current.Id].Where(id=>!visited.Contains(id)).ToList(); current=next.Count==0?null:states[next[0]]; }
            if(ordered.Count!=before.Count) throw new InvalidOperationException("Disconnected components are not supported by this chain splitter.");
            var pipes=ordered.Where(p=>p.Pipe).ToList(); var cuts=PressureSplitPlanner.PipeCuts(pipes.Select(p=>p.Length).ToArray(),options.Count,options.Balance,options.ManualBreaks);
            var pipeGroup=new Dictionary<ObjectId,int>(); for(int i=0;i<pipes.Count;i++) pipeGroup[pipes[i].Id]=cuts.Count(c=>i>=c);
            var groups=new Dictionary<ObjectId,int>(); int group=0;
            foreach(var state in ordered) { if(state.Pipe) group=pipeGroup[state.Id]; groups[state.Id]=group; }
            // Fittings/appurtenances following a pipe stay with that pipe's group.
            // At boundaries, connected ports are intentionally opened (no caps inserted).
            var boundary=new List<Tuple<PartState,int>>();
            foreach(var state in before) for(int i=0;i<state.Ports.Count;i++) if(!state.Ports[i].Item1.IsNull && groups[state.Id]!=groups[state.Ports[i].Item1]) boundary.Add(Tuple.Create(state,i));
            progress("Opening "+(boundary.Count/2)+" split-boundary connections",0,before.Count,watch.Elapsed,true);
            foreach(var cut in boundary)
            {
                var part=(PressurePart)tr.GetObject(cut.Item1.Id,OpenMode.ForWrite); if(!part.GetConnectionAt(cut.Item2).Open) part.DisconnectAt(cut.Item2);
            }
            var names=new HashSet<string>(CivilDocumentPressurePipesExtension.GetPressurePipeNetworkIds(CivilDocument.GetCivilDocument(document.Database)).Cast<ObjectId>().Select(id=>((PressurePipeNetwork)tr.GetObject(id,OpenMode.ForRead)).Name),StringComparer.OrdinalIgnoreCase);
            var networks=new List<PressurePipeNetwork>{network};
            for(int i=1;i<options.Count;i++)
            {
                var id=PressurePipeNetwork.Create(document.Database,Name(network.Name,i+1,names)); var target=(PressurePipeNetwork)tr.GetObject(id,OpenMode.ForWrite);
                target.PartsListId=network.PartsListId; target.ReferenceAlignmentId=network.ReferenceAlignmentId; target.ReferenceSurfaceId=network.ReferenceSurfaceId; target.LayerId=network.LayerId;
                networks.Add(target);
            }
            int completed=0;
            foreach(var state in ordered)
            {
                int index=groups[state.Id]; if(index!=0)
                {
                    progress("Transferring "+state.Name+" — native operation",completed,before.Count,watch.Elapsed,true);
                    tr.GetObject(state.Id,OpenMode.ForWrite); var target=networks[index];
                    if(state.Pipe) target.AddPipe(state.Id); else if(tr.GetObject(state.Id,OpenMode.ForRead) is PressureFitting) target.AddFitting(state.Id); else target.AddAppurtenance(state.Id);
                }
                progress("Processed "+state.Name,++completed,before.Count,watch.Elapsed,false);
            }
            // Verify exact ownership/membership, parts surviving, geometry, style,
            // reference IDs and every non-boundary connection before Commit.
            for(int i=0;i<networks.Count;i++) if(!new HashSet<ObjectId>(Parts(networks[i])).SetEquals(before.Where(p=>groups[p.Id]==i).Select(p=>p.Id))) throw new InvalidOperationException("Native transfer did not yield the planned memberships; transaction aborted.");
            foreach(var state in before)
            {
                if(state.Id.IsErased) throw new InvalidOperationException("A pressure part was erased; transaction aborted.");
                var part=(PressurePart)tr.GetObject(state.Id,OpenMode.ForRead);
                if(part.NetworkId!=networks[groups[state.Id]].ObjectId || part.LayerId!=state.Layer || part.StyleId!=state.Style || part.ReferenceAlignmentId!=state.Alignment || part.ReferenceSurfaceId!=state.Surface || part.Name!=state.Name || part.ConnectionCount!=state.Ports.Count)
                    throw new InvalidOperationException("Part ownership/settings changed unexpectedly; transaction aborted.");
                if(part is PressurePipe pipe && (!Near(pipe.StartPoint,state.Start) || !Near(pipe.EndPoint,state.End) || Math.Abs(pipe.Length3DCenterToCenter-state.Length)>0.000001)) throw new InvalidOperationException("Pipe geometry changed unexpectedly; transaction aborted.");
                for(int portIndex=0;portIndex<state.Ports.Count;portIndex++)
                {
                    var actual=part.GetConnectionAt(portIndex); var old=state.Ports[portIndex]; bool open=old.Item1.IsNull || groups[state.Id]!=groups[old.Item1];
                    if(!Near(actual.Position,state.Positions[portIndex]) || actual.Open!=open || (!open && (actual.ConnectedId!=old.Item1 || actual.ConnectedIndex!=old.Item2))) throw new InvalidOperationException("Connection verification failed; transaction aborted.");
                }
            }
            return "Created "+(options.Count-1)+" networks; total results "+options.Count+" including original. Original network retains group 1. Opened "+(boundary.Count/2)+" boundary connections; no parts erased and no caps added.";
        }
    }
}
