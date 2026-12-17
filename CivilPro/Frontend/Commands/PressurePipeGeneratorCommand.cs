using Autodesk.AutoCAD.Runtime;
using CivilPro.Services;
using CadApplication=Autodesk.AutoCAD.ApplicationServices.Application;
namespace CivilPro.Commands
{
    public sealed class PressurePipeGeneratorCommand
    {
        [CommandMethod("CIVILPRO_PRESSUREPIPEGENERATOR",CommandFlags.Modal)]
        public void Generate()
        {
            var document=CadApplication.DocumentManager.MdiActiveDocument;if(document==null)return;
            try
            {
                var service=new PressureGeneratorService();var catalog=service.Inspect(document);
                using(var dialog=new PressurePipeGeneratorDialog(service,document,catalog))CadApplication.ShowModalDialog(dialog);
            }
            catch(System.Exception ex){document.Editor.WriteMessage("\n[CivilPro] Pressure Pipe Generator: {0}\n",ex.Message);}
        }
    }
}
