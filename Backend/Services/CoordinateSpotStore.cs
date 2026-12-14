using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Autodesk.Navisworks.Api;

namespace NavPro.Backend.Services
{
    public sealed class CoordinateSpot { public string Name { get; set; } public double X { get; set; } public double Y { get; set; } public double Z { get; set; } public int ColorRgb { get; set; } }
    public sealed class CoordinateSpots { public string Units { get; set; } public List<CoordinateSpot> Items { get; set; } = new List<CoordinateSpot>(); }
    public static class CoordinateSpotStore
    {
        private static string Key(Document doc)
        {
            if (string.IsNullOrWhiteSpace(doc.FileName)) throw new InvalidOperationException("Save the model before adding coordinate references.");
            using (var sha = SHA256.Create()) return "spots-" + BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(Path.GetFullPath(doc.FileName).ToUpperInvariant()))).Replace("-", "");
        }
        public static CoordinateSpots Read(Document doc)
        {
            var data = ReviewPreferences.Read<CoordinateSpots>(Key(doc));
            if (data.Items == null || (data.Items.Count > 0 && data.Units != doc.Units.ToString())) throw new InvalidDataException("Coordinate data is invalid or its units differ from this model.");
            var used = new HashSet<int>(); bool changed = false;
            foreach (var point in data.Items)
            {
                if (point == null) throw new InvalidDataException("Coordinate data contains an invalid point.");
                if (point.ColorRgb <= 0 || point.ColorRgb > 0xffffff || !used.Add(point.ColorRgb))
                {
                    point.ColorRgb = NextColor(used); used.Add(point.ColorRgb); changed = true;
                }
            }
            if (changed) Save(doc, data);
            return data;
        }
        public static int NextColor(IEnumerable<int> existing)
        {
            var used = new HashSet<int>(existing);
            int[] palette = { 0xFF3030, 0x00D05A, 0x008CFF, 0xFFB000, 0xE000E0, 0x00D4E0, 0xFF6D00, 0xA4EE00, 0xFF4081, 0x945DFF, 0x00BFA5, 0xFFEA00 };
            foreach (int color in palette) if (!used.Contains(color)) return color;
            for (int i = 1; i < 0xffffff; i++) { int color = (int)(((long)i * 982451653L) & 0xffffff); if (color != 0 && !used.Contains(color)) return color; }
            throw new InvalidOperationException("No distinct coordinate colors remain.");
        }
        public static void Save(Document doc, CoordinateSpots data) { data.Units = doc.Units.ToString(); ReviewPreferences.Write(Key(doc), data); }
    }
}
