using Autodesk.AutoCAD.Runtime;
using CivilPro.Services;
using CadApplication = Autodesk.AutoCAD.ApplicationServices.Application;
namespace CivilPro.Commands
{
    public sealed class SplitPressureNetworksCommand
    {
        [CommandMethod("CIVILPRO_SPLITPRESSURENETWORKS",CommandFlags.Modal)]
        public void SplitPressureNetworks()
        {
            var document=CadApplication.DocumentManager.MdiActiveDocument; if(document==null) return;
            try
            {
                var service=new PressureNetworkSplitService(); var networks=service.Inspect(document);
                if(networks.Count==0) { document.Editor.WriteMessage("\n[CivilPro] No pressure networks found.\n"); return; }
                using(var dialog=new SplitPressureNetworksDialog(service,document,networks)) CadApplication.ShowModalDialog(dialog);
            }
            catch(System.Exception ex) { document.Editor.WriteMessage("\n[CivilPro] SplitPressureNetworks: {0}\n",ex.Message); }
        }
    }
}
