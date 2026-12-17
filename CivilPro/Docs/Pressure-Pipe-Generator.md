# CivilPro 2.7.0 — Pressure Pipe Generator

Civil 3D 2024, C#, .NET Framework 4.8. Launch **CivilPro → Network Tools → Pressure Pipe Generator**, or `CIVILPRO_PRESSUREPIPEGENERATOR`.

## Workflow

1. Choose Polyline, Feature line or Alignment, then Select objects. Select one or more local model-space objects of that type. Cancel retains the previous selection. A mismatched selection is identified during review.
2. Choose an existing local part-based pressure network, or Create new pressure network and enter a unique name. A new network uses Civil 3D's drawing defaults; it does not replace existing styles or objects. An existing network keeps its parts list. Networks containing path-based pipe runs and reference networks are excluded.
3. Choose an available pressure parts list and pipe size/material. The list must already contain the required catalog parts. If empty, configure the Civil 3D pressure catalog and add pipe sizes and elbows to a drawing parts list in Toolspace first. The generator never downloads or alters catalogs.
4. Choose the required elbow. This release uses one selected elbow size/angle per batch. For mixed bend angles, select appropriate source batches; a mismatched angle is rejected rather than substituted.
5. Enter Maximum Deflection in degrees (0–15° tool limit; default 3° is an example, not a design standard). This is a maximum direct-joint angular change, not a setting that changes the catalog's allowable deflection. Larger turns require the selected elbow. Catalog connection values, angular units, diameter and joint types must also be compatible. A zero setting requires an elbow at every non-tangent turn.
6. For alignments, enter the explicit centreline Z in drawing units. Alignments have horizontal geometry, not an inherent design elevation. This version does not choose/follow a profile or surface automatically.
7. Review / Preview. Inspect each source's pipe, arc, proposed bend and validation counts. Correct or reselect blocked objects. Any settings change requires another preview. Catalog body/socket geometry is available only when a part is instantiated; native bend fit and connection verification therefore take place inside the rollback transaction, before commit.
8. Generate network and confirm. The batch is committed only after its connections and geometry pass verification. Inspect the result and run Civil 3D Design Check before saving the DWG yourself.

## Additional generation options

- **Vertical offset Z** adds a signed offset in drawing units to every polyline/feature-line Z, or to the explicit alignment centreline elevation. It is not depth of cover and does not sample ground.
- **Reverse route direction** reverses pipe start/end ordering while preserving the path, elevations and circular curvature. Duplicate protection still recognizes reversed geometry.
- **New parts output layer** uses the network defaults, or a chosen visible, unlocked local layer. Only new parts are assigned; network defaults and existing entities are retained.
- **Select created parts on completion** makes the new pipes/fittings easier to inspect. Selection is a best-effort display action after commit; a display failure does not undo a successfully committed network.

## Geometry and behavior

- Output is **connected part-based pressure routes**, not path-based `PressurePipeRun` objects. Source geometry is retained. Separate selections remain separate routes; no cross-source joining, automatic tees, caps or tie-ins to existing parts are attempted.
- Open WCS lightweight polylines preserve straight segments, circular bulges and their level. Open simple 3D polylines preserve straight 3D segments and vertex elevations. Legacy 2D fitted polylines are not accepted.
- Feature lines preserve straight 3D PI/elevation segments. Simple constant-elevation circular feature-line segments are supported when no intermediate elevation points complicate curve indexing. Curves with changing Z or curved feature lines with intermediate elevation points are blocked instead of approximated.
- Alignment lines/arcs are generated at the entered constant Z. Spirals, compound alignment entities and disconnected geometry are blocked. No vertical design profile is followed.
- Circular arcs are subdivided **exactly** into arcs of at most 90°, not tessellated into chords. Helical paths and vertical profile curves are unsupported.
- Selected elbows are oriented in the 3D turn plane using their actual port axes. Their sockets trim the adjacent straight pipe legs; the bend replaces the sharp corner locally. Both legs must be long enough. Bend angles must match the selected catalog elbow within a small numeric tolerance. A bend adjacent to a curved pipe is blocked because straight tangent trimming would change the circular path.
- Small turns may use a direct joint within the entered and readable catalog deflection limits. Unknown angular units or incompatible catalog ports block the batch. Native API acceptance is not a full standards/pressure/hydraulic design certification; minimum flexible radius and all project rules still require Design Check and engineering review.
- Closed routes, zero-length segments, U-turns and gaps are rejected. The batch is limited to 200 selected objects and 2,000 pipe segments.
- Exact duplicate segments are checked within the selection and destination. Network-local generator metadata prevents repeating the same source geometry while its generated parts remain. This is not a complete spatial overlap/intersection detector. Removing every generated child allows regeneration; partially removed routes must be reviewed manually.
- Existing parts, sources and named objects are retained. The destination network's internal generator tracking data is added/updated in the same transaction. No automatic file save occurs.

## Progress, cancellation and failures

Progress counts pipe creation, bend placement and joint connection work units, with elapsed time and approximate remaining time after completed work is available. Individual native calls and final commit are indeterminate; they may pause UI updates. All Autodesk calls stay on the host thread with a document lock and a single transaction. The tool does not pump DoEvents or run Autodesk database calls on worker threads. Cancellation is safe during source selection and before generation; mid-call cancellation is disabled. Failures are reported in the dialog and command line and abort the uncommitted batch. Native rollback still needs in-product verification.

## Test checklist — use a drawing copy

1. Verify the seventh Network Tools menu item, 32-unit icon, purple theme and Pin toggle. Ensure the existing six commands remain in order.
2. Configure a valid pressure parts list. Generate a long two-leg 90° polyline with a matching pipe/elbow size. Check pipe count, elbow orientation, port connectivity, dimensions, elevation and Undo.
3. Generate a simple 3D feature line with a horizontal/vertical direction change and the matching elbow. Confirm all Z values and socket trim lengths.
4. Generate a line/arc alignment at a nonzero entered Z. Confirm plan curvature and constant centreline elevation.
5. Compare a small direction change at two Maximum Deflection values. One should permit a direct joint and the lower value should require a matching elbow. Catalog limits may prohibit either configuration.
6. Try a wrong diameter, wrong elbow angle, short leg, locked layer, undefined INSUNITS, missing catalog, closed route, spiral and unsupported elevation curve. Confirm actionable messages and no retained generated batch.
7. Cancel selection, cancel confirmation, regenerate identical geometry into the same destination, erase all generated children then regenerate, and test a deliberately failed connection. Confirm source/existing objects remain intact and rollback/Undo are correct.

## API verification and limitations

Public signatures were inspected from installed Civil 3D 2024 `AeccPressurePipesMgd`/`AeccDbMgd` 13.6.2123.0 and compiled against those assemblies. The tool uses `PressurePartList.GetAvailablePartLists/GetParts/GetPart`, `PressurePipeNetwork.Create/AddLinePipe/AddCurvePipe/AddFitting`, `PipeCurveGeometry` and public connection methods. No private API reflection, native command automation or Autodesk DLL redistribution is used in production. Reflection was used only to inspect SDK metadata.

The official 2024 user guide describes part-based creation and the need for Design Check: https://help.autodesk.com/cloudhelp/2024/ENG/Civil3D-UserGuide/files/GUID-42801758-733F-493E-95C3-5FD022E99F51.htm

Some 2024 API web pages were unavailable. Supporting official API descriptions from other releases are cross-checked against installed 2024 signatures, not treated as proof of compatibility: fitting connection behavior https://help.autodesk.com/cloudhelp/2026/ENU/Civil3D-API/files/html/10610e4b-647a-cb23-e6d8-c7c826317441.htm ; ordered alignment geometry https://help.autodesk.com/cloudhelp/2022/ENU/Civil3D-API/files/html/aa008e88-010a-0e24-8862-8e39117f8203.htm .

Release builds, detached planner tests, UI fixtures and registration checks do **not** establish native Civil 3D creation, catalog fit, transaction rollback or Undo behavior. Those require the checklist above. This testing bundle targets **Civil 3D 2024 only**; 2025/2026 binaries are not included or certified.

SDK access note: the installed catalog IsPartAvailable member is inaccessible to C# despite appearing in public member inspection. The tool does not invoke it or bypass access restrictions. Parts-list IsValid/type checks precede creation; missing physical catalogs and socket compatibility can still fail native instantiation, causing transaction abort.


## Surface-Based Pressure Routing (2.8)
See [Workflow guide](Workflow-Tools-2.8.md) for the sampled/chorded surface route, actual outside diameter input, crown cover checks and native testing limitations.

