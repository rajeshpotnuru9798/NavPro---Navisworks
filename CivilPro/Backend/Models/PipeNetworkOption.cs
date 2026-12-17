using Autodesk.AutoCAD.DatabaseServices;
namespace CivilPro.Models
{
    public sealed class PipeNetworkOption
    {
        public ObjectId Id { get; set; }
        public string Name { get; set; }
        public int Pipes { get; set; }
        public int Structures { get; set; }
        public bool ReadOnly { get; set; }
        public override string ToString() => Name + " — " + Pipes + " pipes, " + Structures + " structures" + (ReadOnly ? " [reference / read-only]" : "");
    }
}
