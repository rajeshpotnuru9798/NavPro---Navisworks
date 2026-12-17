# NWC Export — CivilPro 2.8.2

Open **CivilPro > Model Export > NWC Export**, or run `CIVILPRO_NWCEXPORT`.

1. Check the required types in **Available element types**. Counts reflect eligible top-level model-space objects, not the number of parts inside blocks.
2. Click **Pick in drawing** and select objects, or explicitly choose **Select all matching**. The list shows retained handles, categories, runtime types and layers. Unchecking a type removes its selected objects; rechecking it does not automatically select objects again. Cancelled drawing selection retains the previous selection.
3. Set the output file name and click **Export NWC**.
4. Select a destination folder. Existing files are never overwritten. Cancel leaves the drawing and output unchanged.
5. A progress window shows the current stage and elapsed time. Native conversion has no reliable internal percentage or remaining-time estimate. CivilPro does not offer unsafe interruption during native conversion.
6. Inspect the output in Navisworks, including units, object counts, geometry, visibility and coordinates.

## Prerequisite

Install/enable the Autodesk Navisworks NWC Export Utility matching **Civil 3D 2024**. It is installed separately from CivilPro and is not redistributed with the package. The 2024 exporter files were found locally during development; this does not establish native loading or successful conversion. If conversion creates no output, inspect Civil 3D command history and confirm that Autodesk `NWCOUT` works on a separate test drawing.

Autodesk documents NWC export through [the AutoCAD ARX exporter](https://help.autodesk.com/cloudhelp/2024/ENU/Navisworks/files/GUID-69551221-375A-4D35-9D82-D6368FE285AF.htm). Exporter options control converted geometry and visibility; see [DWG exporter options](https://help.autodesk.com/cloudhelp/2023/ENU/Navisworks/files/GUID-D4E98784-B3AF-4DF6-A3F3-2C23550143C8.htm). CivilPro does not change those global options. For example, text, lines, points, off/frozen layers and XREF geometry may be omitted by the current exporter settings.

## Selection scope and source protection

NWCOUT exports a drawing. CivilPro uses supported AutoCAD cloning APIs to create a temporary drawing from the explicit selection, verifies that its model space contains exactly the mapped selected objects, and runs native NWCOUT in that temporary document. If Civil 3D dependencies add extra model-space entities or an element cannot be copied, the operation stops with a diagnostic rather than exporting a broader model. Some native Civil objects may therefore require a different selection or manual Autodesk export. No custom NWC encoder, private exporter API, geometry explosion, source save or source-visibility change is used.

Blocks and selected XREF insertions are atomic: their contents export together. Nested subentities are not individually selected. Selected XREF paths must resolve; relative XREFs require a saved source drawing. Referenced DWGs are not modified. Proxy entities and paper-space objects are excluded. Native exporter settings and object support still determine which selected items produce geometry; a non-empty output file alone does not prove every selected object converted.

The original drawing units are copied to the temporary drawing, with no deliberate coordinate translation. For undefined units, review the exporter's Default Decimal Units and confirm scale in Navisworks. The cloned objects receive new handles; this selection-only export is **not a stable source-handle mapping** for SwitchBack or Revizto. Preserve a separate source ID property if your coordination workflow requires mapping.

## Files, cancellation and errors

The exporter writes to a unique pending NWC in the selected folder. After native completion and a non-empty-file check, CivilPro publishes the final name without overwriting. On failure, it attempts to remove only its own pending file and temporary working folder. It closes its temporary document without saving changes and restores the original active drawing. If closing fails, the command line identifies the retained working folder; close that temporary drawing without saving. Drawing selection/folder cancellation is supported before conversion. Repainting may pause while synchronous Autodesk work runs. Existing NWC output and original DWG files are retained.

## Verification status and acceptance checklist

Release compilation and detached policy/UI/icon tests verify registration, category filtering, no-overwrite and exact model-space scope policies, dialog layout and button behavior. They do not execute native object cloning, NWCOUT, temporary-document lifecycle or conversion accuracy.

Test on copies in Civil 3D 2024:

- Pick one of two solids; confirm the NWC contains only the selected solid at correct coordinates/scale.
- Select two element types, then uncheck one; confirm its rows and geometry are excluded.
- Test a surface, pipe/structure, pressure part and block separately; inspect skipped/unsupported geometry and dependency rejection.
- Export a selected resolved XREF insertion; verify nested geometry and that original XREF files are unchanged.
- Cancel selection/folder, use an existing filename, and simulate an unavailable exporter; check actionable errors, original active document, FILEDIA/CMDDIA restoration and no unintended output.
- Confirm no changes are saved to the source, temporary documents close, and a second run is possible after success/failure.

