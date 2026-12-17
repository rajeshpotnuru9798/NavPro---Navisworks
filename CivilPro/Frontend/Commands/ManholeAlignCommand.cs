using Autodesk.AutoCAD.Runtime;
using CivilPro.ManholeAlign;
using CadApplication=Autodesk.AutoCAD.ApplicationServices.Application;
namespace CivilPro.Commands
{
    public sealed class ManholeAlignCommand
    {
        [CommandMethod("CIVILPRO_MANHOLEALIGN",CommandFlags.Modal)]
        public void AlignManholes()
        {
            var document=CadApplication.DocumentManager.MdiActiveDocument;if(document==null)return;
            try
            {
                var service=new ManholeAlignService(document);var catalog=service.Inspect();
                if(catalog.Surfaces.Count==0||catalog.Structures.Count==0){document.Editor.WriteMessage("\n[CivilPro] Manhole Align needs a terrain TIN/grid grading surface and Civil 3D gravity-network structures. Create the grading surface first if the grading model contains only feature lines.\n");return;}
                using(var dialog=new ManholeAlignDialog(service,catalog))
                {
                    CadApplication.ShowModalDialog(dialog);
                    if(dialog.Result!=null)document.Editor.WriteMessage("\n[CivilPro] Manhole Align: {0}\n{1}\n",dialog.Result.Summary,dialog.Result.DisplayWarning??"Review the native result before saving; no automatic save was requested.");
                }
            }
            catch(System.Exception ex){document.Editor.WriteMessage("\n[CivilPro] Manhole Align: {0}\n",ex.Message);}
        }
    }
}
