using System;
using System.Collections.Generic;
using System.Linq;

namespace NavPro.Backend.Core
{
    /// <summary>A named plan polygon extruded between two elevations in document units.</summary>
    public sealed class DefinedZone
    {
        public string Name { get; set; }
        public int ColorRgb { get; set; }
        public double MinimumZ { get; set; }
        public double MaximumZ { get; set; }
        public List<ZoneGeometry.Point> Vertices { get; set; } = new List<ZoneGeometry.Point>();

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(Name) || Name.Trim().Length > 100 || Name.Any(char.IsControl))
                throw new ArgumentException("Enter a zone name of 1–100 printable characters.");
            if (double.IsNaN(MinimumZ) || double.IsInfinity(MinimumZ) || double.IsNaN(MaximumZ) || double.IsInfinity(MaximumZ) || MinimumZ >= MaximumZ)
                throw new ArgumentException("Minimum elevation must be less than maximum elevation.");
            ZoneGeometry.Validate(Vertices);
        }

        public bool Contains(double x, double y, double z) =>
            !double.IsNaN(z) && !double.IsInfinity(z) && z >= MinimumZ && z <= MaximumZ && ZoneGeometry.Contains(Vertices, x, y);

        public static List<string> Match(IEnumerable<DefinedZone> zones, double x, double y, double z) =>
            zones.Where(zone => zone.Contains(x, y, z)).Select(zone => zone.Name).ToList();
    }
}
