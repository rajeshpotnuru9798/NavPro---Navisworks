# CivilPro 2.8 — workflow testing guide

Publisher attribution: Rajesh Potnuru - Jacobs. Target: Civil 3D 2024, .NET Framework 4.8, Windows x64.

This is an internal testing release. Compilation, detached UI tests and pure calculation/file tests do not establish native Civil 3D integration. Test on disposable drawing copies. No automatic drawing save is performed by the model editing workflows.

## Where to find the additions

| Location | Tool | Implemented scope |
|---|---|---|
| Model Clean | XREF Path Manager | Preview and update selected top-level DWG XREF paths. Search by filename; ambiguous matches require resolution. Relative paths require a saved drawing and matching drive/share. Does not reload, bind or modify external drawings. |
| Smart DWG Export tab | Drawing Issue Package Manager | Collect already-exported DWG/PDF files and optional DWG XREF dependencies into a new folder and ZIP. Rewrites paths in staged DWG copies only. It does not itself run export; use the parent export workflow first. Fonts, plot styles, raster images and underlays are not collected. |
| Smart Quantity Takeoff tab | Trench Quantity Calculator | Sampled single-pipe excavation, bedding, surround, displacement and backfill estimates for straight circular pipes. No shared-trench union or terrain crossfall integration. Review all project dimensions and units. |
| Batch Annotation tab | Crossing Annotation Assistant | Preview straight-pipe XY crossings and create tagged MText crossing notes on a selected layer. These are static notes, not dynamic Civil 3D label styles. |
| Design Review Assistant tab | Pressure Fitting Auditor | Review open ports and connection reciprocity, diameter and deflection checks where exposed. Unsupported or unavailable information is reported; this is not a complete rules engine. |
| Design Review Assistant tab | Utility Clearance Checker | Straight-pipe XY intersection and vertical outer-envelope clearance screening. Not a full 3D clash detection engine. |
| Design Review Assistant tab | Pipe Cover Manager | Sample surface elevations, report cover and proposed lowering. Does not change pipe elevations. |
| Pressure Pipe Generator tab | Surface-Based Pressure Routing | Explicit sampled/chorded pressure route using ground surface, crown cover, actual pipe outside diameter, interval and curve tolerance. Retains source geometry. |
| Smart Tools drop-down | Batch Profile Builder | Create full-length surface profiles for selected alignments using selected surface, layer, style and label set. Existing names are skipped. |
| Smart Tools drop-down | Plan/Profile Sheet Assistant | Create overview layouts containing fitted plan and profile viewports for existing profile views. Not native Plan Production station-based sheet tiling. |
| Smart Tools drop-down | Earthwork Zone Quantities | Query existing TIN volume surfaces inside closed straight-edged 2D boundaries. Reports native cut/fill and the configured volume-surface factors; does not create volume surfaces. |
| Smart Tools drop-down | Surface Change Comparator | Bounded grid sampling between two surfaces; reports elevation differences and missing coverage. Not an exact volume computation. |
| Smart Tools drop-down | Surface Quality Checker | Review visible TIN triangles for selected long-edge, steepness and near-zero plan-area conditions. Does not certify topology, boundaries or holes. |
| Smart Tools drop-down | Smart Network Renamer | Preview collision-safe network-container names using prefix, sequence and suffix. Does not rename every network part. |
| Smart Tools drop-down | Pipe Lowering Designer | Create a separate six-vertex 3D polyline lowering proposal. Keeps the source pipe unchanged; not a live-network clash resolver. |
| Smart Tools drop-down | Network Import from Excel | Import a validated XLSX node/pipe graph into a new gravity network using selected catalog sizes and centerline XYZ coordinates. External IDs are retained in descriptions. |
| Smart Tools drop-down | Batch Parts Swapper | Swap gravity pipe or gravity structure catalog parts with preview and post-change checks. Pressure part swapping is unavailable through the verified public 2024 API. |
| Smart Tools drop-down | Batch Pipe Slope Editor | Edit selected straight gravity pipe slopes or shift Z with endpoint/connection verification. Other network parts are checked for unintended changes. |
| QA Check | Disconnected Network Finder | Review gravity missing connections/isolated structures and pressure open ports. Reports potential issues without automatic repair. |

## Common workflow

1. Open a disposable test drawing in Civil 3D 2024. Confirm the CivilPro ribbon appears after restart.
2. Open the tool or its parent tab. Select source objects; use drawing pick where available. Hidden filtered selections remain checked until cleared.
3. Review drawing units, required catalog parts, surface coverage and editable project inputs. Example limits are not design standards.
4. Choose Preview. Inspect every result, skipped item and scope note. Zoom to supported result locations.
5. For editing tools, check the desired Ready rows and confirm the reviewed changes before Apply. Changed settings or drawing state require a fresh preview.
6. Review completion/errors and the drawing. Export an XLSX review workbook if useful. Save the drawing manually only after accepting the result.

The new dialogs use the shared purple CivilPro theme and a floating Pin toggle. Native API processing remains on the host UI thread. Percentage/ETA relate to completed work units; synchronous native calls have no reliable internal progress or safe mid-call cancellation. Estimates are approximate. Large operations can pause repainting while a native call runs.

## Surface routing precautions

Enter the actual selected pipe outside diameter in drawing units. Generated pipe diameters are checked against this entry. The route is sampled and curves are replaced with explicit chords within the requested tolerance; this is not exact preservation of a curved source. Positive additional Z offset is rejected in cover mode. Crown cover is checked at endpoints and quarter points of created pipes. Local surface changes between samples and fitting-body clearance are not continuously guaranteed. Inspect the generated route and fittings in profile and 3D.

## Import workbook

Use the tool's XLSX template. Required headers: PipeName, StartNode, EndNode, StartX, StartY, StartZ, EndX, EndY, EndZ. Coordinates are pipe centerlines in drawing units. Formula cells, duplicate pipes, inconsistent shared-node positions, invalid numbers and zero-length edges are rejected. A single chosen pipe size and structure size apply to the import. Native part naming follows the drawing templates; source identifiers are stored in descriptions.

## Native acceptance checklist

- Confirm the 15-item Smart Tools menu, existing 7-item Network Tools menu, QA Check and XREF Path Manager; check icons after restart.
- Preview empty selections, invalid inputs, stale references and incompatible catalogs; verify actionable messages and no changes.
- For each editing tool, test a small valid case, rejected input, changed drawing after preview, and undo on a copy. Compare unselected entities and named objects.
- Verify profile styles, sheet page setup/viewports, cut/fill sign convention, units and sampled coverage against native Civil 3D results.
- Test import connectivity after all parts are created, and slopes/part swaps at shared structures.
- Test issue packaging with nested resolved DWG XREFs, duplicate filenames and missing dependencies; confirm original files and timestamps remain unchanged.
- Test surface routing separately for polyline, feature line and alignment; inspect bends, connection topology and sampled cover.
- This release has not been exercised inside Civil 3D by the automated build checks. Civil 3D 2025/2026 native binaries are not certified by this 2024 build.

## Sharing and rollback

Share CivilPro-2.8.0-Testing.zip, not the source directory or a stale MSI. Extract locally, follow START HERE.txt and the included installation helper, and restart Civil 3D. Respect your organization's software approval policy. Publisher metadata does not constitute an Authenticode certificate. Keep only one active CivilPro bundle. Installation retains the previous bundle outside Autodesk's scanned plug-in folders for rollback.

