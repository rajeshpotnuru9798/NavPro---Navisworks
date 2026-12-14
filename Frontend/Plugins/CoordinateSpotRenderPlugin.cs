using Autodesk.Navisworks.Api;
using Autodesk.Navisworks.Api.Plugins;
using NavPro.Backend.Services;
using NavPro.Classes;
using System.Globalization;

namespace NavPro.Frontend.Plugins
{
    [Plugin("CoordinateSpotRender", NavProIdentity.DeveloperId, DisplayName = "Coordinate spot display")]
    public sealed class CoordinateSpotRenderPlugin : RenderPlugin
    {
        internal static Document Document;
        internal static CoordinateSpots Data;
        public override void OverlayRender(View view, Autodesk.Navisworks.Api.Graphics graphics)
        {
            if (Document == null || Data == null || Autodesk.Navisworks.Api.Application.ActiveDocument != Document) return;
            graphics.LineWidth(3);
            using (var font = new TextFontInfo("Arial", 10, 700, false, false))
            foreach (var spot in Data.Items)
            {
                var projected = view.ProjectPoint(new Point3D(spot.X, spot.Y, spot.Z), false, true);
                if (projected == null || projected.X < 0 || projected.Y < 0 || projected.X >= view.Width || projected.Y >= view.Height) continue;
                int rgb = spot.ColorRgb;
                graphics.Color(new Autodesk.Navisworks.Api.Color(((rgb >> 16) & 255) / 255.0, ((rgb >> 8) & 255) / 255.0, (rgb & 255) / 255.0), 1);
                var p = new Point2D(projected.X, projected.Y);
                graphics.Line(new Point2D(projected.X - 8, projected.Y), new Point2D(projected.X + 8, projected.Y));
                graphics.Line(new Point2D(projected.X, projected.Y - 8), new Point2D(projected.X, projected.Y + 8));
                graphics.Circle(p, 6, false);
                string[] lines = {
                    spot.Name ?? "",
                    string.Format(CultureInfo.InvariantCulture, "X: {0:0.00} {1}", spot.X, Data.Units),
                    string.Format(CultureInfo.InvariantCulture, "Y: {0:0.00} {1}", spot.Y, Data.Units),
                    string.Format(CultureInfo.InvariantCulture, "Z: {0:0.00} {1}", spot.Z, Data.Units)
                };
                for (int i = 0; i < lines.Length; i++)
                    if (graphics.CanRenderText2D(font, lines[i])) graphics.Text2D(font, lines[i], p, 8, 8 - i * 16);
            }
        }
    }
}
