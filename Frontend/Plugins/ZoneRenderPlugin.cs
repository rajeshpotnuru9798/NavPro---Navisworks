using System;
using System.Collections.Generic;
using Autodesk.Navisworks.Api;
using Autodesk.Navisworks.Api.Plugins;
using NavPro.Backend.Core;
using NavPro.Classes;

namespace NavPro.Frontend.Plugins
{
    [Plugin("ZoneRender", NavProIdentity.DeveloperId, DisplayName = "NavPro zone display")]
    public sealed class ZoneRenderPlugin : RenderPlugin
    {
        internal static Document Document;
        internal static IList<DefinedZone> Zones = new List<DefinedZone>();
        internal static bool Visible = true;
        internal static double Width = 4;
        internal static string OnlyZone;
        public override void Render(View view, Autodesk.Navisworks.Api.Graphics graphics)
        {
            if (!Visible || Document == null || Autodesk.Navisworks.Api.Application.ActiveDocument != Document) return;
            graphics.LineWidth(Width);
            foreach (var zone in Zones)
            {
                if (OnlyZone != null && !string.Equals(zone.Name, OnlyZone, StringComparison.Ordinal)) continue;
                int c = zone.ColorRgb;
                graphics.Color(new Autodesk.Navisworks.Api.Color(((c >> 16) & 255) / 255.0, ((c >> 8) & 255) / 255.0, (c & 255) / 255.0), 1);
                for (int i = 0; i < zone.Vertices.Count; i++)
                {
                    var a = zone.Vertices[i]; var b = zone.Vertices[(i + 1) % zone.Vertices.Count];
                    var a0 = new Point3D(a.X, a.Y, zone.MinimumZ); var b0 = new Point3D(b.X, b.Y, zone.MinimumZ);
                    var a1 = new Point3D(a.X, a.Y, zone.MaximumZ); var b1 = new Point3D(b.X, b.Y, zone.MaximumZ);
                    graphics.Line(a0, b0); graphics.Line(a1, b1); graphics.Line(a0, a1);
                }
            }
        }
    }
}
