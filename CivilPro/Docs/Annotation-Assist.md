# Annotation Assist — CivilPro 1.9.1 / Civil 3D 2024

Run `CIVILPRO_ANNOTATIONASSIST`, or select **CivilPro → Smart Tools → Annotation Assist**.

## Workflow

1. Open the tool in the drawing to inspect. The initial scan is read-only.
2. Use Category and Find style to locate a style. The dashboard shows direct assignment counts and blocked counts, including styles with zero assignments in the scanned scope.
3. Select the source style, choose a replacement from the same category, and click Add mapping. Repeat for other source styles. Review/remove mappings on Style mappings.
4. Save/load XML presets to reuse category and style-name mappings in another drawing. All names must resolve uniquely in that drawing. A preset does not import styles or define an approved standard.
5. Click Preview changes. The tool scans again and lists each affected handle, assignment slot, type, status, layer and old/new style. Blocked rows cannot be checked; uncheck ready rows to exclude them. Scroll horizontally for long names.
6. Click Apply checked changes and confirm the displayed count. All checked rows are revalidated before mutation; style changes and verification run in one database transaction. A failure before commit aborts the batch. Source-to-target mappings are simultaneous, not cascading.
7. Close the dialog and inspect the result in Civil 3D before saving. The tool never saves the drawing. Use normal host Undo as appropriate, after verifying its behavior on a drawing copy.

Find / zoom usage selects matching entities in the **current model/paper space only**, preserves the view direction, and fits available extents. Switch layouts to inspect usage elsewhere. Closing the dialog makes the selected objects easier to inspect.

## Supported scope

- Direct entities in local model and paper-space block records; nested block definitions and XREF contents are excluded.
- Object styles: surfaces, alignments, profiles/profile views, sections/section views, gravity pipes/structures and COGO points.
- Single-label assignments whose current style belongs to the enumerated categories: general notes, general line/curve, surface elevation/slope/contour styles, gravity pipe plan/profile and crossing styles, structure styles, alignment station-offset/line/curve/spiral styles, profile-view station-elevation/depth styles and point labels.
- GeneralSegmentLabel line and curve style slots are separate rows. COGO point object and label styles are separate rows.
- Child label styles are included recursively. Duplicate names within a category are rejected as ambiguous for mappings/presets.

This is an assignment inventory, not a complete Civil dependency graph: zero assignments does **not** mean a style is safe to purge. Styles used by defaults, groups, bands or excluded objects may still be in use. No styles are deleted, renamed, imported or edited.

## Guards and limits

Locked layers, Civil references/subreferences, project/locked points and points with group style overrides are blocked. Missing/unreadable entities and unsupported categories are reported in scan notes; they are not silently treated as editable. Label groups and their subentities, surface contour groups, pressure-specific style catalogs, tables, bands, command defaults and nested objects are outside this release.

The tool does not implement text-override clearing, automatic label placement/overlap correction, company standards certification, or multi-DWG processing. It issues no label-reset or reposition API calls. Changing a style can change native appearance and how components display; review text, dragged labels, leaders, point-group behavior and plotted results in the host.

Native synchronous scans/style setters have no internal percentage or safe interruption. No event pumping or background Autodesk API calls are used. A large drawing can temporarily pause the dialog. Preview edits invalidate application; Apply checks identity, category, source assignment, layer and restrictions again. Verification checks the before/after supported assignments, including unaffected companion slots, and rejects new inspection failures before commit.

## Verification and native acceptance

Built against installed AutoCAD/Civil 3D 2024 references with Copy Local=false. `Tests/AnnotationAssist` links the production planner, dialog and shared theme into a test-owned offscreen harness. It checks planner restrictions, stale previews, ambiguity, UI invalidation/keyboard controls and embedded icon loading/rendering. These are managed tests, not Civil integration tests.

Before production use, test a DWG copy in Civil 3D 2024: several supported categories; child styles; simultaneous A→B and B→C mappings; both slots of general segment labels; COGO overrides; locked layers/references; single/multiple layouts; checked-row exclusions; native setter rejection/rollback; post-apply labels and geometry; Undo; and re-opening the tool after changes. Original production drawings should remain unsaved during acceptance testing.

API context: Autodesk [LabelGroup reference](https://help.autodesk.com/cloudhelp/2026/ENU/Civil3D-API/files/html/a29f6822-a029-c86b-0587-0e483556f154.htm) describes its distinct group semantics. Newer documentation is supporting context only; this implementation was compiled against the installed 2024 API. Public installed signatures were inspected read-only; no private API reflection is used in production.

