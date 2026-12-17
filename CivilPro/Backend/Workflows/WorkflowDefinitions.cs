using System;
using System.Collections.Generic;
namespace CivilPro.Workflows
{
 public static class WorkflowDefinitions
 {
  public static WorkflowDefinition Get(WorkflowKind kind)
  {
   var d=new WorkflowDefinition{Kind=kind,Title=Title(kind),Panel="Smart Tools",Command="CIVILPRO_"+kind.ToString().ToUpperInvariant(),CanApply=true};
   Action<string,string,double,double,double> number=(key,label,value,min,max)=>d.Fields.Add(new WorkflowField{Key=key,Label=label,Value=WorkflowMath.N(value),Type=WorkflowFieldType.Number,Minimum=min,Maximum=max});
   Action<string,string,string> text=(key,label,value)=>d.Fields.Add(new WorkflowField{Key=key,Label=label,Value=value,Type=WorkflowFieldType.Text});
   Action<string,string,bool> flag=(key,label,value)=>d.Fields.Add(new WorkflowField{Key=key,Label=label,Value=value.ToString(),Type=WorkflowFieldType.Boolean});
   switch(kind)
   {
    case WorkflowKind.XrefPathManager:
     d.Panel="Model Clean";d.CanPick=false;d.Help="Select top-level DWG XREFs. Search a chosen folder, preview unique matches, then repath selected records. No binding or source-file changes. Duplicate filenames are blocked.";d.Fields.Add(new WorkflowField{Key="Folder",Label="Search folder",Type=WorkflowFieldType.Folder});flag("Recursive","Search subfolders",false);flag("Relative","Store paths relative to the saved host DWG",true);break;
    case WorkflowKind.DrawingIssuePackageManager:
     d.Panel=null;d.Parent="Smart DWG Export";d.UsesSources=false;d.CanPick=false;d.Action="Create issue package";d.Help="Package existing DWG/PDF export outputs into a new issue folder and ZIP. Export drawings with Smart DWG Export first. Optional DWG XREF dependencies are collected; originals are never modified.";d.Fields.Add(new WorkflowField{Key="Files",Label="Exported DWG / PDF files",Type=WorkflowFieldType.Files});d.Fields.Add(new WorkflowField{Key="Folder",Label="Issue output parent folder",Type=WorkflowFieldType.Folder});text("Name","Issue name","CivilPro Issue");text("Revision","Revision","P01");flag("IncludeXrefs","Include resolved DWG XREF dependencies",true);break;
    case WorkflowKind.TrenchQuantityCalculator:
     d.Panel=null;d.Parent="Smart Quantity Takeoff";d.CanApply=false;d.Help="Select straight circular gravity/pressure pipes and a ground surface. Quantities are sampled centreline cross-sections, not a union of trench solids. Shared trenches, pits and crossfall are not included. Review project dimensions and units.";number("Allowance","Side working allowance (model units)",.3,0,100);number("Bedding","Bedding below pipe (model units)",.15,0,100);number("Surround","Surround above pipe crown (model units)",.3,0,100);number("SideSlope","Excavation side slope (H:V)",0,0,10);number("Spacing","Sampling interval (model units)",2,.01,1000);break;
    case WorkflowKind.CrossingAnnotationAssistant:
     d.Panel=null;d.Parent="Batch Annotation";d.Action="Create checked crossing notes";d.Help="Select straight gravity/pressure pipes. Preview plan crossings, crown/invert and vertical clearance, then create MText notes at checked crossings. These are AutoCAD notes, not dynamic Civil label styles.";number("TextHeight","Note height (model units)",.25,.001,100);number("OffsetX","Note X offset",1,-1000,1000);number("OffsetY","Note Y offset",1,-1000,1000);number("Clearance","Minimum vertical clearance (model units)",.3,0,100);break;
    case WorkflowKind.PressureFittingAuditor:
     d.Panel=null;d.Parent="Design Review Assistant";d.CanApply=false;d.CanPick=false;d.Help="Check selected pressure networks for open fitting/appurtenance ports, reciprocal connections, diameter and joint-direction/deflection issues. This is a read-only audit, not hydraulic certification.";break;
    case WorkflowKind.UtilityClearanceChecker:
     d.Panel=null;d.Parent="Design Review Assistant";d.CanApply=false;d.Help="Select straight gravity/pressure pipes. Checks vertical outside-to-outside clearance at XY crossings. This is crossing screening, not full 3D body clash detection or automatic resolution.";number("Clearance","Required vertical crossing clearance (model units)",.3,0,100);break;
    case WorkflowKind.PipeCoverManager:
     d.Panel=null;d.Parent="Design Review Assistant";d.CanApply=false;d.Help="Sample ground-to-pipe-crown cover on selected straight pipes. Reports deficient cover and a proposed lowering amount. It does not move pipes or certify cover between samples.";number("Cover","Required crown cover (model units)",.9,0,100);number("Spacing","Sampling interval (model units)",2,.01,1000);break;
    case WorkflowKind.BatchProfileBuilder:
     d.CanPick=false;d.Help="Select alignments, a surface, existing profile style and label set. Creates surface profiles under each alignment without replacing existing profiles. Full alignment range is used; failures abort the batch.";text("Prefix","Profile name prefix","EG - ");text("Suffix","Profile name suffix","");break;
    case WorkflowKind.PlanProfileSheetAssistant:
     d.CanPick=false;d.Help="Create overview layout sheets from existing profile views. Each sheet has north-up plan and profile viewports fitted to extents. This is not station-tiled native Plan Production. Plot settings are copied from the selected layout; use Smart DWG Export to publish.";text("Prefix","Layout name prefix","PP-");number("PaperWidth","Sheet width (paper-space units)",841,10,5000);number("PaperHeight","Sheet height (paper-space units)",594,10,5000);number("Margin","Sheet margin (paper-space units)",20,0,500);number("Padding","Viewport view padding factor",1.1,1.01,3);break;
    case WorkflowKind.EarthworkZoneQuantities:
     d.Help="Select closed straight-segment polyline zones and an existing TIN volume surface. Calculates native bounded cut/fill quantities. Zones are reported individually; overlapping zones must not be summed as a union.";d.CanApply=false;break;
    case WorkflowKind.SurfaceChangeComparator:
     d.Help="Select one closed straight-segment boundary and two TIN surfaces. Compare levels on a bounded grid. Missing samples are reported; results are sampled differences, not exact TIN-to-TIN volume calculations.";d.CanApply=false;number("Spacing","Grid spacing (model units)",5,.01,10000);number("Threshold","Change flag threshold (model units)",.05,0,1000);break;
    case WorkflowKind.SurfaceQualityChecker:
     d.CanPick=false;d.CanApply=false;d.Help="Review visible TIN triangles for long edges, steep slopes and near-zero XY area. Threshold flags are screening observations, not proof of corrupt geometry or a complete breakline/hole audit.";number("Edge","Maximum triangle edge (model units)",50,.001,100000);number("Slope","Maximum triangle slope (%)",100,0,100000);number("Area","Minimum triangle XY area (model units²)",.000001,.000001,1000);break;
    case WorkflowKind.SmartNetworkRenamer:
     d.Help="Rename named Civil 3D objects by type. Choose existing-name or assigned-style mode, find/replace, prefix and suffix; preview before applying checked names. Style definitions and geometry are retained. Reference/locked and API read-only names are blocked. Objects without a named Civil property are outside this scan.";d.Action="Rename checked objects";d.Fields.Add(Choice("NameSource","Name source",new[]{"Existing object name","Assigned style name"}));text("Find","Find text (literal)","");text("Replace","Replace with","");text("Prefix","Prefix","");text("Suffix","Suffix","");flag("MatchCase","Find text matches case",false);flag("NumberDuplicates","Auto-number duplicate names",true);break;
    case WorkflowKind.PipeLoweringDesigner:
     d.Action="Create lowering proposal polyline";d.Help="Select one straight pipe. Creates a separate 3D lowering proposal; the existing pipe is retained. Review the proposed route and use Pressure Pipe Generator if suitable. This tool does not replace a live network or automatically resolve clashes.";number("Fraction","Lowering centre fraction (0–1)",.5,.01,.99);number("Length","Lowered section horizontal length",5,.01,100000);number("Depth","Lowering depth",1,.001,10000);number("Angle","Transition angle from horizontal (°)",45,.1,89.9);break;
    case WorkflowKind.NetworkImportFromExcel:
     d.UsesSources=false;d.CanPick=false;d.Action="Create imported gravity network";d.Help="Import .xlsx centreline coordinates using the supplied template. Creates a NEW gravity network with one selected pipe size and structure size. Shared node IDs must have identical XYZ. No overwrite or automatic rules application.";d.Fields.Add(new WorkflowField{Key="Workbook",Label="Input .xlsx workbook",Type=WorkflowFieldType.File});text("Name","New network name","Imported Network");break;
    case WorkflowKind.BatchPartsSwapper:
     d.Help="Read available Pipe Networks or Pressure Pipe Networks from the drawing; choose a network and part type, then check parts to preview. Gravity uses a managed catalog swap. Pressure opens Civil 3D Swap Pressure Network Parts, where you choose the replacement. Native pressure edits use Civil 3D undo/cancellation; CivilPro cannot roll back or certify that separate command.";d.Action="Swap checked parts";break;
    case WorkflowKind.BatchPipeSlopeEditor:
     d.Help="Select straight gravity pipes. Slope is signed from pipe Start to End, not hydraulic flow direction. Hold one endpoint or apply a uniform Z shift. No rules are applied; unselected network pipes are protected.";d.Fields.Add(Choice("Mode","Elevation edit mode",new[]{"Hold start","Hold end","Shift Z"}));number("Slope","Signed Start→End slope (%)",-.5,-1000,1000);number("Shift","Uniform Z shift",0,-100000,100000);break;
    case WorkflowKind.DisconnectedNetworkFinder:
     d.Panel="QA Check";d.CanPick=false;d.CanApply=false;d.Help="Find open pipe ends, isolated gravity structures and open pressure ports in selected networks. Open ends can be intentional. Reports are read-only; use Zoom to review before deciding a repair.";break;
   }
   return d;
  }
  public static WorkflowField Choice(string key,string label,string[] names){var field=new WorkflowField{Key=key,Label=label,Type=WorkflowFieldType.Choice,Value=names[0]};foreach(string name in names)field.Choices.Add(new WorkflowChoice{Key=name,Name=name});return field;}
  public static string Title(WorkflowKind kind)
  {
   switch(kind){case WorkflowKind.SmartNetworkRenamer:return "Smart Renamer";case WorkflowKind.XrefPathManager:return "XREF Path Manager";case WorkflowKind.PlanProfileSheetAssistant:return "Plan/Profile Sheet Assistant";default:return System.Text.RegularExpressions.Regex.Replace(kind.ToString(),"([a-z])([A-Z])","$1 $2");}
  }
 }
}



