using Autodesk.AutoCAD.DatabaseServices;
namespace CivilPro.Models
{
    public sealed class PressureNetworkOption
    {
        public ObjectId Id { get; set; }
        public string Name { get; set; }
        public int Pipes { get; set; }
        public int Fittings { get; set; }
        public int Appurtenances { get; set; }
        public bool HasPipeRuns { get; set; }
        public bool ReadOnly { get; set; }
        public int PartCount => Pipes + Fittings + Appurtenances;
        public override string ToString() => Name + " — " + Pipes + " pipes, " + Fittings + " fittings, " + Appurtenances + " appurtenances" + (HasPipeRuns ? " [pipe runs]" : "") + (ReadOnly ? " [read-only reference]" : "");
    }
}
