using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace NavPro.Backend.Core
{
    public sealed class NavRouteFile
    {
        public string Units { get; set; }
        public double Offset { get; set; }
        public double Speed { get; set; }
        public List<CoverPoint> Points { get; } = new List<CoverPoint>();
    }
    public static class NavRouteXml
    {
        private static double Number(string value)
        { if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) || double.IsNaN(number) || double.IsInfinity(number)) throw new InvalidDataException("Route contains an invalid numeric value."); return number; }
        private static string Text(double value) { if (double.IsNaN(value) || double.IsInfinity(value)) throw new InvalidDataException("Route values must be finite."); return value.ToString("R", CultureInfo.InvariantCulture); }
        public static void Write(string path, NavRouteFile data)
        {
            if (data == null || string.IsNullOrWhiteSpace(data.Units) || data.Points.Count < 2 || data.Points.Count > 100000 || data.Speed <= 0) throw new InvalidDataException("A route needs units, positive speed and 2–100,000 points.");
            var doc = new XDocument(new XElement("NavRoute", new XAttribute("version", "1"), new XAttribute("units", data.Units), new XAttribute("offset", Text(data.Offset)), new XAttribute("speed", Text(data.Speed)), data.Points.Select(p => new XElement("Point", new XAttribute("x", Text(p.X)), new XAttribute("y", Text(p.Y)), new XAttribute("z", Text(p.Z))))));
            doc.Save(path);
        }
        public static NavRouteFile Read(string path)
        {
            if (new FileInfo(path).Length > 20000000) throw new InvalidDataException("Route XML exceeds 20 MB.");
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 20000000 };
            XDocument doc; using (var reader = XmlReader.Create(path, settings)) doc = XDocument.Load(reader);
            var root = doc.Root; if (root == null || root.Name != "NavRoute" || (string)root.Attribute("version") != "1") throw new InvalidDataException("Not a supported NavRoute XML file.");
            var data = new NavRouteFile { Units = (string)root.Attribute("units"), Offset = Number((string)root.Attribute("offset")), Speed = Number((string)root.Attribute("speed")) };
            if (string.IsNullOrWhiteSpace(data.Units) || data.Speed <= 0) throw new InvalidDataException("Route units or speed are invalid.");
            foreach (var p in root.Elements()) { if (p.Name != "Point" || data.Points.Count >= 100000) throw new InvalidDataException("Route contains invalid elements or too many points."); data.Points.Add(new CoverPoint(Number((string)p.Attribute("x")), Number((string)p.Attribute("y")), Number((string)p.Attribute("z")))); }
            if (data.Points.Count < 2) throw new InvalidDataException("Route must contain at least two points.");
            return data;
        }
    }
}
