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
            double scale = UnitConversion.ScaleFactor(document.Units, Units.Meters);
            var faces = new List<CoverTriangle>();
            foreach (var item in roots.SelectMany(r => r.DescendantsAndSelf).Where(i => i.HasGeometry).Distinct())
            { Guard(); faces.AddRange(VerticalClearanceService.ReadMesh(item, scale)); if (faces.Count > 250000) throw new InvalidOperationException("Surface exceeds 250,000 triangles. Select a smaller area."); }
            var inputs = points.Select(p => new CoverPoint(p.X * scale, p.Y * scale, p.Z * scale)).ToList();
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
