using System.Linq;
using Autodesk.AutoCAD.Runtime;
using CivilPro.Services;
using CadApplication = Autodesk.AutoCAD.ApplicationServices.Application;
namespace CivilPro.Commands
{
    public sealed class MergePressureNetworksCommand
    {
        private static MergePressureNetworksDialog dialog;
        [CommandMethod("CIVILPRO_MERGEPRESSURENETWORKS", CommandFlags.Session)]
        public void ShowMerger()
        {
            var document = CadApplication.DocumentManager.MdiActiveDocument; if (document == null) return;
            if (dialog != null && !dialog.IsDisposed) { dialog.Activate(); return; }
            PressureNetworkMergeService service = null;
            try
            {
                service = new PressureNetworkMergeService(document); var networks = service.Inspect();
                if (networks.Count(n => !n.ReadOnly) < 2) { document.Editor.WriteMessage("\n[CivilPro] At least two editable pressure networks are required.\n"); service.Dispose(); return; }
                dialog = new MergePressureNetworksDialog(service, networks);
                dialog.FormClosed += (_, __) => dialog = null;
                CadApplication.ShowModelessDialog(dialog);
            }
            catch (System.Exception ex) { service?.Dispose(); dialog = null; document.Editor.WriteMessage("\n[CivilPro] MergePressureNetworks: {0}\n", ex.Message); }
        }
    }
}
