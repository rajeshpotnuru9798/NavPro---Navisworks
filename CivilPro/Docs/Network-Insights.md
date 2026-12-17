# Network Insights — CivilPro 1.9.0 / Civil 3D 2024

Design Review Assistant and Smart Quantity Takeoff Tool appear as individual buttons in **CivilPro → Smart Tools**. Both inspect selected gravity and pressure networks in the active drawing without editing geometry, executing rules, rebuilding surfaces, or saving the drawing. Referenced networks are unchecked by default; users may explicitly include valid synchronized data references. This does not inventory external DWGs or arbitrary blocks/solids as Civil parts.

## Design Review Assistant

Command: `CIVILPRO_DESIGNREVIEW`.

1. Select networks. Local networks start checked; use Select local/Clear or individual checkboxes.
2. Enter the project's slope range (%), minimum cover, minimum profile-to-crown clearance, maximum alignment offset and samples per pipe (3–101). All lengths are native Civil drawing units. **Initial values are unverified examples, not approved standards.**
3. Choose an existing design profile, identified by alignment/name/type. The tool does not infer which profile is the approved design. Explicitly uncheck comparison if it should be reported as not checked instead.
4. Browse to an existing report folder and confirm the criteria/units. A selection or criterion change invalidates confirmation.
5. Analyze & create report automatically fills Review findings, Utility schedule and Summary/scope tabs and writes a new Excel workbook. Open Excel report is an explicit user action.

Checks:

- Gravity pipe slope range and adverse assigned flow; uphill pressure pipes are not classified as gravity errors.
- Native minimum cover only when a valid non-volume reference surface is assigned. Missing surface data is unavailable, not Autodesk's zero-ground fallback.
- Open pipe ends and unconnected gravity structures require review; an intentional outfall/cap is not automatically a design violation. Non-physical null structures do not satisfy the physical-structure check.
- Rim/sump consistency and missing gravity rule assignment.
- Sampled clearance = selected profile elevation at projected alignment station minus pipe centreline Z plus half outside pipe height/diameter. More precisely, `profile elevation − (centre Z + outside height / 2)`. Requires matching assigned alignment, within confirmed lateral offset and profile station limits. Curved pressure geometry is not approximated by a straight chord: it is not checked. Available partial samples may reveal a violation, but can never pass an entire pipe.
- Native/custom Civil rule sets are **not executed or certified**. `ApplyRules` can change geometry and is deliberately never called. Confirmed project criteria are checked instead; full native rule evaluation is an explicit Not checked result.

This is engineering screening, not hydraulic verification, continuous clash detection, crossfall reconstruction or full design certification. Equal pipe-parameter samples can miss issues between samples. The outside-height crown approximation is not a solid-envelope calculation. Missing/unreadable catalog metadata and stale references are retained as warnings/inventory failures, not silently repaired.

## Smart Quantity Takeoff Tool

Command: `CIVILPRO_QUANTITYTAKEOFF`.

Select networks, choose Model units/Metres/Feet for **BOQ lengths**, choose an existing folder, confirm scope and Generate BOQ & Excel. The workbook contains BOQ, Utility schedule and Takeoff scope sheets. Review has Design review summary, Findings and Utility schedule sheets.

- Gravity measurement: native `Pipe.Length3D` (pipe start to end); pressure: `Length3DCenterToCenter`. These are not inside-face payable lengths; no fitting deductions are inferred. Curved native lengths are retained.
- Structures/fittings/appurtenances: existing object counts. Non-physical null structures appear in the schedule but are excluded from BOQ quantities. No inferred excavation, bedding, wastage, rates, cost totals or specification compliance.
- Groups preserve network/type/family/size/material/reference/length-basis differences. Unknown family/size records remain isolated by handle. Duplicate handles are rejected. A missing/negative length makes its group incomplete with unavailable quantity, not a misleading partial total.
- Pressure descriptions/families are catalog metadata; inherited rendering `Entity.Material` is **not** used as the pipe specification. Pressure civil material is labelled unavailable rather than guessed.
- Civil drawing units and foot definition are read from drawing settings. International foot = 0.3048 m; US survey foot = 1200/3937 m. BOQ Feet output is international feet; native model output retains the US survey foot label when applicable. Unknown units allow labelled Model units only, not guessed conversions.
- Detailed dimensions, coordinates, elevations and cover remain native model units even when BOQ lengths are converted. Different units are not added into a misleading grand total.

## Progress, safety and Excel formatting

Native Autodesk reads stay on Civil 3D's UI thread in a read-only transaction. Progress paints after each part with completed/total, elapsed and approximate remaining time once sufficient timing exists. A synchronous native getter can pause the interface and has no safe interruption; cancellation is disabled during this read stage. No DoEvents is pumped through host API work. Pure DTO calculations/file writing run on a worker, with cancellation before publication. Calculation/write stages are indeterminate; their duration is not included in the native-stage estimate.

Each run creates a unique timestamped `.xlsx`, never overwriting an existing report. A sibling temporary file is verified and published atomically; cancellation/failure before publication removes only its own temporary file. Reports are static snapshots: rerun after model changes. No COM, Excel installation, macros, automatic email, or drawing saves are involved. Names beginning with formula-like characters are stored as literal strings. Numeric quantities are numeric cells; unavailable values are `n.a.`. Jacobs blue headers, Arial text, frozen/filterable headings, wrapped notes, explicit units and scope sheets support review. No proprietary fonts or Autodesk assemblies are redistributed.

## Implementation and verification

Production: `Backend/Models/NetworkInsightModels.cs`; `Backend/Services/NetworkInsightReader.cs`, `NetworkInsightEngines.cs`, `FormattedWorkbookWriter.cs`, `NetworkInsightReports.cs`; `Frontend/Commands/NetworkInsightCommands.cs`, `NetworkInsightDialog.cs`; two embedded scalable 32-unit icons.

Build: `dotnet build CivilPro.sln -c Release` (or Debug) against the installed AutoCAD/Civil 3D 2024 references; override `Civil3DInstallDir` for another installation. `Tools/Inspect-NetworkInsightsApi.ps1` uses Windows PowerShell reflection-only public metadata inspection. Installed Civil assemblies are 13.6.2123.0; no invented/private API adapter is used. `Tools/Verify-CivilProRegistration.ps1` verifies compiled command classes/methods, manifest version and embedded icons. `Tools/Build-CivilProPackage.ps1` runs focused tests and creates `CivilPro.bundle.zip`.

Focused tests: build/run `Tests/NetworkInsights/CivilPro.NetworkInsights.Tests.csproj`; dialog/ribbon fixtures: `Tests/UiPreview/CivilPro.UiPreview.csproj`. Fixtures use DTOs and test-owned offscreen forms, not a real drawing. Generated sample reports/screenshots are under `Tests/Artifacts`, not project standards. Successful compilation, managed tests and independent workbook reading do **not** prove native Civil 3D integration or Excel desktop acceptance.

### Native acceptance checklist (drawing copies)

Verification performed 2026-10-25: Release and Debug builds succeeded with zero warnings/errors; 52 focused Network Insights checks passed; both real dialogs' three tabs and the nine-entry ribbon passed managed/offscreen checks. Existing CTB (37), Manhole Align (46), export (31), alignment (47), gravity-network merge (16) and structure-connection (37) checks passed; the UI suite also ran its 206 pressure-split checks. Fourteen manifest/compiled command registrations and the embedded icons were verified. Both report types were imported and all six sheets rendered with an independent workbook reader. Packaged DLL SHA256 matched the built DLL. No Civil 3D native integration or Excel desktop test was performed, and this release was not installed by this task.

- Load the updated bundle in Civil 3D 2024; verify both Infra Tools entries/icons, existing entries and repeat ribbon initialization.
- Empty drawing/no networks: actionable message; test gravity, pressure, both, references unchecked, stale references and failed catalog getters.
- Set project-approved criteria. Test below/equal/above slope and cover limits, adverse assigned gravity flow, pressure uphill, open ends, null structures, unconnected structures and rim/sump inconsistencies. Compare known values manually.
- Select an approved design profile and matching pipe reference alignment. Verify stations, lateral offset, outside dimensions and crown clearances against native geometry. Test differing alignment, no profile, out-of-range stations, partial coverage and curved pressure geometry; verify Not checked, never a false pass.
- Compare counts and native length bases with Civil object properties, including curved pressure pipes. Check null-node exclusions, grouped metadata, unavailable lengths and reference separation. Test metre/international-foot/US-survey-foot drawings.
- Open each Excel report in Excel: no repair warning; inspect all three sheets, numeric cells, filter/freeze/wrapping and full notes. Check model names starting `=`, existing files, permissions, safe cancellation, no orphan temporary files and uniquely named repeated runs.
- Confirm drawing database geometry/rules/units and unsaved state remain unchanged. Large-network host responsiveness and DPI/keyboard behavior require native review. No automatic repairs are expected.

### Autodesk supporting documentation

These newer API pages support semantics; **installed 2024 public signatures and compilation**, not documentation version, establish the target compatibility:

- [MinimumCover](https://help.autodesk.com/cloudhelp/2026/ENU/Civil3D-API/files/html/f581b177-ce43-cdcb-2234-ef93e5f33278.htm), [Pipe.Slope](https://help.autodesk.com/cloudhelp/2026/ENU/Civil3D-API/files/html/b9a6d588-057f-a1b0-9704-5ec953964b03.htm), [GetPointAtParam](https://help.autodesk.com/cloudhelp/2026/ENU/Civil3D-API/files/html/6cebc13b-09f1-a8d0-f9c0-8b234b5fcf41.htm).
- [Pressure pipe native length](https://help.autodesk.com/cloudhelp/2026/ENU/Civil3D-API/files/html/2123fa06-71cb-703c-8697-43124ee3083c.htm), [OuterDiameter](https://help.autodesk.com/cloudhelp/2026/ENU/Civil3D-API/files/html/d2b8b547-569d-2ed8-c614-3d1a85f7a8c6.htm).
- [Alignment.StationOffset](https://help.autodesk.com/cloudhelp/2026/ENU/Civil3D-API/files/html/c6fe2704-261c-3cbd-d159-4d3324963f6f.htm), [Profile.ElevationAt](https://help.autodesk.com/cloudhelp/2026/ENU/Civil3D-API/files/html/55d4560c-0867-5e73-4d88-04fbac2d2b35.htm).
- [Autodesk cover and slope rule guide](https://help.autodesk.com/cloudhelp/2022/ENU/Civil3D-UserGuide/files/GUID-39F96537-BBF1-4DAF-9CF0-8DC469C089F1.htm).
