using Autodesk.AutoCAD.Runtime;
namespace CivilPro.Commands
{
    // Compatibility only. New ribbon buttons and documentation use CIVILPRO_.
    public sealed class LegacyCommandAliases
    {
        [CommandMethod("MYTOOLS_BINDXREF",CommandFlags.Modal)] public void Bind()=>new BindXrefCommand().BindXref();
        [CommandMethod("MYTOOLS_SOLIDEXPORT",CommandFlags.Modal)] public void Solid()=>new SolidExportCommand().SolidExport();
        [CommandMethod("MYTOOLS_DWGPDFEXPORT",CommandFlags.Session)] public void Export()=>new DwgPdfExportCommand().ExportDrawings();
        [CommandMethod("MYTOOLS_EXPORTQUEUE",CommandFlags.Session)] public void Queue()=>new DwgPdfExportCommand().ExportQueueAndPreflight();
        [CommandMethod("MYTOOLS_CONTACTINFO",CommandFlags.Session)] public void Contact()=>new ContactInfoCommand().ShowContactInfo();
        [CommandMethod("MYTOOLS_MERGEPIPENETWORKS",CommandFlags.Modal)] public void Pipes()=>new MergePipeNetworksCommand().MergeNetworks();
        [CommandMethod("MYTOOLS_MERGEPRESSURENETWORKS",CommandFlags.Session)] public void Pressure()=>new MergePressureNetworksCommand().ShowMerger();
        [CommandMethod("MYTOOLS_MERGEALIGNMENTS",CommandFlags.Modal)] public void Alignments()=>new MergeAlignmentsCommand().MergeAlignments();
        [CommandMethod("MYTOOLS_SPLITPRESSURENETWORKS",CommandFlags.Modal)] public void Split()=>new SplitPressureNetworksCommand().SplitPressureNetworks();
        [CommandMethod("MYTOOLS_CONNECTSTRUCTURE",CommandFlags.Modal)] public void Connect()=>new ConnectStructureCommand().ConnectStructure();
        [CommandMethod("MYTOOLS_CTBCREATOR",CommandFlags.Modal)] public void Ctb()=>new CtbCreatorCommand().CreateCtb();
        [CommandMethod("MYTOOLS_MANHOLEALIGN",CommandFlags.Modal)] public void Manholes()=>new ManholeAlignCommand().AlignManholes();
        [CommandMethod("MYTOOLS_DESIGNREVIEW",CommandFlags.Modal)] public void Review()=>new DesignReviewAssistantCommand().Review();
        [CommandMethod("MYTOOLS_QUANTITYTAKEOFF",CommandFlags.Modal)] public void Quantities()=>new SmartQuantityTakeoffCommand().Takeoff();
        [CommandMethod("MYTOOLS_ANNOTATIONASSIST",CommandFlags.Modal)] public void Styles()=>new AnnotationAssistCommand().Open();
        [CommandMethod("MYTOOLS_BATCHANNOTATION",CommandFlags.Modal)] public void Batch()=>new BatchAnnotationCommand().Open();
    }
}
