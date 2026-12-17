using System;
using System.IO;
using System.Reflection;
using Assembly = System.Reflection.Assembly;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.Civil.ApplicationServices;
using Autodesk.Civil.DatabaseServices;
using Application = Autodesk.AutoCAD.ApplicationServices.Core.Application;
[assembly: CommandClass(typeof(PressureSplitProbe))]
[assembly: ExtensionApplication(typeof(PressureSplitProbe))]
// Isolated READ-ONLY inventory. No production commands, native modifications,
// saves, profile/run reconstruction or private API calls.
public sealed class PressureSplitProbe : IExtensionApplication
{
    private static string LogPath => Path.Combine(Path.GetDirectoryName(typeof(PressureSplitProbe).Assembly.Location), "inventory.txt");
    private static void Log(string message) { File.AppendAllText(LogPath, message + Environment.NewLine); }
    public void Initialize() { AppDomain.CurrentDomain.AssemblyResolve += Resolve; Log("Diagnostic assembly loaded in " + System.Diagnostics.Process.GetCurrentProcess().ProcessName); }
    public void Terminate() { AppDomain.CurrentDomain.AssemblyResolve -= Resolve; }
    private static Assembly Resolve(object sender, ResolveEventArgs args)
    {
        var name = new AssemblyName(args.Name).Name + ".dll";
        foreach (var folder in new[] { @"C:\Program Files\Autodesk\AutoCAD 2024", @"C:\Program Files\Autodesk\AutoCAD 2024\C3D" })
        { var path = Path.Combine(folder, name); if (File.Exists(path)) return Assembly.LoadFrom(path); }
        return null;
    }
    [CommandMethod("CIVILPRO_INSPECTPRESSURESPLIT")]
    public void Inspect()
    {
        try
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) { Log("No active document"); return; }
            Log("Drawing: " + doc.Database.Filename);
            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                var civil = CivilDocument.GetCivilDocument(doc.Database);
                var ids = CivilDocumentPressurePipesExtension.GetPressurePipeNetworkIds(civil);
                Log("Pressure networks: " + ids.Count);
                foreach (ObjectId id in ids)
                {
                    var network = (PressurePipeNetwork)tr.GetObject(id, OpenMode.ForRead);
                    Log(network.Name + " | handle=" + id.Handle + " | reference=" + network.IsReferenceObject + " | pipes=" + network.GetPipeIds().Count + " | fittings=" + network.GetFittingIds().Count + " | appurtenances=" + network.GetAppurtenanceIds().Count + " | hasRuns=" + network.HasPipeRun + " | runs=" + network.PipeRuns.Count);
                    foreach (PressurePipeRun run in network.PipeRuns)
                        Log("  RUN " + run.Name + " | parts=" + run.GetPartIds().Count + " | alignment=" + run.AlignmentId + " | profile=" + run.ProfileId);
                }
                // Read-only: deliberately no Commit and no save.
            }
            Log("Read-only inventory completed");
        }
        catch (System.Exception ex) { Log("Inventory failed: " + ex); }
    }
    [CommandMethod("CIVILPRO_INSPECTPRESSUREFILE")]
    public void InspectFile()
    {
        try
        {
            var path = Environment.GetEnvironmentVariable("CIVILPRO_DIAGNOSTIC_DWG");
            if (string.IsNullOrEmpty(path)) throw new InvalidOperationException("No diagnostic copy path supplied.");
            Log("Read-only side database: " + path);
            using (var database = new Database(false, true))
            {
                database.ReadDwgFile(path, FileShare.Read, true, "");
                database.CloseInput(true);
                using (var tr = database.TransactionManager.StartTransaction())
                {
                    var ids = CivilDocumentPressurePipesExtension.GetPressurePipeNetworkIds(CivilDocument.GetCivilDocument(database));
                    Log("Pressure networks: " + ids.Count);
                    foreach (ObjectId id in ids)
                    {
                        var network = (PressurePipeNetwork)tr.GetObject(id, OpenMode.ForRead);
                        Log(network.Name + " | pipes=" + network.GetPipeIds().Count + " | fittings=" + network.GetFittingIds().Count + " | appurtenances=" + network.GetAppurtenanceIds().Count + " | hasRuns=" + network.HasPipeRun + " | runs=" + network.PipeRuns.Count + " | reference=" + network.IsReferenceObject);
                        foreach (PressurePipeRun run in network.PipeRuns) Log("  RUN " + run.Name + " | parts=" + run.GetPartIds().Count + " | alignment=" + run.AlignmentId + " | profile=" + run.ProfileId);
                    }
                }
            }
            Log("Side-database inventory completed; no saves or modifications");
        }
        catch (System.Exception ex) { Log("Side-database inventory failed: " + ex); }
    }
}
