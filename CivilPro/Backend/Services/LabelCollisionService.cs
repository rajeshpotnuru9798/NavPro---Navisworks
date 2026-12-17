using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Globalization;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.Civil.DatabaseServices;
using CadEntity=Autodesk.AutoCAD.DatabaseServices.Entity;

namespace CivilPro.BatchAnnotation
{
    public static class LabelCollisionService
    {
        private static LabelBox Bounds(CadEntity e){var b=e.GeometricExtents;return new LabelBox(b.MinPoint.X,b.MinPoint.Y,b.MaxPoint.X,b.MaxPoint.Y);}
        internal static string Definition(Label l)
        {
            string value=l is SurfaceElevationLabel spot?spot.Location.ToString():l is SurfaceSlopeLabel slope?slope.Location.ToString():l is PipeLabel p?p.Ratio.ToString("R",CultureInfo.InvariantCulture):l is PressurePipeLabel pp?pp.Ratio.ToString("R",CultureInfo.InvariantCulture):l is GeneralSegmentLabel seg?seg.Ratio.ToString("R",CultureInfo.InvariantCulture)+"|"+seg.LineLabelStyleId.Handle+"|"+seg.CurveLabelStyleId.Handle:l is PressureFittingLabel f?f.Ratio.ToString("R",CultureInfo.InvariantCulture):l is PressureAppurtenanceLabel a?a.Ratio.ToString("R",CultureInfo.InvariantCulture):"";
            return l.FeatureId.Handle+"|"+l.StyleId.Handle+"|"+l.LayerId.Handle+"|"+value;
        }
        public static void Arrange(Database db,Transaction tr,IList<Tuple<ObjectId,BatchPlacement>> created,BatchPlan plan,Action<string,int,int,TimeSpan> progress,Stopwatch watch)
        {
            var o=plan.Options;if(!o.AvoidOverlaps){plan.LayoutSummary="Automatic rearrangement disabled.";return;}
            var ids=new HashSet<ObjectId>(created.Select(x=>x.Item1));var fixedBoxes=new List<LabelBox>();int unreadable=0;
            var definitions=created.ToDictionary(x=>x.Item1,x=>Definition((Label)tr.GetObject(x.Item1,OpenMode.ForRead)));
            var table=(BlockTable)tr.GetObject(db.BlockTableId,OpenMode.ForRead);var model=(BlockTableRecord)tr.GetObject(table[BlockTableRecord.ModelSpace],OpenMode.ForRead);
            foreach(ObjectId id in model)
            {
                if(ids.Contains(id))continue;var e=tr.GetObject(id,OpenMode.ForRead) as CadEntity;
                if(!(e is LabelBase)&&!(e is DBText)&&!(e is MText)&&!(e is MLeader)&&!(e is Dimension))continue;
                try{fixedBoxes.Add(Bounds(e));}catch{unreadable++;}
            }
            // Reserve all starting positions, including labels not processed yet.
            var boxes=new Dictionary<ObjectId,LabelBox>();foreach(var item in created)try{boxes[item.Item1]=Bounds((CadEntity)tr.GetObject(item.Item1,OpenMode.ForRead));}catch{item.Item2.LayoutResult="Not checked: native extents unavailable";}
            int moved=0,unresolved=0,clear=0,notChecked=created.Count-boxes.Count,done=0;
            foreach(var item in created)
            {
                var row=item.Item2;var label=(Label)tr.GetObject(item.Item1,OpenMode.ForWrite);
                if(boxes.TryGetValue(item.Item1,out var originalBox))
                {
                    var obstacles=fixedBoxes.Concat(boxes.Where(p=>p.Key!=item.Item1).Select(p=>p.Value)).ToList();
                    if(LabelCollisionPlanner.Clear(originalBox,obstacles,o.LabelGap)){row.LayoutResult="Clear (XY bounds)";clear++;}
                    else if(label.Pinned||!label.AllowsDragging){row.LayoutResult="Unresolved: label is pinned/not draggable";unresolved++;}
                    else
                    {
                        Point3d original=label.LabelLocation;bool originalDragged=label.Dragged;bool success=false;
                        foreach(var offset in LabelCollisionPlanner.Offsets(o.SearchRadius))
                        {
                            try
                            {
                                var target=new Point3d(original.X+offset.Item1,original.Y+offset.Item2,original.Z);label.LabelLocation=target;label.RecordGraphicsModified(true);
                                if(label.LabelLocation.DistanceTo(target)>1e-7)continue;
                                var candidate=Bounds(label);
                                // Unchanged extents after a nonzero drag cannot certify a new position.
                                if(Math.Abs(candidate.MinX-originalBox.MinX)+Math.Abs(candidate.MinY-originalBox.MinY)+Math.Abs(candidate.MaxX-originalBox.MaxX)+Math.Abs(candidate.MaxY-originalBox.MaxY)<1e-8)continue;
                                if(!LabelCollisionPlanner.Clear(candidate,obstacles,o.LabelGap))continue;
                                boxes[item.Item1]=candidate;row.LayoutResult="Moved: native dragged label";success=true;moved++;break;
                            }
                            catch(Autodesk.AutoCAD.Runtime.Exception){/* Unsupported placement: try another bounded candidate, then restore. */}
                            catch(InvalidOperationException){/* Pinned/native placement rejection. */}
                            catch(ArgumentException){/* Invalid native candidate/extents; never certify this candidate. */}
                        }
                        if(!success)
                        {
                            // New labels only. Reset dragged state after unsuccessful trials.
                            if(originalDragged)label.LabelLocation=original;else label.ResetLocation();label.RecordGraphicsModified(true);
                            if(label.LabelLocation.DistanceTo(original)>1e-7||label.Dragged!=originalDragged)throw new InvalidOperationException("Could not restore unresolved label; entire batch aborted.");
                            boxes[item.Item1]=Bounds(label);row.LayoutResult="Unresolved: no verified free position in search radius";unresolved++;
                        }
                    }
                }
                progress?.Invoke("Verifying automatic label arrangement",++done,created.Count,watch.Elapsed);
            }
            // Re-read final native extents: cached graphics/style behavior must not yield a false pass.
            foreach(var item in created.Where(x=>x.Item2.LayoutResult.StartsWith("Clear")||x.Item2.LayoutResult.StartsWith("Moved")))
            {
                try
                {
                    var b=Bounds((CadEntity)tr.GetObject(item.Item1,OpenMode.ForRead));
                    var others=fixedBoxes.Concat(created.Where(x=>x.Item1!=item.Item1).Select(x=>Bounds((CadEntity)tr.GetObject(x.Item1,OpenMode.ForRead))));
                    if(!LabelCollisionPlanner.Clear(b,others,o.LabelGap)){item.Item2.LayoutResult="Unresolved: final envelope overlap";unresolved++;}
                }catch{item.Item2.LayoutResult="Not checked: final bounds unavailable";notChecked++;}
            }
            foreach(var item in definitions)if(Definition((Label)tr.GetObject(item.Key,OpenMode.ForRead))!=item.Value)throw new InvalidOperationException("Label attachment/measurement point or style changed during layout; batch aborted.");
            plan.LayoutSummary="Layout: "+moved+" moved; "+unresolved+" unresolved; "+notChecked+" not checked; "+unreadable+" fixed annotation bounds unreadable. Only checked labels moved. Conservative XY envelope check, not an overlap-free guarantee.";
            plan.Notes.Add(plan.LayoutSummary);plan.Notes.AddRange(created.Where(x=>x.Item2.LayoutResult.StartsWith("Unresolved")||x.Item2.LayoutResult.StartsWith("Not checked")).Select(x=>x.Item1.Handle+" / "+x.Item2.Name+": "+x.Item2.LayoutResult));
        }
    }
}
