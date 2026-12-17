using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Navisworks.Api;
using NavPro.Backend.Core;

namespace NavPro.Backend.Services
{
    internal sealed class NavRouteService
    {
        private readonly Document document;
        private readonly int thread = System.Threading.Thread.CurrentThread.ManagedThreadId;
        public NavRouteService(Document document) { this.document = document; }
        public void Guard() { if (thread != System.Threading.Thread.CurrentThread.ManagedThreadId || Autodesk.Navisworks.Api.Application.ActiveDocument != document || document.IsDisposed) throw new InvalidOperationException("The active document changed; reopen NavRoute."); }
        public List<CoverPoint> Generate(IList<Point3D> points, IList<ModelItem> roots, double offset)
        {
            Guard();
#if NAVPRO_COM_GEOMETRY
            if (roots == null || roots.Count == 0) throw new InvalidOperationException("Select and load a triangulated road or grading surface first.");
            if (points == null || points.Count < 2) throw new InvalidOperationException("Pick at least two route points before generating.");
            double scale = UnitConversion.ScaleFactor(document.Units, Units.Meters);
            var inputs = points.Select(p => new CoverPoint(p.X * scale, p.Y * scale, p.Z * scale)).ToList();
            var faces = new List<CoverTriangle>();
            foreach (var item in roots.SelectMany(r => r.DescendantsAndSelf).Where(i => i.HasGeometry).Distinct())
            { Guard(); faces.AddRange(VerticalClearanceService.ReadMesh(item, scale, t => NavRouteGeometry.IntersectsRouteBounds(t, inputs))); if (faces.Count > 250000) throw new InvalidOperationException("Route-area geometry exceeds 250,000 triangles. Shorten the route or select a smaller surface."); }
            return NavRouteGeometry.Project(inputs, faces, offset * scale).Select(p => new CoverPoint(p.X / scale, p.Y / scale, p.Z / scale)).ToList();
#else
            throw new NotSupportedException("The matching Navisworks COM geometry bridge is unavailable for this build.");
#endif
        }
        public void Move(CoverPoint position, CoverPoint target)
        {
            Guard(); using (var view = document.CurrentViewpoint.Value.CreateCopy())
            { view.Position = new Point3D(position.X, position.Y, position.Z); view.PointAt(new Point3D(target.X, target.Y, target.Z)); document.CurrentViewpoint.CopyFrom(view); }
        }
    }
}
