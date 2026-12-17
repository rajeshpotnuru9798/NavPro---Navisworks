using System;
using System.IO;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using Autodesk.Civil.DatabaseServices;
using Application = Autodesk.AutoCAD.ApplicationServices.Core.Application;

public sealed class PressureMergeProbe
{
    private static readonly string LogPath = Path.Combine(Path.GetDirectoryName(typeof(PressureMergeProbe).Assembly.Location), "probe-result.txt");
    private static void Log(string message) { File.AppendAllText(LogPath, message + Environment.NewLine); Application.DocumentManager.MdiActiveDocument.Editor.WriteMessage("\nPROBE: " + message + "\n"); }
    [CommandMethod("CIVILPRO_PRESSUREMERGEPROBE")]
    public void Test()
    {
        if (!string.Equals(System.Diagnostics.Process.GetCurrentProcess().ProcessName, "accoreconsole", StringComparison.OrdinalIgnoreCase)) return;
        var doc = Application.DocumentManager.MdiActiveDocument;
        object previous = Application.GetSystemVariable("CMDDIA");
        try
        {
            Log("Host version: " + Application.GetSystemVariable("ACADVER"));
            SystemObjects.DynamicLinker.LoadModule("C:\\Program Files\\Autodesk\\AutoCAD 2024\\C3D\\AeccPressureNetworkCmd.crx", false, true);
            ObjectId source, target;
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                source = PressurePipeNetwork.Create(doc.Database, "CIVILPRO_PROBE_SOURCE");
                target = PressurePipeNetwork.Create(doc.Database, "CIVILPRO_PROBE_TARGET");
                tr.Commit();
            }
            Log("Created two empty networks in the isolated console drawing.");
            Application.SetSystemVariable("CMDDIA", 0);
            doc.Editor.Command("_.MergePressureNetworks", "CIVILPRO_PROBE_SOURCE", "CIVILPRO_PROBE_TARGET");
            Log("Command returned. Source erased: " + source.IsErased + "; target erased: " + target.IsErased);
        }
        catch (System.Exception ex) { Log("Probe failed: " + ex.ToString()); }
        finally { Application.SetSystemVariable("CMDDIA", previous); }
    }
}
