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
    public sealed class AlignmentMergeService
    {
        public IList<AlignmentOption> Inspect(Document document)
        {
            var result = new List<AlignmentOption>();
            using (document.LockDocument())
            using (var tr = document.Database.TransactionManager.StartTransaction())
                foreach (ObjectId id in CivilDocument.GetCivilDocument(document.Database).GetAlignmentIds())
                {
                    var alignment = (CivilAlignment)tr.GetObject(id, OpenMode.ForRead);
                    result.Add(new AlignmentOption { Id = id, Name = alignment.Name, Entities = alignment.Entities.Count,
                        Length = alignment.Length, ReadOnly = alignment.IsReferenceObject, DestinationRestriction = DestinationRestriction(alignment) });
                }
            return result.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        private static string DestinationRestriction(CivilAlignment alignment)
        {
            if (alignment.IsReferenceObject) return "Reference alignments cannot be destinations.";
            if (alignment.IsOffsetAlignment || alignment.IsConnectedAlignment || alignment.HasRoundabout)
                return "Dynamic offset/connected/roundabout destinations are not supported; choose an independent alignment.";
            // Sited alignment edits can interact with parcels. Do not silently alter them.
            if (!alignment.IsSiteless) return "Choose a siteless destination to avoid site/parcel interactions.";
            if (alignment.Entities.Count == 0) return "Choose a nonempty destination alignment.";
            return null;
        }
        private static AlignmentPoint P(Point2d point) => new AlignmentPoint(point.X, point.Y);
        private static Point3d P3(AlignmentPoint point) => new Point3d(point.X, point.Y, 0);
        private static AlignmentSegment Line(Point2d start, Point2d end, double length) => new AlignmentSegment { Kind = AlignmentSegmentKind.Line, Start = P(start), End = P(end), Length = length };
        private static AlignmentSegment Arc(Point2d start, Point2d end, double length, Point2d center, double radius, bool clockwise, bool major) =>
            new AlignmentSegment { Kind = AlignmentSegmentKind.Arc, Start = P(start), End = P(end), Length = length, Center = P(center), Radius = radius, Clockwise = clockwise, GreaterThan180 = major };
        private static AlignmentSegment Spiral(Point2d start, Point2d end, double length, Point2d pi, double radiusIn, double radiusOut, double startDirection, double endDirection, SpiralDirectionType direction, Autodesk.Civil.SpiralType definition) =>
            new AlignmentSegment { Kind = AlignmentSegmentKind.Spiral, Start = P(start), End = P(end), Length = length, SpiralPi = P(pi), RadiusIn = radiusIn, RadiusOut = radiusOut,
                StartDirection = startDirection, EndDirection = endDirection, Clockwise = direction == SpiralDirectionType.DirectionRight, SpiralDefinition = (int)definition };
        private static AlignmentSegment ReadSubEntity(AlignmentSubEntity sub)
        {
            if (sub is AlignmentSubEntityLine line) return Line(line.StartPoint, line.EndPoint, line.Length);
            if (sub is AlignmentSubEntityArc arc) return Arc(arc.StartPoint, arc.EndPoint, arc.Length, arc.CenterPoint, arc.Radius, arc.Clockwise, arc.GreaterThan180);
            if (sub is AlignmentSubEntitySpiral spiral) return Spiral(spiral.StartPoint, spiral.EndPoint, spiral.Length, spiral.SPIPoint, spiral.RadiusIn, spiral.RadiusOut, spiral.StartDirection, spiral.EndDirection, spiral.Direction, spiral.SpiralDefinition);
            throw new InvalidOperationException("Unsupported alignment subentity: " + sub.SubEntityType + ". Geometry will not be tessellated or approximated.");
        }
        private static void AppendSnapshot(List<AlignmentSegment> segments, AlignmentEntity entity)
        {
            if (entity is AlignmentLine line) segments.Add(Line(line.StartPoint, line.EndPoint, line.Length));
            else if (entity is AlignmentArc arc) segments.Add(Arc(arc.StartPoint, arc.EndPoint, arc.Length, arc.CenterPoint, arc.Radius, arc.Clockwise, arc.GreaterThan180));
            else if (entity is AlignmentSpiral spiral) segments.Add(Spiral(spiral.StartPoint, spiral.EndPoint, spiral.Length, spiral.SPIPoint, spiral.RadiusIn, spiral.RadiusOut, spiral.StartDirection, spiral.EndDirection, spiral.Direction, spiral.SpiralDefinition));
            else
            {
                // SCS/STS/etc. groups are flattened into their actual analytic
                // subentities, NOT sampled polylines. Source constraint/group
                // relationships are not transferred; copies are fixed geometry.
                if (entity.SubEntityCount == 0) throw new InvalidOperationException("Unsupported empty entity group: " + entity.EntityType);
                for (int i = 0; i < entity.SubEntityCount; i++) segments.Add(ReadSubEntity(entity[i]));
            }
        }
        private static AlignmentGeometry Snapshot(CivilAlignment alignment, out List<int> entityIds)
        {
            var geometry = new AlignmentGeometry { Key = alignment.ObjectId.ToString(), Name = alignment.Name };
            var entities = alignment.Entities; entityIds = new List<int>();
            if (entities.Count == 0) return geometry;
            int id = entities.FirstEntity;
            for (int i = 0; i < entities.Count; i++)
            {
                if (entityIds.Contains(id)) throw new InvalidOperationException(alignment.Name + " contains a loop in its entity path.");
                var entity = entities.EntityAtId(id); entityIds.Add(id); AppendSnapshot(geometry.Segments, entity);
                if (i == entities.Count - 1 && id != entities.LastEntity)
                    throw new InvalidOperationException(alignment.Name + " contains disconnected/unordered alignment entities.");
                id = entity.EntityAfter;
            }
            return geometry;
        }
        private static AlignmentGeometry Snapshot(CivilAlignment alignment) => Snapshot(alignment, out _);
        private static AlignmentEntity Add(AlignmentEntityCollection entities, int previous, AlignmentSegment segment)
        {
            switch (segment.Kind)
            {
                case AlignmentSegmentKind.Line: return entities.AddFixedLine(previous, P3(segment.Start), P3(segment.End));
                case AlignmentSegmentKind.Arc: return entities.AddFixedCurve(previous, P3(segment.Start), P3(segment.End), segment.Radius, segment.Clockwise, segment.GreaterThan180);
                case AlignmentSegmentKind.Spiral: return entities.AddFixedSpiral(previous, P3(segment.Start), P3(segment.SpiralPi), segment.RadiusIn, segment.RadiusOut, segment.Length, segment.Clockwise, (Autodesk.Civil.SpiralType)segment.SpiralDefinition);
                default: throw new InvalidOperationException("Unsupported geometry type.");
            }
        }
        private static void VerifyGeometry(AlignmentGeometry expected, AlignmentGeometry actual)
        {
            if (expected.Segments.Count != actual.Segments.Count || expected.Segments.Where((s, i) => !AlignmentMergePlanner.SameShape(s, actual.Segments[i])).Any())
                throw new InvalidOperationException("Geometry verification failed for " + expected.Name + "; no merge transaction committed.");
        }
        public AlignmentMergeResult Merge(Document document, ObjectId destinationId, IList<ObjectId> sourceIds, Action<string, int, int, TimeSpan, bool> progress)
        {
            if (sourceIds == null || sourceIds.Count == 0 || sourceIds.Contains(destinationId) || sourceIds.Distinct().Count() != sourceIds.Count)
                throw new ArgumentException("Choose one destination and distinct source alignments.");
            var watch = Stopwatch.StartNew(); var result = new AlignmentMergeResult();
            using (document.LockDocument())
            using (var tr = document.Database.TransactionManager.StartTransaction())
            {
                progress("Inspecting horizontal geometry and dependencies", 0, 0, watch.Elapsed, true);
                var destination = (CivilAlignment)tr.GetObject(destinationId, OpenMode.ForRead);
                string restriction = DestinationRestriction(destination);
                if (restriction != null) throw new InvalidOperationException(restriction);
                if (((LayerTableRecord)tr.GetObject(destination.LayerId, OpenMode.ForRead)).IsLocked) throw new InvalidOperationException("The destination layer is locked. Unlock it before merging.");
                var original = Snapshot(destination, out var originalEntityIds);
                var sources = new List<Tuple<CivilAlignment, AlignmentGeometry>>();
                foreach (ObjectId id in sourceIds)
                {
                    var source = (CivilAlignment)tr.GetObject(id, OpenMode.ForRead);
                    if (source.IsReferenceObject) throw new InvalidOperationException(source.Name + " is a reference alignment. Select local alignments.");
                    sources.Add(Tuple.Create(source, Snapshot(source)));
                }
                progress("Checking endpoint order, direction and duplicate geometry", 0, 0, watch.Elapsed, true);
                var plan = AlignmentMergePlanner.Plan(original, sources.Select(s => s.Item2).ToList());
                var expected = new AlignmentGeometry { Key = original.Key, Name = original.Name, Segments = original.Segments.Concat(plan.Sources.SelectMany(s => s.Segments)).ToList() };
                double startingStation = destination.StartingStation, referenceStation = destination.ReferencePointStation;
                var referencePoint = P(destination.ReferencePoint); var layer = destination.LayerId; var style = destination.StyleId;
                destination.UpgradeOpen(); int previous = destination.Entities.LastEntity, done = 0;
                foreach (var source in plan.Sources)
                    foreach (var segment in source.Segments)
                    {
                        progress("Adding " + source.Source.Name + (source.Reversed ? " (reversed copy)" : "") + " — " + segment.Kind, done, plan.SegmentCount, watch.Elapsed, true);
                        // Public native calls are synchronous, main-thread-only
                        // and have no progress/cancellation callbacks. No DoEvents,
                        // worker APIs or UI reentrancy while the transaction is live.
                        var added = Add(destination.Entities, previous, segment);
                        if (added == null) throw new InvalidOperationException("Autodesk did not create the requested geometry.");
                        var check = new List<AlignmentSegment>(); AppendSnapshot(check, added);
                        if (check.Count != 1 || !AlignmentMergePlanner.SameShape(segment, check[0]))
                            throw new InvalidOperationException("Autodesk could not reproduce a " + segment.Kind + " exactly within numeric tolerance. Transaction aborted.");
                        previous = added.EntityId; done++;
                        progress("Added " + source.Source.Name, done, plan.SegmentCount, watch.Elapsed, false);
                    }
                progress("Updating destination and verifying all geometry", done, plan.SegmentCount, watch.Elapsed, true);
                destination.Update();
                VerifyGeometry(expected, Snapshot(destination, out var actualEntityIds));
                if (!originalEntityIds.SequenceEqual(actualEntityIds.Take(originalEntityIds.Count)) ||
                    !AlignmentMergePlanner.SameNumber(startingStation, destination.StartingStation) ||
                    !AlignmentMergePlanner.SameNumber(referenceStation, destination.ReferencePointStation) || !AlignmentMergePlanner.Near(referencePoint, P(destination.ReferencePoint)) ||
                    destination.LayerId != layer || destination.StyleId != style)
                    throw new InvalidOperationException("Destination geometry/settings changed unexpectedly; transaction aborted.");
                foreach (var source in sources)
                {
                    if (source.Item1.IsErased || source.Item1.Name != source.Item2.Name) throw new InvalidOperationException("A source alignment changed unexpectedly; transaction aborted.");
                    VerifyGeometry(source.Item2, Snapshot(source.Item1));
                }
                progress("Committing changes — sources retained, drawing not saved", done, plan.SegmentCount, watch.Elapsed, true);
                tr.Commit();
                result = new AlignmentMergeResult { SourcesMerged = plan.Sources.Count, SourcesReversed = plan.Sources.Count(s => s.Reversed), SegmentsAdded = done, Destination = destination.Name, Elapsed = watch.Elapsed };
            }
            // Never misreport a postcommit display/regen failure as rollback.
            try { document.Editor.Regen(); } catch { }
            try { document.Editor.WriteMessage("\n[CivilPro] MergeAlignments completed: {0} sources, {1} geometry pieces, {2} reversed copies → {3}. Sources retained. Elapsed {4:g}. Drawing updated, not saved. Inspect dependent objects before saving.\n", result.SourcesMerged, result.SegmentsAdded, result.SourcesReversed, result.Destination, result.Elapsed); } catch { }
            return result;
        }
    }
}
