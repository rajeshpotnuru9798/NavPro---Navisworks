using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;

namespace CivilPro.ManholeAlign
{
    public sealed class ManholeSurfaceOption
    {
        public ObjectId Id; public string Name;
        public override string ToString()=>Name;
    }
    public sealed class ManholeOption
    {
        public ObjectId Id; public string Name,Network,Family; public string Restriction;
        public override string ToString()=>Name+" — "+Network+" / "+Family+(string.IsNullOrEmpty(Restriction)?"":" ["+Restriction+"]");
    }
    public sealed class ManholeCatalog
    {
        public List<ManholeSurfaceOption> Surfaces=new List<ManholeSurfaceOption>();
        public List<ManholeOption> Structures=new List<ManholeOption>();
    }
    public sealed class ManholeSnapshot
    {
        public ObjectId Id; public string Name,Network,Restriction;
        public double X,Y,Rim,Sump,MinimumRim; public bool AutomaticRim,SumpByDepth;
    }
    public sealed class ManholeProposal
    {
        public bool Selected { get; set; }
        public ManholeSnapshot Snapshot { get; }
        public string Number=>Snapshot.Name;
        public string Network=>Snapshot.Network;
        public double CurrentRim=>Snapshot.Rim;
        public double? GradingLevel { get; }
        public double? ProposedRim=>GradingLevel;
        public double? Difference=>GradingLevel-Snapshot.Rim;
        public string Status { get; }
        public bool CanChange=>Status=="Raise"||Status=="Lower";
        public string Controls=>!CanChange?"Unchanged":(Snapshot.AutomaticRim?"Auto rim ON → OFF; ":"Manual rim; ")+(Snapshot.SumpByDepth?"sump ByDepth → ByElevation":"sump ByElevation retained");
        public ManholeProposal(ManholeSnapshot snapshot,double? grading,string status){Snapshot=snapshot;GradingLevel=grading;Status=status;Selected=CanChange;}
    }
    public sealed class ManholePreview
    {
        public ObjectId SurfaceId;public string SurfaceName;public double Tolerance;
        public List<ManholeProposal> Rows=new List<ManholeProposal>();
        public string Summary=>"Checked "+Rows.Count+" | Raise "+Rows.Count(r=>r.Status=="Raise")+" | Lower "+Rows.Count(r=>r.Status=="Lower")+" | Within tolerance "+Rows.Count(r=>r.Status=="Within tolerance")+" | Skipped/blocked "+Rows.Count(r=>!r.CanChange&&r.Status!="Within tolerance");
    }
    public sealed class ManholeAlignResult
    {
        public int Changed,Skipped;public TimeSpan Elapsed;public string DisplayWarning;
        public string Summary=>"Changed "+Changed+" | Skipped/not checked "+Skipped+" | Elapsed "+Elapsed.ToString(@"hh\:mm\:ss")+" | Drawing modified: "+(Changed>0?"Yes (not saved)":"No");
    }
    public interface IManholeAlignService
    {
        ManholeCatalog Inspect();
        ManholePreview Preview(ObjectId surface,IList<ObjectId> structures,double tolerance,Action<string,int,int,TimeSpan> progress);
        ManholeAlignResult Apply(ManholePreview preview,bool acceptManualControls,Action<string,int,int,TimeSpan> progress);
        void ReviewInDrawing(ManholePreview preview,double textHeight,IntPtr dialogHandle);
    }
}
