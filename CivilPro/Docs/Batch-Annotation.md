# Batch Annotation — CivilPro 1.10.0 / Civil 3D 2024

## Automatic rearrangement — version 1.11.0

This section supersedes the original release's “no overlap correction” limitation and its blanket statement that existing labels are never modified. Existing label **positions** may now change, but only through checked **Rearrange existing** preview rows. Their source, style and layer are preserved; nothing is deleted. The drawing is not saved automatically.

Open **Overlap settings** before Preview. Automatic rearrangement and inclusion of eligible existing labels on checked source objects are enabled by default, as requested. Uncheck existing-label inclusion to move new labels only, or disable automatic rearrangement entirely. Minimum gap (default 0.5) and maximum movement radius (default 25) are editable native drawing-unit examples, not project standards. Only the chosen element category and terrain-label mode on checked source objects are candidates. Other annotations remain fixed. Existing-only rearrangement works even when duplicate skipping prevents creating a new label: check the ready rearrangement rows.

After creation, the same locked transaction performs a deterministic six-ring/eight-direction search, at most 48 native location trials per colliding label. New labels and eligible checked existing labels reserve their starting positions while being processed. Each candidate uses the label's actual refreshed native GeometricExtents and LabelLocation; stale/unchanged bounds do not certify a successful move. Failed searches restore the original label location/dragged state; if restoration cannot be verified, the whole transaction aborts. Pinned labels are never unpinned. The native style controls dragged text/leader appearance; the tool does not force leader styles or remove text overrides.

Collision checks use conservative axis-aligned WCS XY envelopes, including any leader/marker included by Civil's native extents. This can report an overlap even when glyphs do not overlap, and native extents may be unavailable until regeneration. No estimated text rectangles or private geometry APIs are substituted. The final pass re-reads bounds and writes per-row LayoutResult and a Scope/scan notes summary of moved, unresolved, not-checked and unreadable fixed annotations. “Clear” refers only to readable envelopes. It is **not** an overlap-free guarantee, geometry-clearance check, leader-crossing solver or viewport/paper-space layout. Label groups, COGO point labels, nested blocks, XREF annotation and separate viewport scales are not fully inspected. Fixed obstacles include direct model-space Civil LabelBase, DBText, MText, dimensions and MLeaders; source infrastructure geometry is not an obstacle.

Native label drag behavior, extents refresh, leaders and Undo remain untested inside Civil 3D. Acceptance must cover: densely overlapping labels of every supported category; existing-only rows; pinned/locked/reference exclusions; unselected annotations unchanged; gap/radius changes; long/rotated/dragged styles and leaders; unavailable/unchanged native bounds; unsuccessful restoration rollback; source/style/layer preservation; Undo; native display and plot checks at intended scales. Inspect unresolved/not-checked rows manually. Do not infer native success from pure rectangle tests or compilation.

Installed 2024 metadata confirms Label.LabelLocation, AllowsDragging, Pinned, Dragged and ResetLocation. The obsolete DraggedOffset setter is not used. Supporting Autodesk documentation: [LabelLocation and pinned-label restriction](https://help.autodesk.com/cloudhelp/2026/ENU/Civil3D-API/files/html/c21cf97b-aee1-0047-3399-b376796bfbfd.htm), [AllowsDragging](https://help.autodesk.com/cloudhelp/2026/ENU/Civil3D-API/files/html/85f2572f-3ced-0cec-177e-1d0d6214dcb4.htm). These newer pages provide semantics, not proof of binary compatibility.

Command: `CIVILPRO_BATCHANNOTATION`. Ribbon: **CivilPro → Smart Tools → Batch Annotation**. The tool is a modeless floating window, bound to its original drawing, with the shared **Pin window / Pinned — unpin** toggle. Pin controls Windows stay-on-top only; it does not pin Civil labels or convert existing modal tools into modeless tools. CivilPro-owned dialogs using DialogTheme receive the same optional toggle, initially unpinned; Autodesk/OS dialogs and NavPro are not modified.

## Categories and native label scope

| Element type | Created label / selection |
| --- | --- |
| Pipe Networks | Gravity pipe plan labels; select pipes listed by network. Structures are a separate type. |
| Pressure Pipe Networks | Pressure pipe plan labels; fittings/appurtenances are separate types. |
| Structures | Existing physical gravity structures, not null nodes. |
| Appurtenances | Native pressure appurtenance labels. |
| Fittings | Native pressure fitting labels. |
| Grading | General line/curve labels on explicitly selected feature lines, one per PI segment. User identifies grading-purpose lines; the tool does not infer grading membership or label grading faces. |
| Corridor | Spot elevation or slope labels on existing built corridor surfaces, listed with corridor/surface names. Does not create/rebuild surfaces, change code-set styles or label corridor points/links. |
| Surfaces | Spot elevation or slope labels on selected non-volume terrain surfaces. |

Only one selected type is processed per preview/batch. Repeat for another type. Referenced/subreferenced objects, locked source layers, null structures and volume surfaces are blocked. The Model tab must be active; labels are not created in profile/section/paper-space views. XREF contents and nested blocks are not traversed.

## Workflow

1. Open the tool with the drawing's Model tab active. Finish other drawing commands. Select the type, then check the desired named objects. Nothing is automatically selected. **Select eligible** and **Clear** are provided; blocked items cannot be checked. Refresh rescans inventory and invalidates the preview.
2. Select a compatible **existing label style** by name from this DWG, including child styles. Grading requires both General line and curve styles; spot elevations require a marker style. Native styles control content, components, precision, units, size and display behavior. The tool does not invent or certify a universal Civil standard, import styles, or edit the user's styles.
3. Choose an existing, local, unlocked, on/thawed output layer, or Current layer. The tool does not create layers. Style component layers may independently affect appearance.
4. Optional placement controls: pipe/segment relative ratio strictly between 0 and 1 (default midpoint), structure XY offsets, pressure fitting/appurtenance direction in degrees, terrain grid spacing and XY duplicate tolerance. Offsets/spacing/tolerance use native drawing units, not screen/paper millimetres. Disabled fields do not apply to the current type. Pressure part relative-position semantics are Autodesk's native behavior.
5. Terrain labels use a deterministic XY grid over the surface extents. Holes/outside-surface points are skipped, never extrapolated. Grid caps reject the preview rather than silently truncating. The total batch cap includes candidate/skipped rows; use larger spacing/fewer objects for a smaller batch. This is not automatic cartographic placement or collision avoidance.
6. Keep **Skip existing labels** enabled to avoid repeated labels at the same attachment/position. Existing labels of any style at that location are preserved, not replaced. Structures with any existing structure label are skipped. Pipe/feature-line ratios use 1e-6 tolerance; terrain duplicates match label mode and XY within the chosen drawing-unit tolerance. Spot and slope labels are distinct. Unchecking this option explicitly permits additional labels; it does not replace anything.
7. Click **Preview labels**. Inspect proposed source, position/ratio and status. Only ready rows may be checked. Numeric XY for pipe/feature-line preview rows is a source-extents locator, not the final text insertion point; native ratios/styles determine placement. Terrain XY and structure-offset locations are actual creation inputs. The drawing remains unchanged.
8. Check the review confirmation, then **Create checked labels** and confirm the count. Any type/style/object/settings change invalidates the plan. Before mutation the service rechecks identities, categories, geometry stamps, surface elevations, restrictions, output layer and duplicates. One lock/transaction covers the batch. Creation failures before commit abort all labels from that batch. Existing source geometry/settings and created label source/style/layer are verified before commit. No drawing save, rule execution, geometry repair, deletion or style replacement is requested.

Progress shows completed/total, elapsed and approximate remaining creation time when enough samples exist; estimates exclude final verification/commit. Native scans/creates are synchronous on Civil 3D's UI thread and can temporarily pause the UI. There is no invented internal native percentage, background database access or DoEvents pumping. Cancel/close before applying; mid-transaction cancellation is not exposed. A completion message says the drawing was modified but **not saved**. Review labels and native Undo on a DWG copy before production.

## Limits and verification

No automatic overlap correction, text override editing, dragged-label resetting, hydraulic/design certification, profile/section labeling, cross-DWG batching, grading-face labels, or corridor code-point/link labels. Standard selection follows Civil 3D's category-specific style model rather than prescribing a project standard. Curve feature-line geometry stays native; no tessellated replacement geometry is created. Feature-line PI segment indexing/native label attachment and style rendering need target-host acceptance.

`Tools/Inspect-BatchAnnotationApi.ps1` inspects installed public 2024 signatures (AeccDbMgd/AeccPressurePipesMgd 13.6.2123.0) without native host startup. Production uses direct public methods, not private reflection. Pure planner/offscreen UI checks link the actual models/dialog/theme; compilation checks the native adapter. They do not establish native label creation, rollback, profile fidelity, graphics, Undo, or desktop responsiveness. **Not tested inside Civil 3D.**

Build with Visual Studio 2022 or `dotnet build CivilPro.sln -c Release` / Debug. Run `Tests/BatchAnnotation/CivilPro.BatchAnnotation.Tests.csproj`, existing UiPreview and AnnotationAssist fixtures. `Tools/Build-CivilProPackage.ps1` builds/tests and generates `CivilPro.bundle.zip`; `Tools/Verify-CivilProRegistration.ps1` checks manifest and DLL registrations/resources. Autodesk DLLs are referenced Copy Local=false, not redistributed.

Verification on 2026-10-27: Release/Debug compilation against installed 2024 references succeeded with zero warnings/errors; 385 planner/UI assertions (including minimum-size control fit across all eight categories) passed. The existing UiPreview/ribbon suite passed with eleven Infra Tools entries and shared pin/unpin checks. Existing CTB, Manhole Align, Network Insights and Annotation Assist tests run as package gates; 31 export checks also passed. Sixteen compiled/manifest commands and the embedded icon were verified. These are managed/offscreen/metadata checks, not native label or Undo tests. This task prepares a package; it does not install it.

Native acceptance on DWG copies:

- Check the new icon/menu command and shared pin/unpin across existing tools; verify keyboard focus, DPI, long style names and original modal workflows.
- Test every category with a known compatible style; test no styles/no objects, referenced/locked parts, null structures, stale/erased sources and drawing switching/active commands.
- Test pipe/feature-line ratios, closed/open curved feature lines and PI segment coverage, structure offsets, pressure fitting/appurtenance direction, corridor built surfaces, surface holes and volume exclusion.
- Compare terrain grid/cap behavior, spot marker styles and slopes. Inspect native label FeatureId/style/layer and display values manually; do not equate object extents with final text placement.
- Repeat an identical batch: duplicates must skip while retaining original labels. Change ratio/style/mode and inspect the documented duplicate policy. Test Skip existing off deliberately.
- Edit source geometry/levels/label inventory/layers after preview: apply must reject stale plans. Test a native create failure mid-batch and verify no partial committed labels; verify Undo and unsaved state. Source geometry must remain unchanged.

Primary Autodesk references (semantics; installed 2024 metadata/compilation establish compatibility):

- [Surface label styles](https://help.autodesk.com/cloudhelp/2026/ENU/Civil3D-UserGuide/files/GUID-3E99A0F7-BDB6-4253-9900-7FB748F8C2C5.htm).
- [Feature-line labels and General style use](https://help.autodesk.com/cloudhelp/2022/ENU/Civil3D-BestPractices/files/GUID-55BC0F64-0EBA-455F-9306-A66C161BC3A0.htm).
- [GeneralSegmentLabel.Create and segment-relative ratios](https://help.autodesk.com/cloudhelp/2020/ENU/Civil3D-API/files/html/0aa89818-efea-dd90-3ae0-75a991d64800.htm).
- [Spot elevation creation with marker style](https://help.autodesk.com/cloudhelp/2022/ENU/Civil3D-API/files/html/df9bc7a8-a852-5e9f-3629-af0c1e8b00ce.htm).
- [Pressure appurtenance label creation](https://help.autodesk.com/cloudhelp/2022/ENU/Civil3D-API/files/html/144e0c6f-0be0-0626-7af5-953b64e9250b.htm).
