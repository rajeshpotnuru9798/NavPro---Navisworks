using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Autodesk.Navisworks.Api;
using NavPro.Backend.Core;

namespace NavPro.Backend.Services
{
    public sealed class ZoneStore
    {
        public string Units { get; set; }
        public int PaletteVersion { get; set; }
        public List<DefinedZone> Zones { get; set; } = new List<DefinedZone>();
        public List<DefinedZone> DeletedZones { get; set; } = new List<DefinedZone>();
    }
    public static class ZoneRepository
    {
        private static string Key(Document document)
        {
            if (document == null || string.IsNullOrWhiteSpace(document.FileName))
                throw new InvalidOperationException("Save the active NWF before defining zones.");
            using (var sha = SHA256.Create())
                return "zones-" + BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(Path.GetFullPath(document.FileName).ToUpperInvariant()))).Replace("-", "");
        }
        public static ZoneStore Read(Document document)
        {
            var store = ReviewPreferences.Read<ZoneStore>(Key(document));
            if (store.Zones == null) throw new InvalidDataException("Invalid zone data.");
            if (store.Zones.Count > 0 && store.Units != document.Units.ToString())
                throw new InvalidOperationException("The saved zone units differ from this document. Restore the original units before using zones.");
            foreach (var zone in store.Zones) { if (zone == null) throw new InvalidDataException("Invalid zone data."); zone.Validate(); }
            if (store.Zones.GroupBy(z => z.Name.Trim(), StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
                throw new InvalidDataException("Zone names must be unique.");
            if (store.PaletteVersion < 1 && store.Zones.Count > 0)
            {
                for (int i = 0; i < store.Zones.Count; i++) store.Zones[i].ColorRgb = ColorFor(i + 1);
                store.PaletteVersion = 1;
                ReviewPreferences.Write(Key(document), store);
            }
            var used = new HashSet<int>();
            foreach (var zone in store.Zones)
            {
                if (zone.ColorRgb <= 0 || zone.ColorRgb > 0xffffff || !used.Add(zone.ColorRgb))
                {
                    int candidate = 0;
                    do { candidate++; zone.ColorRgb = ColorFor(candidate); } while (!used.Add(zone.ColorRgb));
                }
            }
            return store;
        }
        private static int ColorFor(int index)
        {
            // Saturated, visually separated first choices, then deterministic distinct RGB values.
            int[] palette = { 0xFF3030, 0x00C851, 0x007BFF, 0xFFB000, 0xD500F9, 0x00BCD4, 0xFF6D00, 0x76FF03, 0xFF4081, 0x7C4DFF, 0x00BFA5, 0xFFEA00 };
            if (index <= palette.Length) return palette[index - 1];
            if (index > 160 * 160 * 160) throw new InvalidOperationException("Too many zones.");
            int n = (int)(((long)index * 982451653L) % (160 * 160 * 160));
            return ((96 + n % 160) << 16) | ((96 + (n / 160) % 160) << 8) | (96 + (n / 25600) % 160);
        }
        public static void Add(Document document, DefinedZone zone)
        {
            zone.Validate();
            var store = Read(document);
            if (store.Zones.Any(z => string.Equals(z.Name.Trim(), zone.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("A zone with that name already exists.");
            zone.Name = zone.Name.Trim();
            var used = new HashSet<int>(store.Zones.Select(z => z.ColorRgb));
            int index = 1; while (used.Contains(ColorFor(index))) index++;
            zone.ColorRgb = ColorFor(index);
            store.Units = document.Units.ToString(); store.PaletteVersion = 1; store.Zones.Add(zone);
            ReviewPreferences.Write(Key(document), store);
        }
        public static void Delete(Document document, string name)
        {
            var store = Read(document);
            var zone = store.Zones.SingleOrDefault(z => string.Equals(z.Name, name, StringComparison.Ordinal));
            if (zone == null) throw new InvalidOperationException("The selected zone no longer exists. Refresh the list.");
            if (store.DeletedZones == null) store.DeletedZones = new List<DefinedZone>();
            store.DeletedZones.Add(zone);
            store.Zones.Remove(zone);
            ReviewPreferences.Write(Key(document), store);
        }
        public static void RestoreLast(Document document)
        {
            var store = Read(document);
            if (store.DeletedZones == null || store.DeletedZones.Count == 0) throw new InvalidOperationException("No deleted zone is available to restore.");
            var zone = store.DeletedZones[store.DeletedZones.Count - 1]; zone.Validate();
            if (store.Zones.Any(z => string.Equals(z.Name, zone.Name, StringComparison.OrdinalIgnoreCase) || z.ColorRgb == zone.ColorRgb))
                throw new InvalidOperationException("A current zone uses the deleted zone's name or color. Change it before restoring.");
            store.DeletedZones.RemoveAt(store.DeletedZones.Count - 1); store.Zones.Add(zone);
            ReviewPreferences.Write(Key(document), store);
        }
        public static void Export(Document document, string path)
        {
            var store = Read(document);
            var export = new ZoneStore { Units = document.Units.ToString(), PaletteVersion = 1, Zones = store.Zones };
            System.IO.File.WriteAllText(path, new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = 8000000 }.Serialize(export));
        }
        public static int Import(Document document, string path)
        {
            if (new FileInfo(path).Length > 8000000) throw new InvalidDataException("Zone file exceeds 8 MB.");
            var incoming = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = 8000000 }.Deserialize<ZoneStore>(File.ReadAllText(path));
            if (incoming == null || incoming.Zones == null || incoming.Units != document.Units.ToString())
                throw new InvalidDataException("Invalid zone file or units do not match the active document.");
            var store = Read(document);
            foreach (var zone in incoming.Zones)
            {
                if (zone == null) throw new InvalidDataException("Invalid zone.");
                zone.Validate();
                if (store.Zones.Any(z => string.Equals(z.Name.Trim(), zone.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException("Duplicate zone name: " + zone.Name);
                if (zone.ColorRgb <= 0 || zone.ColorRgb > 0xffffff || store.Zones.Any(z => z.ColorRgb == zone.ColorRgb))
                    throw new InvalidDataException("Zone colors must be unique and valid.");
                store.Zones.Add(zone);
            }
            store.Units = document.Units.ToString(); store.PaletteVersion = 1; ReviewPreferences.Write(Key(document), store);
            return incoming.Zones.Count;
        }
        public static void Update(Document document, DefinedZone expected, DefinedZone replacement)
        {
            if (expected == null || replacement == null) throw new ArgumentNullException();
            replacement.Validate();
            var store = Read(document);
            var old = store.Zones.SingleOrDefault(z => string.Equals(z.Name, expected.Name, StringComparison.Ordinal));
            var serializer = new System.Web.Script.Serialization.JavaScriptSerializer();
            if (old == null || serializer.Serialize(old) != serializer.Serialize(expected))
                throw new InvalidOperationException("The zone changed since selection. Refresh and try again.");
            if (store.Zones.Any(z => z != old && string.Equals(z.Name.Trim(), replacement.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("A zone with that name already exists.");
            if (replacement.ColorRgb <= 0 || replacement.ColorRgb > 0xffffff || store.Zones.Any(z => z != old && z.ColorRgb == replacement.ColorRgb))
                throw new InvalidOperationException("Choose a unique zone color.");
            replacement.Name = replacement.Name.Trim();
            store.Zones[store.Zones.IndexOf(old)] = replacement;
            ReviewPreferences.Write(Key(document), store);
        }
    }
}
