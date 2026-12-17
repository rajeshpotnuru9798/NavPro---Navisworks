using System;
using System.IO;
using System.Reflection;
using Autodesk.AutoCAD.Runtime;
[assembly: CommandClass(typeof(PressureProbeBootstrap))]
public sealed class PressureProbeBootstrap
{
    [CommandMethod("CIVILPRO_RUNPRESSUREPROBE")]
    public void Run()
    {
        if (!string.Equals(System.Diagnostics.Process.GetCurrentProcess().ProcessName, "accoreconsole", StringComparison.OrdinalIgnoreCase)) return;
        AppDomain.CurrentDomain.AssemblyResolve += Resolve;
        try
        {
            var assembly = Assembly.LoadFrom("C:\\Users\\RAJESHP\\01_Software Development\\CivilPro\\Tools\\PressureMergeProbe\\bin\\Release\\net48\\CivilPro.PressureMergeProbe.dll");
            var type = assembly.GetType("PressureMergeProbe");
            type.GetMethod("Test").Invoke(Activator.CreateInstance(type), null);
        }
        catch (System.Exception ex) { File.AppendAllText("C:\\Users\\RAJESHP\\01_Software Development\\CivilPro\\Tools\\PressureMergeProbe\\bootstrap-error.txt", ex + Environment.NewLine); }
        finally { AppDomain.CurrentDomain.AssemblyResolve -= Resolve; }
    }
    private static Assembly Resolve(object sender, ResolveEventArgs args)
    {
        var name = new AssemblyName(args.Name).Name + ".dll";
        foreach (var folder in new[] { "C:\\Program Files\\Autodesk\\AutoCAD 2024", "C:\\Program Files\\Autodesk\\AutoCAD 2024\\C3D" })
        { var path = Path.Combine(folder, name); if (File.Exists(path)) return Assembly.LoadFrom(path); }
        return null;
    }
}
