using Autodesk.AutoCAD.Runtime;
using CivilPro.PlotStyles;
using CadApplication = Autodesk.AutoCAD.ApplicationServices.Application;

namespace CivilPro.Commands
{
    public sealed class CtbCreatorCommand
    {
        [CommandMethod("CIVILPRO_CTBCREATOR",CommandFlags.Modal)]
        public void CreateCtb()
        {
            var document=CadApplication.DocumentManager.MdiActiveDocument;
            if(document==null) { CadApplication.ShowAlertDialog("CTB Creator needs an open drawing."); return; }
            try
            {
                document.Editor.WriteMessage("\n[CivilPro] CTB Creator: inspecting layer settings (read-only).\n");
                var catalog=LayerPlotInspectionService.Inspect(document);
                using(var dialog=new CtbCreatorDialog(catalog,()=>
                {
                    if(CadApplication.DocumentManager.MdiActiveDocument!=document) throw new System.InvalidOperationException("The active drawing changed. Close and reopen CTB Creator.");
                    return LayerPlotInspectionService.Inspect(document);
                }))
                {
                    CadApplication.ShowModalDialog(dialog);
                    if(!string.IsNullOrEmpty(dialog.CreatedPath)) document.Editor.WriteMessage("\n[CivilPro] CTB created: {0}\n255 ACI entries; previewed standard written and checksums verified. Drawing/layers/layouts unchanged. Native editor/plot acceptance requires review.\n",dialog.CreatedPath);
                }
            }
            catch(System.Exception ex) { document.Editor.WriteMessage("\n[CivilPro] CTB Creator failed: {0}\n",ex.Message); }
        }
    }
}
