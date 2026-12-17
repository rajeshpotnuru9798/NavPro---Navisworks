## Version 2.9.0 — Smart Renamer and network-aware Parts Swapper

Smart Renamer supports object-type selection, existing/style-name bases, literal find/replace, prefix/suffix and collision previews for named Civil objects. API read-only part names are explicitly blocked. Batch Parts Swapper detects gravity/pressure networks; gravity uses its managed catalog swap, while pressure uses an explicit native Civil 3D Swap Parts handoff. Read [scope and testing instructions](Docs/Smart-Renamer-and-Parts-Swapper.md). Includes a validated synthetic Network Import XLSX sample. This package is not automatically installed when package-only delivery is requested.

## Version 2.8.2 — NWC Export

Adds **NWC Export** under **Model Export**: filter available element types, pick model-space objects, choose a file name, then Export NWC to a selected folder. Requires the matching Autodesk Navisworks exporter. Selection-only staging has Civil dependency and new-handle limitations; see [NWC Export guide](Docs/NWC-Export.md). Native conversion must be tested in Civil 3D.

## Version 2.8.0 internal testing release

Adds 19 workflow tools/modes across Model Clean, Smart Tools, QA Check and existing parent dialogs. Read [the workflow guide](Docs/Workflow-Tools-2.8.md) for exact implemented behavior, limitations and native acceptance checks. Several tools intentionally produce review reports or separate proposals rather than editing live networks. The verified build targets Civil 3D 2024; native integration testing is still required.

# CivilPro — Civil 3D 2024

Version **2.7.0 — Pressure Pipe Generator** adds a seventh Network Tools drop-down item. Select polyline, feature line or alignment sources, choose a pressure network and catalog parts, set maximum deflection in degrees, preview and generate connected part-based routes. Sources are retained; no automatic save. See [workflow, limitations and testing checklist](Docs/Pressure-Pipe-Generator.md). This is a Civil 3D 2024 testing release; native generation and rollback require in-product verification.

Version **2.6.0 — Revizto Clash Locator** adds the **Clash Locator** panel and **Revizto Clashes** palette with OAuth setup, account/project/test selection, A/B mapping and explicit coordinate fallback. Requires approved Revizto API access and OAuth registration; installation does not grant these. See [setup and testing guide](Docs/Revizto-Clash-Locator.md). Live Revizto and native Civil 3D integration remain unverified.

Version **2.5.6 — shared NavPro purple theme and XREF layers** uses NavPro's current purple/magenta palette across CivilPro-owned dialogs: primary #A500A4, deep hover #7C007B and matching workspace/selection neutrals. The Bind XREF dialog adds **Keep Layers Intact** (default) and **Reset all layers** beside the type filter. Keep applies the loaded source XREF's on/off and frozen states after true Bind; Reset turns on/thaws only imported selected-XREF layers. Existing host visibility and other layer properties are preserved. See `Docs/Bind-Xref-Layers.md` for scope, nested-name handling and native acceptance checks. Smart DWG Export remains DWG/PDF-only.

Version **2.5.5 — DWG/PDF output only** removes CSV generation from Smart DWG Export and its preliminary checks. The report-only action is removed. Export progress, counts and failure details remain in the dialog/command line. Native PDF publishing logs stay in the temporary workspace rather than the output folder. Existing output files are retained under the selected collision policy; old CSV files are not deleted. This supersedes the report-output instructions in earlier release notes.

Version **2.5.4 — Smart DWG Export**: the primary **Export DWG / PDF** action checks selected drawings then automatically starts the requested DWG/PDF jobs when checks pass. **Check only (CSV report)** is explicitly report-only. Uncheck **Check drawings before export** to run the export service directly. Blocking checks or cancellation stop automatic continuation. A run with zero successful DWG/PDF outputs is reported explicitly, with failed/skipped details; it is not labelled successful completion. The ribbon/dialog use the exact display name **Smart DWG Export**, retaining command IDs. Minimum-size layout now constrains the main column so output browsing and Close remain visible. Managed workflow checks verify routing, format selection and failure/cancellation states; native output still needs a Civil 3D test.

Version **2.5.3 / Setup R3** fixes bundle deployment metadata by adding the required Autodesk ProductCode and a stable UpgradeCode. `CIVILPRO_RIBBON` shows/rebuilds the tool ribbon; initialization recovers a removed tab or replaced ribbon control without duplicating existing items. Startup and ribbon failures are recorded in `%LOCALAPPDATA%\CivilPro\Logs\CivilPro-loading.log`. The deployment audit and revised team package are described in `Installer/Audit-R3.txt` and `Installer/START-HERE-R3.txt`. Native loading on other workstations still needs verification; this release supports Civil 3D 2024 only.

**Civil 3D 2025/2026 preparation:** see [version-specific projects and external-reference build workflow](Civil3D/README.md). You can compile without installing the applications on the build laptop, provided matching approved SDK/reference assemblies are available. Those complete reference sets are not available here, so modern-target DLLs and native compatibility remain unverified. The installed 2024 bundle/manifest are unchanged; this is not a 2025/2026 release announcement.

A separate **[CivilPro AutoCAD companion](AutoCAD/README.md)** now builds the portable tools for standard AutoCAD 2024/2025: Bind Xrefs, Export Queue and Preflight, Contact Info, and Label Overlapper for standard annotations. It uses its own bundle and CIVILPRO_ACAD_ commands, with no Civil 3D API references. The existing Civil 3D bundle and its Civil-specific tools remain separate. See the companion README for build/runtime requirements, limitations and native test status.

Version **2.5.2:** Network Tools and Smart Tools each have a menu-only dropdown, containing the same six and five tools in their existing order with icons. Clicking the header opens the list instead of running the last-used command. Model Export remains Solid Export plus Export Queue and Preflight. Existing direct buttons migrate without duplicates; commands and tool behavior are unchanged.

Version **2.5.1** applies the AEC Development Skills review to Label Overlapper: visible category caption, checked-element/label counts, placement tooltips, Preview disabled for empty selections, Apply disabled with no valid checked moves, protected rows cannot be checked, throttled progress repaint, and cleanup on direct form disposal as well as Close. Shared Jacobs theme, pinning, modeless interaction, drawing guards and exact/automatic placement semantics are retained. A versioned team-testing package includes installation/rollback steps, test checklist, known limitations and SHA-256 checksums. Native Civil 3D acceptance remains required.

Version **2.5.0:** Label Overlapper is a reusable modeless window: work in the drawing while it stays open, optionally pin it on top, and use Refresh after drawing edits. It stays bound to its original drawing, rejects other active commands/documents, invalidates stale previews on database changes and closes when its drawing closes. Native scan/apply transactions remain synchronous. [Workflow and verification](Docs/Label-Overlapper.md).

Version **2.4.0:** Label Overlapper adds signed X/Y offset fields beside the gap/radius settings and X/Y offset preview columns. Check **Use exact X/Y offset** for original-position-relative WCS placement (Z unchanged), or leave it unchecked for the existing automatic search. Exact mode checks final group clearance and never silently substitutes another position. Settings changes invalidate preview; only checked eligible labels move. [Usage and limits](Docs/Label-Overlapper.md).

Version **2.3.0:** Label Overlapper opens directly without command-line selection. It inventories existing top-level model annotations and presents a category dropdown (Pipe Networks, Pressure Pipe Networks, Structures, Appurtenances, Fittings, Grading, Corridor, Surfaces, plus other detected annotation categories) and a checked element list with label counts. Nothing is checked automatically. Choose category → check elements → preview → apply checked moves. Category/element changes invalidate preview. Other labels remain fixed; grouped labels, text and dimensions are listed as fixed annotations. Grading means feature-line segment labels; Corridor means existing corridor-surface spot/slope labels. COGO point labels, nested/XREF labels and code-point/link labels need separate support. See [Label Overlapper](Docs/Label-Overlapper.md).

Version **2.2.0** replaces the Infra Tools dropdown with individual icon buttons. **Network Tools:** MergePipeNetworks, MergePressureNetworks, MergeAlignments, SplitPressureNetworks, ConnectStructure, Manhole Align. **Smart Tools:** Design Review Assistant, Annotation Assist, Batch Annotation, Label Overlapper, Smart Quantity Takeoff Tool. **Model Export:** Solid Export and Export Queue and Preflight. Command names and tool behavior are unchanged. CTB Creator remains hidden. Empty legacy panels are removed; unrelated user items remain intact.

Version **2.0.1** records **Rajesh Potnuru - Jacobs** as the publisher attribution in assembly company/publisher metadata, the bundle Author and Contact Info. This is descriptive metadata, **not a verified digital signature**. No usable code-signing certificate was found in the local Current User/Local Machine personal certificate stores during this update; the DLL remains unsigned and AutoCAD may still show Unknown Publisher. Do not lower SECURELOAD or automatically trust this DLL to suppress the prompt. Jacobs IT must provide/approve the appropriate code-signing identity and trust chain; Microsoft's Windows SDK SignTool signs managed DLLs. Signing must occur after the final build and before packaging/install verification. [Autodesk signing guidance](https://help.autodesk.com/cloudhelp/2024/ENU/AutoCAD-LT-Customization/files/GUID-0A93626D-8389-45FC-969B-B86A2F37D691.htm). All existing tools, including Batch Annotation rearrangement, remain included.

Version **2.0.0** renames this product from Mytools to **CivilPro**: solution/project/DLL, ribbon, owned dialog titles/headers, namespace/resources, report names, shareable bundle and active installation. Open `CivilPro.sln` in Visual Studio or `CivilPro.code-workspace` in VS Code. The development folder is now `C:\Users\RAJESHP\01_Software Development\CivilPro`; the installed bundle is `%APPDATA%\Autodesk\ApplicationPlugins\CivilPro.bundle` and the shareable file is `CivilPro.bundle.zip`. New commands start `CIVILPRO_`; the 16 original `MYTOOLS_` commands remain compatibility aliases in this same DLL. Do not NETLOAD an old Mytools DLL alongside CivilPro. Historical backups retain their provenance outside the scanned plug-in directory. NavPro is a separate product and is not renamed.

Folder migration note: until Windows releases the active development session's directory lock, these renamed source files may still reside in the old `Mytools` parent folder. `Tools/Complete-CivilProFolderRename.ps1` waits up to 15 minutes without killing processes, refuses an existing destination, renames the folder when possible, and requests opening the CivilPro workspace. Check `C:\Users\RAJESHP\01_Software Development\CivilPro-rename-status.json` for Completed versus Waiting/Blocked. The CivilPro plug-in installation does not depend on this source-folder rename.

Version **1.11.0** adds automatic label rearrangement to Batch Annotation. **Overlap settings** defaults to rearranging new labels and eligible existing labels on checked objects; preview Action distinguishes creation from existing-label rearrangement. Gap/search radius are editable in model units. Locked, referenced, pinned and non-draggable labels are protected; unselected annotations remain fixed obstacles. A bounded native-location search checks conservative WCS XY envelopes and reports unresolved/unreadable cases, not a guaranteed overlap-free layout. Source geometry and existing label styles/layers are retained. See [overlap limitations and acceptance tests](Docs/Batch-Annotation.md). Not installed or tested inside Civil 3D by this development task.

Version **1.10.0** adds **Batch Annotation** (`CIVILPRO_BATCHANNOTATION`) under **Infra Tools ▼** and a **Pin window** stay-on-top toggle in the shared header of CivilPro-owned themed dialogs. Batch Annotation creates checked native plan labels using category-compatible styles from the current DWG, with preview, duplicate skipping, placement controls, terrain spacing and progress/approximate ETA. [Scope, usage and native acceptance](Docs/Batch-Annotation.md). Grading means selected feature-line segments; Corridor means existing corridor surfaces—not grading-face/corridor-code annotation. This package update is not an installation or native-host test.

Version **1.9.1** adds **Annotation Assist** (`CIVILPRO_ANNOTATIONASSIST`) to **Infra Tools ▼**: direct style usage counts, compatible bulk replacement mappings, checked-row preview, XML presets and find/zoom. See [Annotation Assist](Docs/Annotation-Assist.md) for supported categories and native acceptance checks. This source/package update is not an installation.

Version **1.9.0** adds **Design Review Assistant** (`CIVILPRO_DESIGNREVIEW`) and **Smart Quantity Takeoff Tool** (`CIVILPRO_QUANTITYTAKEOFF`) under **Infra Tools ▼**, preserving the existing tools and Export Queue. Both are read-only and create formatted `.xlsx` reports without requiring Excel. See [Network Insights usage, limits and acceptance checklist](Docs/Network-Insights.md).

Design Review uses **editable, user-confirmed project limits** (initial values are unverified examples) and a **selected design profile**. It reports missing data and incomplete profile coverage as **Not checked**, never as a clean pass. Assigned native/custom Civil rule sets are not executed/certified. Quantity Takeoff provides an unpriced BOQ and detailed object schedule, with native measurement bases and explicit unit conversions. No drawing is saved or repaired by either tool. Built/managed-tested against installed Civil 3D 2024 APIs; native host acceptance remains required. This source/package update is not an installation.

Version 1.8.4: **CivilPro → Infra Tools → Infra Tools ▼** includes **Export Queue and Preflight**. The existing batch DWG/PDF exporter now has a read-only preflight pass that checks queued DWGs and selected layouts, flags unresolved or missing direct DWG XREFs, checks key PDF settings and planned output paths, and writes a CSV report before export. Autodesk database checks run on Civil 3D's UI thread one drawing per idle turn. The source drawings are not saved or modified. Preflight does not fully validate Civil 3D data-shortcut projects, every nested dependency, or final native plot behavior. The previous `CIVILPRO_DWGPDFEXPORT` command remains available; the new ribbon item runs `CIVILPRO_EXPORTQUEUE`.

C# / .NET Framework 4.8 plug-in for Civil 3D 2024 (AutoCAD R24.3), built in Visual Studio 2022. Output: CivilPro.dll. Civil 3D 2025+ requires retargeting and recompilation.

## Ribbon and commands

| Panel | Button | Command |
| --- | --- | --- |
| Contact Info (first) | Contact Info | CIVILPRO_CONTACTINFO |
| Model Clean | Bind Xrefs | CIVILPRO_BINDXREF |
| Model Export | Solid Export | CIVILPRO_SOLIDEXPORT |
| Deferred — hidden from ribbon | CTB Creator (internal checks only) | CIVILPRO_CTBCREATOR |
| Network Tools | MergePipeNetworks | CIVILPRO_MERGEPIPENETWORKS |
| Network Tools | MergePressureNetworks | CIVILPRO_MERGEPRESSURENETWORKS |
| Network Tools | MergeAlignments | CIVILPRO_MERGEALIGNMENTS |
| Network Tools | SplitPressureNetworks (experimental) | CIVILPRO_SPLITPRESSURENETWORKS |
| Network Tools | ConnectStructure | CIVILPRO_CONNECTSTRUCTURE |
| Network Tools | Manhole Align | CIVILPRO_MANHOLEALIGN |
| Smart Tools | Annotation Assist | CIVILPRO_ANNOTATIONASSIST |
| Smart Tools | Batch Annotation | CIVILPRO_BATCHANNOTATION |
| Smart Tools | Label Overlapper | CIVILPRO_LABELOVERLAPPER |
| Model Export | Smart DWG export | CIVILPRO_EXPORTQUEUE |
| Smart Tools | Design Review Assistant | CIVILPRO_DESIGNREVIEW |
| Smart Tools | Smart Quantity Takeoff Tool | CIVILPRO_QUANTITYTAKEOFF |

## Smart DWG export

Open **CivilPro → Model Export → Smart DWG export**, or run `CIVILPRO_EXPORTQUEUE`. Add one or more DWGs (or the current drawing), choose layouts and DWG/PDF settings, then choose **Run preflight** to inspect the queue without exporting. Review the Results / log tab and the generated `CivilPro-preflight-*.csv` in the selected output folder before starting **Export**.

Preflight checks the selected layout names against each drawing, validates the DWG can be opened read-only, reports unresolved direct XREF status or paths that no longer exist, checks selected plotter/media/style/page-setup values, and plans output paths under the selected collision policy. The preflight and export queues process one drawing or native export job per Civil 3D idle turn; native plotting/export calls are atomic and can temporarily pause the interface. Cancellation takes effect between jobs. Existing `Skip existing output` behavior skips any existing file without comparing source freshness or export settings; it is not an unchanged-output detector. Export writes disposable/staged outputs and CSV logs; source DWGs are not saved by the tool. A complete check of Civil 3D data-shortcut dependencies and native PDF acceptance requires review in the target Civil 3D session.

## Manhole Align

1.8.1 fix: unreadable part-family/type/size metadata is isolated per structure during inventory. The dialog still opens with affected structures listed as unavailable/skipped, while healthy manholes remain usable. Unsupported null/reference/locked structures are screened before catalog reads. No catalog repair or part replacement is performed. Regression tests inject the reported `Part Family is invalid` getter failure; this is not native verification of the user's drawing/catalog.

Open **CivilPro → Infra Tools → Manhole Align**, or run `CIVILPRO_MANHOLEALIGN`. Select a terrain TIN/grid grading surface and the actual manholes by name/number and network. Click **Preview levels** to inspect current rim, proposed grading level, signed difference and skipped/blocked reasons. Review the Summary tab and use **Review in drawing** for temporary green (raise) / orange (lower) labels. Return with Enter/Esc; these graphics are not saved drawing entities. Only checked eligible preview rows are applied, after explicit confirmation.

This tool adjusts **rim/top elevation only**, sampling the grading surface at the structure's XY centre, not across its footprint. It does not change pipe inverts or sump levels. To hold these values, checked changes use manual rim control (automatic rim adjustment OFF) and sump control ByElevation; the preview and confirmation disclose these setting changes. Review on a drawing copy first. Referenced/locked objects, pressure-connected structures, non-junction parts, volume surfaces and locations outside the surface or inside holes are skipped/rejected. Junction families are displayed so the user can select actual manholes rather than guessing from names.

Before mutation the service rechecks the preview, surface levels and affected network membership. All changed rims, original sumps, structure XY and affected pipes/connections are checked before one transaction commits. Any failed guard aborts the batch. No ApplyRules, surface rebuilding or drawing save is requested. These checks do not certify native catalog resizing, profiles, labels or every dependent Civil object. Progress is completed-item based; remaining time is approximate and excludes commit. Native setters are synchronous with no safe mid-batch cancellation or internal progress; cancel before Apply.

The supplied [2024 API link](https://civapidocs.com/2024/89ffd413-aada-d770-e322-89dfa7b99369.htm) opens the Autodesk.Civil namespace overview. Signatures were checked against the installed Civil 3D 2024 assemblies using `Tools/Inspect-ManholeApi.ps1`. Autodesk's [RimElevation documentation](https://help.autodesk.com/cloudhelp/2026/ENU/Civil3D-API/files/html/922119ef-fc61-efd2-602d-c2c932420bfd.htm) provides supporting context; production targets the installed 2024 SDK, not the newer documentation version.

Verification: managed planner/service tests with SDK doubles and offscreen dialog/ribbon fixtures; **not tested inside Civil 3D**. Run `Tests/ManholeAlign/CivilPro.ManholeAlign.Tests.csproj` in Release, then its generated executable. Native acceptance on DWG copies must cover raising/lowering, within-tolerance and outside-surface cases, locked/referenced parts, stale previews, sump/invert preservation, part body resizing, labels/profiles, temporary highlight cleanup, failure rollback and Undo before production use.

## CTB Creator — automatic creation with standards preview (v1.7.0)

**Deferred in 2.1.1:** CTB Creator is hidden from the ribbon pending further user checks before team deployment. Source, icon, tests and documentation are retained. The direct command `CIVILPRO_CTBCREATOR` remains available for internal testing; hiding a ribbon button is not disabling the command. This tool creates a genuine binary `.ctb` automatically, without PCP conversion, a native creation wizard, a Python installation or extra runtime DLLs.

1. CTB Creator takes a **read-only** snapshot of all available layer records: names, indexed/TrueColor colours, lineweights, linetypes, plot/off/frozen flags and XREF dependency. No entities, layers, layouts, colours or plot-style mode are changed. Refresh layers takes another read-only snapshot on the host thread.
2. Choose Object, Black or Grayscale output; derive lineweights per ACI (default) or preserve object/layer lineweights; include/exclude XREF records. Click **Preview CTB standards**. No file is created at this stage.
3. Inspect **all 255 indexed-colour entries** and their source layers/weights. Edit each entry's output-colour mode, lineweight, screening (0–100) or dithering. Horizontally scroll for complete layer names and notes. The separate **Layer audit** tab includes non-indexed/non-plottable records as well.
4. A single shared-colour weight is derived exactly. If layers sharing a colour have different weights, the row is flagged **CONFLICT** and defaults to **Use object**, preserving each plotted object's resolved layer/object weight rather than arbitrarily choosing the heaviest layer. Either keep that explicitly reviewed fallback or choose a colour-wide override. Default/ByLayer/ByBlock weights remain Use object; explicit zero weight is distinct. Unused ACI entries remain in the CTB and use object lineweights.
5. Review warnings and choose a **new** `.ctb` filename/folder. Confirm the review checkbox, then click **Create CTB**. Any settings/row edits invalidate confirmation; global-setting changes require a fresh preview. Existing CTBs are **never overwritten**, including a file created by another process during publication.
6. The tool serializes the reviewed 255 entries, validates the compression/header/checksums, verifies the written temporary file, then publishes the new CTB atomically. The dialog shows its four file-processing stages and elapsed time. No fabricated byte/entity percentage or ETA is shown: this small file's I/O timing is unpredictable. Cancellation is checked before publication; final atomic rename is deliberately non-cancellable. No AutoCAD API calls run on the worker.
7. Place the resulting CTB in your configured **Plot Style Table Search Path** (use `STYLESMANAGER` to locate it), then explicitly select it in Page Setup/Plot and enable Plot with plot styles. The tool does not install/assign it automatically or save the drawing. A drawing using STB receives a warning; its plot-style mode is not converted.

**Limits:** CTB is colour-dependent, not a layer archive. It cannot contain layer names, layer visibility/freeze/nonplot flags, custom linetype definitions, transparency, per-layer exceptions for the same ACI, or independent TrueColor/colour-book entries. Non-plottable layers and excluded XREFs are audited but do not derive weights. Eligible off/frozen layers are included because they may be plotted later. TrueColor is **not approximated or recoloured**; those layers cannot be controlled even by Black/Grayscale CTB modes. Entity colour/weight overrides, viewport overrides and Civil object-style component properties are not inspected. CTB linetype/end/join/fill remain Use object; plot scale factor is 1, Apply factor false, and lineweight display units mm. The standards preview is **not** a DWG/PDF rendering or certification of an office standard.

**Third-party writer:** `ThirdParty/AcadCtb/AcadCtbCodec.cs` is a limited C# adaptation of the MIT-licensed [ezdxf v1.4.3 acadctb writer](https://github.com/mozman/ezdxf/blob/v1.4.3/src/ezdxf/addons/acadctb.py), not an Autodesk API or the complete ezdxf package. Source provenance and the required MIT notice are in `ThirdParty/AcadCtb/ORIGIN.txt` and `LICENSE.txt`, included in the shareable bundle. Compression uses .NET Framework DeflateStream with explicit zlib framing. Read/write code is confined to CTB generation, not arbitrary CTB/STB editing/import. No deprecated SharpZipLib dependency is included.

**Verification (2026-10-19):** Release compilation against installed Autodesk 2024 references; 37 pure planner/binary/file-safety tests; independent .NET ZLibStream decompression; a read-only decode/checksum comparison with installed Autodesk PID.ctb; offscreen preview/review-invalidation/minimum-size checks; embedded icon/ribbon idempotency and existing UI regression fixtures. These **do not** establish native CTB-editor acceptance or actual plotting in Civil 3D. A host test is still required. Package build runs the focused CTB tests. Command registration and version are verified separately with `Tools/Verify-CivilProRegistration.ps1`.

Manual acceptance checklist (use a drawing copy):

- Use two layers with the same ACI and same weight; preview the expected numeric weight. Then give them different weights; verify conflict/Use object behavior and explicit override. Include Default and 0.00mm weights.
- Include a TrueColor layer, a non-plottable layer, frozen/off layers and XREF records; compare the read-only audit, filters and warnings. Test all-TrueColor/no-eligible layers and an STB drawing.
- Confirm Create is disabled before preview/review; edit colour, weight or screening after confirmation and check that review is required again. Change a global setting and verify the preview is invalidated.
- Save a new CTB, open it in **Plot Style Table Editor**, inspect all colour entries, Black/Grayscale modes, screening and numeric/Use object weights. Check the 0.00mm custom entry as a separate case.
- Assign the CTB manually to a test layout and compare AutoCAD Plot Preview/PDF with expected BYLAYER and overridden objects. Check TrueColor behavior, lineweights and screening. Compare the drawing's layer/layout settings before/after tool execution: the tool itself must not change them.
- Try an existing output path, read-only/invalid output folder and cancellation; existing CTB bytes must stay unchanged and failed/cancelled unpublished writes must leave no partial target. Never assume another application's CTB loader accepts a file solely because a managed decoder does.

Focused tests: `dotnet build Tests/CtbCreator/CivilPro.CtbCreator.Tests.csproj -c Release`, then `./Tests/CtbCreator/bin/Release/net48/CivilPro.CtbCreator.Tests.exe`. The UI preview project covers this dialog along with the existing tools; generated screenshots/CTBs under `Tests/Artifacts` are test-owned examples, not project standards.

Research: [Autodesk CTB/TrueColor limitations](https://www.autodesk.com/support/technical/article/caas/sfdcarticles/sfdcarticles/Objects-with-color-beyond-standard-255-do-not-plot-as-expected.html), [PCP-to-CTB unsupported in 2024+](https://www.autodesk.com/support/technical/article/caas/sfdcarticles/sfdcarticles/Unable-to-convert-PCP-exported-from-Revit-into-CTB-in-AutoCAD.html), and [Autodesk Plot Style Table Editor](https://help.autodesk.com/cloudhelp/2024/ENU/AutoCAD-Core/files/GUID-56184373-FC19-49A0-9E67-181C4F5C19B7.htm). The installed managed API metadata was inspected using `Tools/Inspect-PlotStyleApi.ps1`; it exposes layer properties and plot-style assignment/listing, not a public binary CTB writer.

## ConnectStructure

Open CivilPro → Infra Tools → ConnectStructure, or run `CIVILPRO_CONNECTSTRUCTURE`. Filter gravity/pressure networks, select one network and one existing **gravity Structure** (manhole, catch basin, headwall, etc.), then check the actual pipes to connect. No structures are created. A pressure fitting/appurtenance/block/3D solid is not treated as a Structure. Use a drawing copy for initial tests; the dialog requires confirmation of that and a connection warning before starting.

- Gravity mode lists structures from the selected gravity network only. This is a conservative tool boundary, not a claim that every cross-network case is forbidden by Autodesk. Choose nearest available gravity end by 3D endpoint-to-structure distance, Start only, or End only. Uses `Pipe.ConnectToStructure(ConnectorPositionType, structureId, false)`: no forced replacement. The API may move the chosen endpoint and update native rules/structure dimensions.
- Pressure mode lists local gravity structures across networks. Uses public `PressurePipe.ConnectToStructure(structureId)`, available in installed 2024 and introduced in 2023.2. The structure remains in its gravity network; pressure pipe membership stays unchanged. Autodesk chooses an available port, nearest if both are open. The tool never temporarily blocks ports or disconnects fittings/other pipes to force a choice. Multiple planned pipes from one pipe run at one structure, or a second pipe from a run already linked to that structure, are rejected before modification; native restrictions can also cause failure. Both part-based and path-based pressure networks can be listed, subject to open-port/native restrictions. This is a structure association, not a pressure-fitting insertion, hydraulic-design certification, or whole-network merge.

Already connected pipes are skipped (including repeated selection IDs). Read-only objects, locked layers, wrong-network IDs, occupied selected ends/no pressure ports and invalid coordinates are blocked. Existing structure attachments, selected pipe network/layer/style, opposite endpoint and opposite attachments/pressure-part port details, and unchanged target structure location/ownership/layer/style are verified, then the complete batch is checked again before Commit. All new connections use one document lock/transaction; failures do not reach Commit. Managed tests check rollback orchestration but cannot prove Autodesk native rollback/Undo or geometry/design fidelity.

Native rules, labels, elevations, structure dimensions, pipe runs and profiles may require review. No rule application is separately forced, no automatic drawing save, no source DWG writes and no part/network deletion or ownership transfer. Cancellation is available before starting only; synchronous native API calls have no safe midcall cancellation/progress hooks and may pause UI updates. The dialog reports stages, completed verified connections, elapsed time, approximate remaining time and final connected/already-connected/modified status. ETA uses elapsed time per completed connection, not a guarantee or estimate of final native verification/commit.

The source/dialog are Frontend/Commands/ConnectStructureCommand.cs and ConnectStructureDialog.cs; service/planner/models are in Backend. The 32-unit scalable cyan/teal/amber structure/pipe icon is embedded in Frontend/Assets/ConnectStructure.xaml. Command/ribbon initialization reuses existing panels/buttons without duplicates.

Tests: `dotnet build Tests/ConnectStructure/CivilPro.ConnectStructure.Tests.csproj -c Release` then `./Tests/ConnectStructure/bin/Release/net48/CivilPro.ConnectStructure.Tests.exe`; real service linked to managed SDK doubles, NOT Autodesk integration. Test on DWG copies: gravity Start/End/Nearest selection, existing connections/duplicate no-op, occupied ends/reference/layer rejection; pressure structure association with open ports, occupied opposite fittings preserved, same-run restriction; structure-side links and original attachments retained; inspect resulting geometry/rules/labels/profiles; batch failure and Undo. Actual Civil 3D connection behavior has **not** been tested.

[Autodesk 2023.2 API additions](https://help.autodesk.com/cloudhelp/2023/ENU/Civil3D-DevGuide/files/GUID-6D41D043-4958-40B7-9C7E-45A6D780955B.htm) document pressure-pipe/Structure association; method signatures were also verified in installed 2024 assemblies. [Pressure connection semantics](https://help.autodesk.com/cloudhelp/2026/ENU/Civil3D-API/files/html/6c47dee2-e3f5-80e6-7ecd-0dff7d56e18c.htm) are cross-release context, not a claim of 2026 binary compatibility.

## SplitPressureNetworks — experimental test version

Open CivilPro → Infra Tools → SplitPressureNetworks, or run `CIVILPRO_SPLITPRESSURENETWORKS`. Select one local pressure network, output mode, count (2–100), and balance rule. Confirm that you are testing on a **drawing copy**. This tool has not been run successfully inside Civil 3D: the supplied drawing was copied without changes, but isolated console diagnostics failed before inventory/split commands executed. Adding this test version was explicitly authorized afterward. Do not use it on production drawings until the result and Undo/failure behavior are validated.

Two output modes:

- **Separate pressure networks:** experimental public AddPipe/AddFitting/AddAppurtenance transfers of existing parts into new containers. Supported only for a simple, connected, part-based chain. Branches, loops, disconnected components, external/non-reciprocal connections, locked/referenced parts, existing pipe runs and parts displayed in profile views are rejected. Count includes the original network (group 1); it is not erased. Each group contains at least one existing pipe. Parts are ordered along the chain starting at the lowest-handle endpoint; no flow-direction guarantee. Fittings/appurtenances after a pipe stay in that pipe's group. Connections at group boundaries are intentionally opened; **no caps inserted**. Existing pipes are not cut or rebuilt. Parts list, network layer and network surface/alignment references are copied to new containers; other network defaults/label styles are not fully cloned. Exact part IDs, names, ownership, membership, pipe endpoints/lengths, layers/styles/reference IDs, port positions and intra-group connections are checked before commit. These guards cannot certify all Civil data fidelity; a native transfer may fail and abort.
- **Multiple pipe runs within the same network:** select ONE existing run in a path-based network; the count refers to that run's resulting runs, not the network's total existing runs. Other runs remain. Autodesk PressurePipeRun.Break is called at precomputed points in descending order on the original run. Native Break may split pipes and create alignments/profiles. Reference-profile/vertical-offset settings, resulting count, summed path length, network pipe length and part ownership are checked; unselected run names/alignment IDs/lengths are checked. Station-equation and referenced/locked paths are unsupported. Profile/label/connectivity geometry still needs visual/design review; the checks do not prove full preservation. Part-based networks are not converted to pipe runs.

Balancing: pipe count uses existing pipe boundaries; length uses nearest existing boundaries for network groups (approximate), or equal 2D alignment path distances for runs (not equal 3D pipe length). Manual values are semicolon-separated, count minus one values in ascending order: network mode uses pipe ordinals after which to cut (e.g. `3;6`), run mode uses distances from the run START in drawing units (e.g. `100;250`, not station labels). Both modes reject invalid/nonfinite or endpoint break values.

Modifications use a document lock and one managed transaction; guards throw before Commit. Native rollback/Undo behavior has NOT been integration-tested. No automatic save or source-file overwrite. Only cancellation before starting is supported; native calls run synchronously on the host thread, without DoEvents/background API calls, and may pause UI updates. Status shows completed planned operations and elapsed time; remaining time extrapolation is approximate and excludes unknowable final native verification/commit work.

Test on copies: simple chain with pipes/fittings/appurtenances, both balancing modes and manual values, count limits, source group retention, open boundary ports/no caps, unchanged intra-group connections/geometry, unique names; rejected path-based separate mode/branches/loops/references/profile-displayed parts. Run mode: select one of multiple runs, split by length/count/manual, inspect profiles/alignment stationing and other runs, verify total count, native errors and Undo. Keep the old bundle backup for rollback. The embedded 32-unit cyan/teal/orange branching-pipe icon is `Frontend/Assets/SplitPressureNetworks.xaml`.

## Shared professional interface

CivilPro 1.8.2 uses a shared Jacobs blue-led header, neutral workspace, white settings sections, matching primary actions/tables/tabs and locally installed Jacobs Chronos (Arial/system fallback) across all eleven tool dialogs. This supersedes the earlier EPD Gas theme. Source provenance, older-guide caveats and UI-specific adaptations are documented in `Docs/Jacobs-Branding.md`; this is not corporate certification. No proprietary fonts are distributed. Existing keyboard and selection behavior is retained; native Autodesk/OS dialogs remain native. The shared implementation is `Frontend/Ui/DialogTheme.cs`. Header space is reserved rather than covering status or action rows. The cross-product offscreen fixture is `Tests/JacobsBranding/JacobsBranding.Tests.csproj` (requires the sibling NavPro source), separate from normal CivilPro builds/tests.

Solid Export now has full-width source/reference selectors and separate numeric fields. Source TIN ID and lower/reference TIN ID are distinct, fixing the previous surface-to-surface selection mapping. Depth zero remains permitted by input validation; native zero-depth extraction must still be verified in Civil 3D. Bind XREF disables selection/actions during binding and refreshes progress without reentrant `DoEvents`.

Reusable guidance is installed as **AEC Development Skills** at `%USERPROFILE%\.codex\skills\aec-development-skills\SKILL.md`, with API and UI/deployment references. Invoke `$aec-development-skills` for future development; automatic discovery is enabled. It records verified observations, explicit CivilPro conventions and untested integration limits, not full Autodesk manuals or unlimited system permission. On this machine Python was unavailable for the supplied skill validator; `Tools/Validate-AecSkill.ps1` performs narrower read-only structural/link/metadata checks.

## MergeAlignments

Open CivilPro → Infra Tools → MergeAlignments, or run `CIVILPRO_MERGEALIGNMENTS`. Choose one independent, nonempty, siteless destination and check multiple local source alignments. The tool joins copied horizontal geometry to the destination END, automatically ordering sources and reversing COPIES when endpoints require it. Source alignments are **kept**, as explicitly requested. No bridge lines or coordinate snapping: numeric endpoint tolerance is 0.000001 drawing units. Gaps, branching endpoint choices, closed/looping routes and duplicate/overlapping copied line/arc geometry are rejected before mutation. Crossings are not automatically considered branches; this is not exhaustive topology validation.

Lines, circular arcs and supported spirals are recreated through public `AlignmentEntityCollection.AddFixedLine/AddFixedCurve/AddFixedSpiral`; analytic composite subentities are flattened, not tessellated. Reconstructed geometry is STATIC/FIXED: source free/floating constraints and entity grouping are not transferred to the copy. Native reconstruction/shape mismatches abort the transaction instead of silently approximating. Read-only sources, empty/invalid geometry, locked destination layers, sited destinations and dynamic offset/connected/roundabout destinations are unsupported. Source offset/connected geometry can be copied without transferring its dynamic relationship.

Profiles, corridors, labels, station equations, design speeds, superelevation/cant and other design/dependency data are NOT merged. Existing source objects remain; destination dependent objects may update. Original destination entity IDs, geometric prefix, starting station/reference, layer/style and source geometric paths are verified before committing. Inspect dependent design objects and stationing carefully before saving. All additions use one document lock/transaction; failures abort that transaction. No automatic save. Use Undo after a successful merge if needed.

The same dialog displays stage, completed geometry-piece percentage, elapsed time and approximate remaining addition time. This is not Autodesk's internal percentage, nor an accurate estimate of final Update/Commit time. Native calls run synchronously on the main host thread and may pause repainting; no unsafe worker API access or DoEvents. Cancellation is supported before confirmation only. Once starting, controls/closing are disabled until success/failure.

Release/Debug compilation checks target installed Autodesk 2024 references. `Tests/AlignmentMerge` links the real planner/service to transactional managed SDK doubles; tests verify endpoint planning, direction reversal, analytic metadata, original/source retention, guard failures and rollback orchestration. They do **not** validate native Autodesk geometry, spiral reproduction, dependency updates or Undo. Run `dotnet build Tests/AlignmentMerge/CivilPro.AlignmentMerge.Tests.csproj -c Release` and `./Tests/AlignmentMerge/bin/Release/net48/CivilPro.AlignmentMerge.Tests.exe`.

In-product test checklist (drawing copy): two/three end-connected alignments with lines/arcs; shuffled names/selections; opposite source direction; supported spirals and SCS groups; gaps/branches/duplicates rejected without changes; references/dynamic or sited destinations rejected; original source/dependent objects retained; stationing/labels/profiles/corridors reviewed; Undo; malformed geometry/native failure rollback. This tool has **not** been tested inside Civil 3D. The scalable cyan/teal/orange alignment-road icon is embedded in `Frontend/Assets/MergeAlignments.xaml`.

## MergePressureNetworks — native-assisted batch

Open CivilPro → Infra Tools → MergePressureNetworks, choose one destination, and check multiple source pressure networks. Lists show pipes, fittings, appurtenances and pipe-run availability; read-only references and empty sources cannot be selected. A distinct purple/teal pressure-gauge merge icon is embedded as a scalable XAML resource.

**This is native-assisted, not a one-click automatic merge.** For EACH source, Autodesk's MergePressureNetworks dialogs require you to select exactly the SOURCE and DESTINATION shown in CivilPro and on the command line. Autodesk owns the native merge, including its pipe-run handling. CivilPro does not recreate parts or use private APIs. It verifies source-part membership in the destination before starting the next operation, stopping if the selected pair cannot be verified. These checks do not prove complete alignment, profile, label or connectivity fidelity: inspect the native result before saving.

Native merges are separate transactions/undo operations, NOT one all-or-nothing batch. Earlier successful merges and any native changes remain on cancellation/failure or an incorrect pair selection. CivilPro never automatically undoes or saves the drawing. Cancel after current merge stops further operations; finish or cancel the current Autodesk dialogs first. Closing while busy requests cancellation and defers closing.

Progress is verified source networks / selected sources, not native entity-level progress. A marquee indicates native input/processing. Elapsed time and approximate ETA update periodically when the host UI thread permits; ETA averages time per verified network and includes user selection time. No useful ETA exists before the first verified merge. Native synchronous work can pause updates. All APIs remain on the host thread; document locks/read transactions cover inspection and verification, while Autodesk owns modifications.

The public 2024 pressure API has no verified equivalent to gravity Network.MoveParts for transferring networks with pipe runs. This workflow uses the [documented Autodesk native command](https://help.autodesk.com/cloudhelp/2024/ENU/Civil3D-UserGuide/files/GUID-9C364A3E-817F-435D-A26F-D249C11573A4.htm), without guessing dialog-suppression/name arguments. The pressure assembly AeccPressurePipesMgd.dll is referenced from C3D with Copy Local=false and is not redistributed.

Test on a copy: two/three pressure networks, path-based pipe runs and part-based networks, fittings/appurtenances, labels/profiles/connections, reference rejection, cancel before/after one merge, incorrect native pair selection, source changes between steps, and per-command Undo. Command-event behavior and the full merge workflow have not been tested in Civil 3D. UI/ribbon test doubles are not integration tests. Tools/PressureMergeProbe is excluded from the production DLL/package; isolated console probes failed to load their test assemblies, so no successful native merge test is claimed.

## MergePipeNetworks

Choose CivilPro → Infra Tools → MergePipeNetworks. Select one existing editable gravity network as destination and check multiple source networks. Pipes and structures move together through Network.MoveParts. After every transfer is verified, only the selected source networks are erased, after verifying they contain no pipes or structures. The destination and its original/transferred parts are checked again after erasure. Movement and deletion commit in the same transaction; failure aborts both. The confirmation dialog explicitly warns about deletion. Network-only source annotations may be removed with their source network; inspect labels/profiles before saving. Use Undo to recover a committed operation in the current session. No automatic drawing save is performed. This changes membership, not connectivity: disconnected pipe ends are not joined, and coincident structures are not deduplicated. Pressure networks and reference/read-only networks are unsupported.

Duplicate part names are rejected before moving: rename conflicts first. All sources merge inside one document lock and transaction, with resulting part membership verified before commit. The drawing is not automatically saved. Review connections, profiles, labels, rules and parts-list compatibility using a test copy.

Progress counts transferred parts; native calls use a marquee. Approximate remaining time extrapolates elapsed time per transferred part after the first source completes. Network complexity can make estimates inaccurate. Synchronous native MoveParts runs on the host UI thread and can block repaint/timer updates; no unsafe background API access or DoEvents inside transactions. Cancel before confirmation. Once merging starts cancellation is disabled; Close returns after success/failure.

Test two/three networks with distinct part names, empty sources, duplicate names (no changes), reference rejection, connection/label preservation, removal of selected sources from Prospector, retention of all destination parts, Undo recovery, and rollback if a later transfer or deletion fails. This tool has not been tested inside Civil 3D. [Autodesk MoveParts documentation](https://help.autodesk.com/cloudhelp/2020/ENU/Civil3D-API/files/html/90ba51f0-38b7-09c2-6285-c093f9a61271.htm); the signature was verified in the installed 2024 assembly. The scalable blue/teal/orange icon is defined in Frontend/Assets/MergePipeNetworks.xaml.

Gravity merge safety tests link the actual service to transactional in-memory SDK doubles. Run `dotnet build Tests/NetworkMerge/CivilPro.NetworkMerge.Tests.csproj -c Release`, then `./Tests/NetworkMerge/bin/Release/net48/CivilPro.NetworkMerge.Tests.exe`. These verify deletion scope, part retention, rollback orchestration, reference/name-conflict rejection and cascade-loss detection. They do not test Autodesk's native MoveParts/Erase behavior, geometry or Undo.

The plug-in remains **CivilPro**. Panels support additional buttons. The four original buttons outside Infra Tools have embedded 32×32 and 16×16 icons; CTB Creator and all six Infra Tools buttons have embedded scalable vector icons. No hard-coded icon installation paths. Initialization waits until the host ribbon exists.

**Contact Info** appears at the beginning of the CivilPro ribbon, before Model Clean, Model Export and Exports. Clicking it (or running `CIVILPRO_CONTACTINFO`) opens a read-only dialog showing **Contact to Potnuru.Rajesh@jacobs.com**, with a Copy email button. It never sends mail or modifies a drawing. The ribbon button also works without an active drawing.

## DWG/PDF Export

1. Open a drawing; run `CIVILPRO_DWGPDFEXPORT` or select CivilPro → Exports → DWG/PDF Export.
2. Browse multiple DWGs, add a folder (optionally including subfolders), or add the current drawing. All paper layouts start checked; Model is optional. The current drawing uses a snapshot including unsaved changes, not a save of the source.
3. Select destination, DWG/PDF formats, prefix/suffix, and existing-file policy.
4. Choose DWG/PDF settings and Export. The same dialog shows status at the upper right, elapsed time, approximate ETA and completed-job percentage. Results and a CSV report list successes, failures, skips and warnings.

DWG modes:

- **Plain AutoCAD layouts (default):** one DWG per selected paper layout using Autodesk's public AcExportLayout.Engine supplied with AutoCAD 2024. Like EXPORTLAYOUT, visible viewport geometry becomes model-space geometry. Model-only plain conversion is skipped explicitly; use editable mode or the native Civil exporter for Model.
- **Editable Civil drawing:** one DWG per source retaining model space, Civil objects and selected paper layouts. AutoCAD requires one paper layout; a Model-only selection retains one existing layout and reports it. Older DWG formats do not downgrade Civil object versions.

DWG settings: 2018 / 2013 / 2010 / 2007 / 2004 / 2000 format; keep linked, ignore/detach, Bind, Bind and Explode, Insert, or Insert and Explode. True Bind uses Database.BindXrefs(ids, false) and preserves prefixes; Insert merges names deliberately. Plain-layout conversion may bind/explode visible references even with Keep linked selected; keeping linked references applies to editable mode. Requested binding fails for missing/unloaded references. Autodesk handles nested conversion.

PDF settings: per-layout, multi-sheet per drawing (default), or one combined PDF; installed PDF PC3 device; saved/overridden paper size, CTB/STB, named page setup from DWG/DWT, plot area, orientation, fit, lineweights, vector/raster DPI, layers, hyperlinks, bookmarks, font capture, text-as-geometry and line merging. Raster DPI cannot exceed vector DPI. PDF setup failures do not block DWG output.

Saved page settings are used unless overridden. When a saved paper name is unavailable on the PDF device, Autodesk's closest-media matching is used: review the result. CTB/STB must match drawing plot-style mode. Model and paper page setups are not interchangeable. Invalid/blank saved settings require a valid paper size/page setup. Font capture is limited to legally embeddable supported fonts; SHX/substitution limitations remain.

**Autodesk Civil 3D advanced export…** opens the native EXPORTC3DDRAWING dialog for specialized settings such as feature-line, parcel and survey 2D/3D polyline conversion. Those settings are not exposed by the chosen layout API and are not silently approximated. This workflow does not duplicate every native Civil/DGN export option.

### Safety and API limitations

- Originals are opened read-only. Layout, page-setting and XREF changes occur only in disposable copies. The active document is locked while snapshotted. Scratch documents are locked while modified; only tool-created documents are discarded.
- Exports are written to unique staging files and validated before promotion. Source overwrite is forbidden. Keep both numbers collisions; Skip retains existing output; Replace with backup moves old exports into the destination's .CivilProBackups directory before replacement.
- Relative DWG XREF, raster and underlay paths are normalized against the source folder before temporary relocation. Custom dependencies are not automatically packaged. Editable outputs can still need XREFs, data shortcuts, images, underlays, fonts, large-surface MMS/GRS files and other Civil resources. Do not assume they are self-contained; check recipient compatibility and supply required dependencies.
- All Autodesk work stays on Civil 3D's main thread, one job per Idle turn. No Task.Run database work or re-entrant DoEvents inside transactions. Native conversion/publishing is synchronous and can occupy the UI thread; publisher events update when available.
- Percentage means completed jobs / queued jobs, not entity/byte progress or successful outputs. Native atomic stages use a marquee. ETA extrapolates elapsed time and completed jobs and is explicitly approximate; different drawing sizes and plot complexity can make it inaccurate. No credible ETA exists before the first completed job. Timers cannot update during a native call that blocks the host thread.
- Cancel requests cancellation between operations, not a forced interruption of native geometry/database work. If Autodesk's publisher UI offers cancellation it can cancel that call. Incomplete files are not promoted; completed exports remain. Closing while busy defers closing until cancellation is safe.
- DWGs are structurally reopened; PDF success requires a header/nonempty file and completed sheet events. These checks do not prove visual/content fidelity. Review output and logs. Native EXPORTLAYOUT has visibility, clipping, annotation and custom-object conversion limitations; it is not a lossless model copy or an all-object Civil converter.
- BACKGROUNDPLOT and the plot configuration are restored. PC3/CTB/STB files are never edited. PDF settings modify only the job-owned DSD.

## Existing tools

Bind Xrefs selects attached/overlay references from the active drawing, excluding the host. Resolved selections use true Bind; invalid/missing/unloaded references are reported/skipped. Autodesk determines nested materialization. Native binding has no reliable entity-level progress or safe mid-call cancellation; external DWGs are not overwritten.

Solid Export selects TIN surfaces, vertical definition (depth/fixed elevation/bottom surface), and current/new drawing output. It uses native Civil surface-to-solid APIs; speed versus the native command is not guaranteed. Validate geometry in Civil 3D.

## Build

Install Visual Studio 2022 with .NET desktop development, .NET Framework 4.8 targeting pack, and Civil 3D 2024.

1. Open CivilPro.sln.
2. Civil3DInstallDir defaults to C:\Program Files\Autodesk\AutoCAD 2024; change the MSBuild property if necessary.
3. Build Release / Any CPU. Output: bin\Release\net48\CivilPro.dll.

References (Private / Copy Local = false): AcMgd.dll, AcDbMgd.dll, AcCoreMgd.dll, AcExportLayout.dll, AdWindows.dll, AecBaseMgd.dll and C3D\AeccDbMgd.dll, all installed 2024 versions. Autodesk DLLs are not redistributed.

```powershell
dotnet build CivilPro.sln -c Release
dotnet build CivilPro.sln -c Release -p:Civil3DInstallDir="C:\Program Files\Autodesk\AutoCAD 2024"
dotnet build Tests/CivilPro.Export.Tests.csproj -c Release
./Tests/bin/Release/net48/CivilPro.Export.Tests.exe
dotnet build Tests/UiPreview/CivilPro.UiPreview.csproj -c Release
./Tests/UiPreview/bin/Release/net48/CivilPro.UiPreview.exe Tests/Artifacts
./Tools/Build-CivilProPackage.ps1
```

UI preview uses test doubles, not Autodesk APIs. It renders actual dialog source off screen and checks status/icon visibility; screenshots: Tests/Artifacts.

## Install, update, share

Close Civil 3D normally and save your drawings. Extract **CivilPro.bundle.zip** to:

```text
%APPDATA%\Autodesk\ApplicationPlugins\
  CivilPro.bundle\
    PackageContents.xml
    README.md
    Contents\Windows\CivilPro.dll
    Contents\Windows\Assets\  (icons)
```

Do not nest CivilPro.bundle inside a second CivilPro.bundle. Keep one installed version; back up old packages outside ApplicationPlugins. Startup loading is restricted to Civil 3D 2024. Repeated NETLOAD is not needed when AutoLoader/security policies allow loading. Do not disable SECURELOAD; follow your organization's trusted-location policy. Run RIBBON if the ribbon is hidden.

Safe update helper, in PowerShell 7:

```powershell
./Tools/Install-CivilProBundle.ps1 -PackagePath ./CivilPro.bundle.zip
```

It backs up the old bundle under %LOCALAPPDATA%\CivilPro\Backups, replaces package files and verifies hashes. -WaitForProcessId can wait for an acad PID to exit normally; it never terminates Civil 3D. If local script policy blocks execution, use manual extraction/approved IT workflow, not a global security-policy change.

Share the compiled **CivilPro.bundle.zip** with other Civil 3D 2024 users. They extract to their own ApplicationPlugins folder; Visual Studio/source code is not required. The ZIP includes these instructions.

For manual loading, NETLOAD → bin\Release\net48\CivilPro.dll (or installed DLL), then type the exact command above, without a backslash before underscores. Managed DLLs cannot be unloaded/replaced within a running host: restart after updates. Do not NETLOAD a second version after AutoLoader loads the bundle.

## Folders

Frontend/Commands holds commands/dialogs; Frontend/Ui holds the ribbon; Frontend/Assets holds embedded icons. Backend/Models holds DTOs; Backend/Services holds Autodesk operations and pure safety/DSD helpers. Assets holds masters/prompts (new icon generated with the built-in image tool). Tests is excluded from the plug-in DLL. Tools contains API inspection, resizing, packaging and installation. dist/CivilPro.bundle is deployable; root ZIP is shareable.

## Verification and in-product checklist

Build/tests verify compilation against local Autodesk 2024 references, registration, embedded images, manifest and output/DSD safety. **This change has not been tested inside Civil 3D.** Standalone UI rendering is not an Autodesk integration test.

Use copies before production:

1. Startup: verify all ten ribbon buttons/icons and the shared dialog styling. Contact Info is first and displays the exact email; verify Copy email, Close and Esc. Invoke CIVILPRO_CONTACTINFO, CIVILPRO_DWGPDFEXPORT, CIVILPRO_CTBCREATOR, CIVILPRO_MERGEPIPENETWORKS, CIVILPRO_MERGEPRESSURENETWORKS, CIVILPRO_MERGEALIGNMENTS, CIVILPRO_SPLITPRESSURENETWORKS and CIVILPRO_CONNECTSTRUCTURE directly. Confirm Model Export retains Solid Export, Exports retains DWG/PDF Export and CTB Creator, and Infra Tools contains both network merge tools, MergeAlignments, SplitPressureNetworks and ConnectStructure. Check DPI scaling/minimum size, disabled actions and visible status/ETA.
2. One DWG/two layouts: default export gives two plain DWGs and one two-page PDF. Verify viewport content, clipping, styles, scale and paper.
3. Multiple files/folders/subfolders: layout ordering, duplicate basenames, combined/per-layout PDF, optional Model.
4. Editable mode: selected layouts and 3D Civil objects remain available; reopen in compatible Civil 3D. Check older format/dependencies.
5. XREF attached/overlay/nested: test Bind prefixes, Insert merges, detach/explode and missing/unloaded error reporting.
6. PDF: saved versus named DWG/DWT page setup, A1/A3, orientation, fit, CTB/STB, DPI, font/layer/bookmark options. Compare with native plotting. Test invalid Model setup.
7. Cancellation before/after a job; source hashes/unsaved state unchanged, completed files retained, no partial outputs. Test read-only folder and each collision policy/backup.
8. Bind Xrefs regression: one attached, overlay and nested example; verify true Bind and summary.
9. Solid Export regression: zero/nonzero depth, signed fixed elevation, different source/reference TIN IDs, and current/new-drawing output; active source-file overwrite rejection.
10. MergeAlignments: follow the dedicated checklist above, including source retention and destination dependency review.
11. Manhole Align: invoke CIVILPRO_MANHOLEALIGN and follow the dedicated native acceptance checklist above on a drawing copy. Verify the Infra Tools button/icon, preview and temporary drawing labels before applying.

## Autodesk sources

- [Requested Civil 3D 2020 manual](https://help.autodesk.com/cloudhelp/2020/ENU/Civil3D-UserGuide/files/GUID-61D485EE-F82B-464F-AC54-E4B56445134C.htm).
- [Civil 3D 2024 export interface](https://help.autodesk.com/cloudhelp/2024/ENG/Civil3D-UserGuide/files/GUID-B169346B-CB43-4DF2-B5A2-262440086313.htm).
- [Specialized Civil export settings](https://help.autodesk.com/cloudhelp/2024/ENG/Civil3D-UserGuide/files/GUID-2350AC41-7D21-414C-BFE5-26535133864D.htm).
- [Autodesk .NET publishing guide](https://help.autodesk.com/cloudhelp/2016/ENU/AutoCAD-NET/files/GUID-B08B5173-0C17-4663-BD1C-A40E4C8F3A75.htm).
- [PDF options/font limitations](https://help.autodesk.com/cloudhelp/2024/ENU/AutoCAD-Core/files/GUID-36D8C81E-754F-4C7A-844E-3A5A131801D9.htm).
- [Autodesk developer guidance for DSD PDF settings](https://forums.autodesk.com/t5/net-forum/publish-using-dsddata-to-include-hyperlinks/m-p/9533654/highlight/true).
- [AutoLoader platforms/runtime](https://help.autodesk.com/cloudhelp/2024/ENU/AutoCAD-Customization/files/GUID-1591CA01-EF87-48CD-952B-772FE26037F1.htm).

The AcExportLayout public API/signatures were inspected in installed Autodesk 2024 assemblies. The plug-in does not invoke private Autodesk methods through reflection.

# CivilPro 2.1.2 — selected-item label movement

Label Overlapper now requires selected model objects or individual labels. Only their labels may move; unselected annotations stay fixed obstacles. Select pipes alone, structures alone or mixed objects. Empty selection cancels rather than expanding to the drawing. Close and reopen the tool to change scope. CTB Creator remains hidden from the ribbon.

## CivilPro 2.1.1 — CTB Creator deferred

CTB Creator is removed from the ribbon pending further internal checks before team deployment. Its source, tests, icon and direct testing command are retained for later stages. Other ribbon tools are unchanged.

## CivilPro 2.1.0 — Label Overlapper

New Infra Tools entry **Label Overlapper** (`CIVILPRO_LABELOVERLAPPER`): scan Model-space annotation envelopes, preview before/after proposed label positions and approve checked moves. Includes a colorful embedded icon, Jacobs dialog theme, optional window pin, item progress and approximate ETA. Native Civil 3D behavior requires review on a drawing copy. See [Label Overlapper scope and testing](Docs/Label-Overlapper.md).






