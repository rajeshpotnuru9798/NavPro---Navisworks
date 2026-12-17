using Autodesk.AutoCAD.Runtime;
using CivilPro.Services;
using CadApplication = Autodesk.AutoCAD.ApplicationServices.Application;
namespace CivilPro.Commands
{
    public sealed class ConnectStructureCommand
    {
        [CommandMethod("CIVILPRO_CONNECTSTRUCTURE",CommandFlags.Modal)]
        public void ConnectStructure()
        {
            var document=CadApplication.DocumentManager.MdiActiveDocument;if(document==null)return;
            try
            {
                var service=new StructureConnectionService();var catalog=service.Inspect(document);
                if(catalog.Networks.Count==0||catalog.Structures.Count==0){document.Editor.WriteMessage("\n[CivilPro] ConnectStructure needs an existing gravity-network structure and a gravity or pressure pipe network. No structures are created automatically.\n");return;}
                using(var dialog=new ConnectStructureDialog(service,document,catalog))CadApplication.ShowModalDialog(dialog);
            }
            catch(System.Exception ex){document.Editor.WriteMessage("\n[CivilPro] ConnectStructure: {0}\n",ex.Message);}
        }
    }
}
