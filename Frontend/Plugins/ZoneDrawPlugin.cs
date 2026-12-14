using System;
using System.Collections.Generic;
using Autodesk.Navisworks.Api;
using Autodesk.Navisworks.Api.Plugins;
using NavPro.Classes;

namespace NavPro.Frontend.Plugins
{
    [Plugin("ZoneDraw", NavProIdentity.DeveloperId, DisplayName = "NavPro zone drawing")]
    public sealed class ZoneDrawPlugin : ToolPlugin
    {
        internal static Action<Point3D> Picked;
        internal static Action<int> KeyAction;
        internal static readonly List<Point3D> Points = new List<Point3D>();
        public override bool MouseDown(View view, KeyModifiers modifiers, ushort button, int x, int y, double timeOffset)
        {
            if (button != 1 || Picked == null) return false;
            var hit = view.PickItemFromPoint(x, y);
            if (hit != null) { Points.Add(hit.Point); Picked(hit.Point); view.RequestDelayedRedraw(ViewRedrawRequests.All); }
            return true;
        }
        public override void Render(View view, Autodesk.Navisworks.Api.Graphics graphics)
        {
            if (Picked == null) return;
            graphics.Color(new Autodesk.Navisworks.Api.Color(1, 0, 1), 1);
            graphics.LineWidth(3);
            for (int i = 1; i < Points.Count; i++) graphics.Line(Points[i - 1], Points[i]);
            if (Points.Count >= 3) graphics.Line(Points[Points.Count - 1], Points[0]);
            foreach (var point in Points) graphics.Point(point);
        }
        public override bool KeyDown(View view, KeyModifiers modifiers, ushort key, double timeOffset)
        {
            if (Picked == null || KeyAction == null || (key != 8 && key != 13 && key != 27)) return false;
            KeyAction(key); view.RequestDelayedRedraw(ViewRedrawRequests.All); return true;
        }
    }
}
