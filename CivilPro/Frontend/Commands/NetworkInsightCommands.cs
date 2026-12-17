using Autodesk.AutoCAD.Runtime;
using CivilPro.NetworkInsights;
using CadApplication=Autodesk.AutoCAD.ApplicationServices.Application;

namespace CivilPro.Commands
{
    public sealed class DesignReviewAssistantCommand
    {
        [CommandMethod("CIVILPRO_DESIGNREVIEW",CommandFlags.Modal)]
        public void Review()=>NetworkInsightLauncher.Open(true);
    }
    public sealed class SmartQuantityTakeoffCommand
    {
        [CommandMethod("CIVILPRO_QUANTITYTAKEOFF",CommandFlags.Modal)]
        public void Takeoff()=>NetworkInsightLauncher.Open(false);
    }
    internal static class NetworkInsightLauncher
    {
        public static void Open(bool review)
        {
            var document=CadApplication.DocumentManager.MdiActiveDocument;if(document==null)return;
            try
            {
                var reader=new NetworkInsightReader(document);var catalog=reader.Inspect();
                if(catalog.Networks.Count==0){document.Editor.WriteMessage("\n[CivilPro] No Civil 3D gravity or pressure networks are available in this drawing.\n");return;}
                using(var dialog=new NetworkInsightDialog(reader,catalog,review))
                {
                    if(review)WorkflowLauncher.Attach(dialog,document,()=>!dialog.WorkflowBusy,CivilPro.Workflows.WorkflowKind.PressureFittingAuditor,CivilPro.Workflows.WorkflowKind.UtilityClearanceChecker,CivilPro.Workflows.WorkflowKind.PipeCoverManager);
                    else WorkflowLauncher.Attach(dialog,document,()=>!dialog.WorkflowBusy,CivilPro.Workflows.WorkflowKind.TrenchQuantityCalculator);
                    CadApplication.ShowModalDialog(dialog);
                }
            }
            catch(System.Exception ex){document.Editor.WriteMessage("\n[CivilPro] Network tool: {0}\n",ex.Message);}
        }
    }
}

