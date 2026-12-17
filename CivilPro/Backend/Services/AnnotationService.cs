using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.Civil.ApplicationServices;
using Autodesk.Civil.DatabaseServices;
using Autodesk.Civil.DatabaseServices.Styles;
using CivilEntity = Autodesk.Civil.DatabaseServices.Entity;
using CadEntity = Autodesk.AutoCAD.DatabaseServices.Entity;

namespace CivilPro.Annotation
{
    // All entry points are called synchronously by a command-owned modal form on the host UI thread.
    public sealed class AnnotationService
    {
        private readonly Document document;
        public AnnotationService(Document document) { this.document = document; }
        private void CheckDocument()
        {
            if (Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument != document)
                throw new InvalidOperationException("Return to the drawing used to open Annotation Assist.");
        }
        public AnnotationCatalog Scan()
        {
            CheckDocument();
            using (document.LockDocument())
            using (var transaction = document.Database.TransactionManager.StartTransaction())
                return Read(transaction);
        }
        private AnnotationCatalog Read(Transaction tr)
        {
            var catalog = new AnnotationCatalog();
            var styles = CivilDocument.GetCivilDocument(document.Database).Styles;
            var labels = styles.LabelStyles;
            AddStyles(catalog, tr, "Object / Surface", styles.SurfaceStyles);
            AddStyles(catalog, tr, "Object / Alignment", styles.AlignmentStyles);
            AddStyles(catalog, tr, "Object / Profile", styles.ProfileStyles);
            AddStyles(catalog, tr, "Object / Profile view", styles.ProfileViewStyles);
            AddStyles(catalog, tr, "Object / Section", styles.SectionStyles);
            AddStyles(catalog, tr, "Object / Section view", styles.SectionViewStyles);
            AddStyles(catalog, tr, "Object / Pipe", styles.PipeStyles);
            AddStyles(catalog, tr, "Object / Structure", styles.StructureStyles);
            AddStyles(catalog, tr, "Object / Point", styles.PointStyles);
            AddStyles(catalog, tr, "Label / General note", labels.GeneralNoteLabelStyles);
            AddStyles(catalog, tr, "Label / General line", labels.GeneralLineLabelStyles);
            AddStyles(catalog, tr, "Label / General curve", labels.GeneralCurveLabelStyles);
            AddStyles(catalog, tr, "Label / Surface elevation", labels.SurfaceLabelStyles.SpotElevationLabelStyles);
            AddStyles(catalog, tr, "Label / Surface slope", labels.SurfaceLabelStyles.SlopeLabelStyles);
            AddStyles(catalog, tr, "Label / Surface contour", labels.SurfaceLabelStyles.ContourLabelStyles);
            AddStyles(catalog, tr, "Label / Pipe plan-profile", labels.PipeLabelStyles.PlanProfileLabelStyles);
            AddStyles(catalog, tr, "Label / Pipe cross-section", labels.PipeLabelStyles.CrossSectionLabelStyles);
            AddStyles(catalog, tr, "Label / Pipe cross-profile", labels.PipeLabelStyles.CrossProfileLabelStyles);
            AddStyles(catalog, tr, "Label / Structure", labels.StructureLabelStyles.LabelStyles);
            AddStyles(catalog, tr, "Label / Point", labels.PointLabelStyles.LabelStyles);
            AddStyles(catalog, tr, "Label / Alignment station-offset", labels.AlignmentLabelStyles.StationOffsetLabelStyles);
            AddStyles(catalog, tr, "Label / Alignment line", labels.AlignmentLabelStyles.LineLabelStyles);
            AddStyles(catalog, tr, "Label / Alignment curve", labels.AlignmentLabelStyles.CurveLabelStyles);
            AddStyles(catalog, tr, "Label / Alignment spiral", labels.AlignmentLabelStyles.SpiralLabelStyles);
            AddStyles(catalog, tr, "Label / Profile view station-elevation", labels.ProfileViewLabelStyles.StationElevationLabelStyles);
            AddStyles(catalog, tr, "Label / Profile view depth", labels.ProfileViewLabelStyles.DepthLabelStyles);
            var byStyle = catalog.Styles.ToDictionary(s => s.Key);
            var table = (BlockTable)tr.GetObject(document.Database.BlockTableId, OpenMode.ForRead);
            foreach (ObjectId blockId in table)
            {
                var block = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
                if (!block.IsLayout || block.IsFromExternalReference) continue;
                foreach (ObjectId id in block)
                {
                    try
                    {
                        var entity = tr.GetObject(id, OpenMode.ForRead) as CadEntity;
                        if (!(entity is CivilEntity) && !(entity is CogoPoint)) continue;
                        string reason = BlockReason(entity, tr);
                        if (entity is LabelGroup) { catalog.Warnings.Add(id.Handle + ": label group excluded (subentity styles require separate handling)."); continue; }
                        if (entity is GeneralSegmentLabel segment)
                        {
                            AddItem(catalog, byStyle, entity, "Line", segment.LineLabelStyleId, reason);
                            AddItem(catalog, byStyle, entity, "Curve", segment.CurveLabelStyleId, reason);
                        }
                        else if (entity is CogoPoint point)
                        {
                            var pointReason = !point.StyleIdOverride.IsNull || !point.LabelStyleIdOverride.IsNull
                                ? "Point group overrides active; manage group styles first" : reason;
                            AddItem(catalog, byStyle, entity, "Style", point.StyleId, pointReason);
                            AddItem(catalog, byStyle, entity, "Point label", point.LabelStyleId, pointReason);
                        }
                        else if (entity is Label || entity is Autodesk.Civil.DatabaseServices.Surface || entity is Alignment ||
                            entity is Profile || entity is ProfileView || entity is Autodesk.Civil.DatabaseServices.Section || entity is SectionView ||
                            entity is Pipe || entity is Structure)
                            AddItem(catalog, byStyle, entity, "Style", ((CivilEntity)entity).StyleId, reason);
                        else catalog.Warnings.Add(id.Handle + ": " + entity.GetType().Name + " not supported in this release.");
                    }
                    catch (System.Exception ex) { catalog.Warnings.Add(id.Handle + ": cannot inspect: " + ex.Message); }
                }
            }
            return catalog;
        }
        private static string BlockReason(CadEntity entity, Transaction tr)
        {
            if (entity is CivilEntity civil && (civil.IsReferenceObject || civil.IsReferenceSubObject)) return "Referenced object";
            if (entity is CogoPoint point && (point.IsLocked || point.IsProjectPoint)) return "Locked or project point";
            if (((LayerTableRecord)tr.GetObject(entity.LayerId, OpenMode.ForRead)).IsLocked) return "Locked layer";
            return null;
        }
        private static void AddStyles(AnnotationCatalog catalog, Transaction tr, string category, StyleCollectionBase collection)
        {
            for (int i = 0; i < collection.Count; i++) AddStyle(catalog, tr, category, collection[i], new HashSet<ObjectId>());
        }
        private static void AddStyle(AnnotationCatalog catalog, Transaction tr, string category, ObjectId id, HashSet<ObjectId> visited)
        {
            if (!visited.Add(id)) throw new InvalidOperationException("Circular label-style hierarchy.");
            var style = (StyleBase)tr.GetObject(id, OpenMode.ForRead);
            if (!catalog.Styles.Any(s => s.Key == id.Handle.ToString()))
                catalog.Styles.Add(new AnnotationStyle { Key = id.Handle.ToString(), Category = category, Name = style.Name });
            if (style is LabelStyle label)
                for (int i = 0; i < label.ChildrenCount; i++) AddStyle(catalog, tr, category, label[i], visited);
        }
        private static void AddItem(AnnotationCatalog catalog, Dictionary<string, AnnotationStyle> styles, CadEntity entity, string slot, ObjectId id, string reason)
        {
            var key = id.IsNull ? "" : id.Handle.ToString();
            if (!styles.TryGetValue(key, out var style))
            { catalog.Warnings.Add(entity.Handle + " / " + slot + ": unassigned or unsupported style category."); return; }
            catalog.Items.Add(new AnnotationItem { Handle = entity.Handle.ToString(), Slot = slot, StyleKey = key,
                Category = style.Category, Type = entity.GetType().Name, Layer = entity.Layer, Problem = reason });
        }
        private ObjectId Id(string handle) => document.Database.GetObjectId(false, new Handle(Convert.ToInt64(handle, 16)), 0);
        private static void SetStyle(CadEntity entity, string slot, ObjectId style)
        {
            if (slot == "Line") ((GeneralSegmentLabel)entity).LineLabelStyleId = style;
            else if (slot == "Curve") ((GeneralSegmentLabel)entity).CurveLabelStyleId = style;
            else if (slot == "Point label") ((CogoPoint)entity).LabelStyleId = style;
            else if (entity is CogoPoint point) point.StyleId = style;
            else ((CivilEntity)entity).StyleId = style;
        }
        public int Apply(IEnumerable<AnnotationChange> preview)
        {
            CheckDocument();
            var changes = preview.Where(c => c.Apply).ToArray();
            if (changes.Length == 0) throw new InvalidOperationException("No checked changes.");
            if (changes.Select(c => c.Key).Distinct().Count() != changes.Length) throw new InvalidOperationException("Duplicate preview rows.");
            using (document.LockDocument())
            using (var tr = document.Database.TransactionManager.StartTransaction())
            {
                var before = Read(tr);
                AnnotationPlanner.ValidateBatch(changes, before);
                foreach (var change in changes)
                {
                    var entity = (CadEntity)tr.GetObject(Id(change.Handle), OpenMode.ForWrite);
                    SetStyle(entity, change.Slot, Id(change.TargetKey));
                }
                // Verify all supported assignments, including the other slot of two-style labels/points.
                var after = Read(tr);
                var afterItems = after.Items.ToDictionary(i => i.Key);
                var changed = changes.ToDictionary(c => c.Key, c => c.TargetKey);
                foreach (var old in before.Items)
                {
                    afterItems.TryGetValue(old.Key, out var now);
                    string expected = changed.TryGetValue(old.Key, out var target) ? target : old.StyleKey;
                    if (now == null || now.StyleKey != expected || now.Layer != old.Layer || now.Type != old.Type)
                        throw new InvalidOperationException("Style verification failed at " + old.Handle + "; batch rolled back.");
                }
                if (after.Warnings.Except(before.Warnings).Any()) throw new InvalidOperationException("New inspection errors after replacement; batch rolled back.");
                tr.Commit();
            }
            try { document.Editor.Regen(); }
            catch (Autodesk.AutoCAD.Runtime.Exception ex) { document.Editor.WriteMessage("\n[CivilPro] Styles committed; display regeneration needs review: {0}", ex.Message); }
            return changes.Length;
        }
        public int Locate(IEnumerable<string> handles)
        {
            CheckDocument();
            using (var tr = document.Database.TransactionManager.StartTransaction())
            {
                var ids = handles.Distinct().Select(Id).Where(id => ((CadEntity)tr.GetObject(id, OpenMode.ForRead)).OwnerId == document.Database.CurrentSpaceId).ToArray();
                if (ids.Length == 0) throw new InvalidOperationException("No matching objects in the current space. Switch to the appropriate model/layout space and retry.");
                Extents3d? bounds = null;
                foreach (var id in ids)
                {
                    var entity = (CadEntity)tr.GetObject(id, OpenMode.ForRead);
                    try { var ext = entity.GeometricExtents; if (bounds == null) bounds = ext; else { var b = bounds.Value; b.AddExtents(ext); bounds = b; } }
                    catch (Autodesk.AutoCAD.Runtime.Exception) { /* Selection still works for entities without extents. */ }
                }
                document.Editor.SetImpliedSelection(ids);
                if (bounds.HasValue)
                {
                    using (var view = document.Editor.GetCurrentView())
                    {
                        // Transform all extents into the current view's display coordinate system.
                        var transform = Matrix3d.PlaneToWorld(view.ViewDirection);
                        transform = Matrix3d.Displacement(view.Target - Point3d.Origin) * transform;
                        transform = Matrix3d.Rotation(-view.ViewTwist, view.ViewDirection, view.Target) * transform;
                        var ext = bounds.Value; ext.TransformBy(transform.Inverse());
                        view.CenterPoint = new Point2d((ext.MinPoint.X + ext.MaxPoint.X) / 2, (ext.MinPoint.Y + ext.MaxPoint.Y) / 2);
                        var aspect = view.Width / view.Height;
                        view.Height = Math.Max(1, Math.Max(ext.MaxPoint.Y - ext.MinPoint.Y, (ext.MaxPoint.X - ext.MinPoint.X) / aspect)) * 1.15;
                        view.Width = view.Height * aspect;
                        document.Editor.SetCurrentView(view);
                    }
                }
                return ids.Length;
            }
        }
    }
}


