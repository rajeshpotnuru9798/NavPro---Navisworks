using Autodesk.AutoCAD.DatabaseServices;
namespace CivilPro.Models
{
    public sealed class XrefCandidate
    {
        public ObjectId BlockTableRecordId { get; set; }
        public string Name { get; set; }
        public string Path { get; set; }
        public string Type { get; set; }
        public string Status { get; set; }
        public bool IsNested { get; set; }
        public override string ToString() { return string.Format("{0} | {1} | {2} | {3}", Name, Type, Status, Path); }
    }
}
