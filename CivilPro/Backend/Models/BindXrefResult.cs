using System;
namespace CivilPro.Models
{
    public sealed class BindXrefResult
    {
        public string SelectedFile { get; set; }
        public int XrefsProcessed { get; set; }
        public int NestedReferencesProcessed { get; set; }
        public int SuccessfulBindings { get; set; }
        public int SkippedOrFailed { get; set; }
        public TimeSpan Elapsed { get; set; }
        public bool DrawingModified { get; set; }
        public bool Cancelled { get; set; }
        public int LayersProcessed { get; set; }
        public int LayerVisibilityChanges { get; set; }
        public XrefLayerMode LayerMode { get; set; }
    }
}
