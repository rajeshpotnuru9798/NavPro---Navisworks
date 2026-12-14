using System;
using System.Globalization;

namespace NavPro.Backend.Core
{
    /// <summary>Constructs a finite axis-aligned clipping box in document units.</summary>
    public static class ClashSectionGeometry
    {
        public static string BoxJson(double minX, double minY, double minZ, double maxX, double maxY, double maxZ, double side, double slab)
        {
            var values = new[] { minX, minY, minZ, maxX, maxY, maxZ, side, slab };
            foreach (double value in values)
                if (double.IsNaN(value) || double.IsInfinity(value)) throw new InvalidOperationException("Section bounds and buffers must be finite.");
            if (side < 0 || slab < 0 || minX > maxX || minY > maxY || minZ > maxZ) throw new InvalidOperationException("Invalid section bounds or negative buffer.");
            double[] bounds = { minX - side, minY - side, minZ - slab, maxX + side, maxY + side, maxZ + slab };
            foreach (double value in bounds)
                if (double.IsNaN(value) || double.IsInfinity(value)) throw new InvalidOperationException("Buffered section bounds are too large.");
            if (bounds[0] >= bounds[3] || bounds[1] >= bounds[4] || bounds[2] >= bounds[5]) throw new InvalidOperationException("Section box must have positive size in every direction. Increase the buffers.");
            string[] n = Array.ConvertAll(bounds, value => value.ToString("R", CultureInfo.InvariantCulture));
            return "{\"Type\":\"ClipPlaneSet\",\"Version\":1,\"OrientedBox\":{\"Type\":\"OrientedBox3D\",\"Version\":1,\"Box\":[[" + n[0] + "," + n[1] + "," + n[2] + "],[" + n[3] + "," + n[4] + "," + n[5] + "]],\"Rotation\":[0,0,0]},\"Enabled\":true}";
        }
    }
}
