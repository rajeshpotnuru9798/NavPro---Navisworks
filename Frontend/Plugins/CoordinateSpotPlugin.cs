using System;
using Autodesk.Navisworks.Api;
using Autodesk.Navisworks.Api.Plugins;
using NavPro.Classes;

namespace NavPro.Frontend.Plugins
{
    [Plugin("CoordinateSpotPick", NavProIdentity.DeveloperId, DisplayName = "Coordinate spot picking")]
    public sealed class CoordinateSpotPlugin : ToolPlugin
    {
        internal static Action<Point3D> Picked;
        public override bool MouseDown(View view, KeyModifiers modifiers, ushort button, int x, int y, double timeOffset)
        {
            if (button != 1 || Picked == null) return false;
            var hit = view.PickItemFromPoint(x, y);
            if (hit != null) { Picked(hit.Point); view.RequestDelayedRedraw(ViewRedrawRequests.All); }
            return true;
        }
    }
}
