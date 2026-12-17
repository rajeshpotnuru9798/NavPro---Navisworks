using System.Linq;
using Autodesk.AutoCAD.Runtime;
using CivilPro.Services;
using CadApplication = Autodesk.AutoCAD.ApplicationServices.Application;
namespace CivilPro.Commands
{
    public sealed class MergeAlignmentsCommand
    {
        [CommandMethod("CIVILPRO_MERGEALIGNMENTS", CommandFlags.Modal)]
        public void MergeAlignments()
        {
            var document = CadApplication.DocumentManager.MdiActiveDocument;
            if (document == null) return;
            try
            {
                var service = new AlignmentMergeService(); var alignments = service.Inspect(document);
                if (alignments.Count(a => !a.ReadOnly && a.Entities > 0) < 2 || !alignments.Any(a => a.DestinationRestriction == null))
                { document.Editor.WriteMessage("\n[CivilPro] Choose at least two local nonempty alignments, including one independent siteless destination.\n"); return; }
                using (var dialog = new MergeAlignmentsDialog(service, document, alignments)) CadApplication.ShowModalDialog(dialog);
            }
            catch (System.Exception ex) { document.Editor.WriteMessage("\n[CivilPro] MergeAlignments: {0}\n", ex.Message); }
        }
    }
}
