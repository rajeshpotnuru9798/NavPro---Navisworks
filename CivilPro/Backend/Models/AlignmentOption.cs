using Autodesk.AutoCAD.DatabaseServices;
namespace CivilPro.Models
{
    public sealed class AlignmentOption
    {
        public ObjectId Id { get; set; }
        public string Name { get; set; }
        public int Entities { get; set; }
        public double Length { get; set; }
        public bool ReadOnly { get; set; }
        public string DestinationRestriction { get; set; }
        public override string ToString() => Name + " — " + Entities + " entities, length " + Length.ToString("0.###") + (ReadOnly ? " [reference / read-only]" : "");
    }
}
