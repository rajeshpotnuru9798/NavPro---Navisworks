using Autodesk.AutoCAD.DatabaseServices;
namespace CivilPro.Commands
{
    internal sealed class TinSurfaceOption { public ObjectId Id { get; set; } public string Name { get; set; } public override string ToString() { return Name; } }
}
