using Autodesk.AutoCAD.DatabaseServices;
namespace CivilPro.Models
{
    public enum PressureSplitOutput { SeparateNetworks, PipeRuns }
    public enum PressureSplitBalance { PipeCount, Length, Manual }
    public sealed class PressureSplitOptions
    {
        public ObjectId NetworkId;
        public string RunName;
        public int Count = 2;
        public PressureSplitOutput Output;
        public PressureSplitBalance Balance;
        public string ManualBreaks;
    }
    public sealed class PressureRunOption
    {
        public string Name;
        public double Length;
        public int Pipes;
        public override string ToString() => Name + " — " + Pipes + " pipes, path length " + Length.ToString("0.###");
    }
}
