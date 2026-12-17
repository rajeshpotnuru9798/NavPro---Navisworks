# Smart Renamer and Batch Parts Swapper — CivilPro 2.9

This testing release is built for Civil 3D 2024. Native name setters and pressure-command interaction require in-host acceptance testing. The installed plug-in is not replaced when the user requests package-only delivery.

## Smart Renamer

Open CivilPro > Smart Tools > Smart Renamer. Command CIVILPRO_SMARTRENAMER; the existing CIVILPRO_SMARTNETWORKRENAMER command remains compatible.

1. Select an object type read from the drawing, or All named Civil objects. Select the desired objects in the list or drawing; unselected objects are retained.
2. Choose Existing object name (default) or Assigned style name. Assigned styles are shown in the source list and preview. An unreadable/unassigned style blocks style-based naming for that object.
3. Enter literal Find and Replace text, with optional case matching, prefix and suffix. Empty Find retains the original base name. Replacement text is literal, not a regular expression.
4. Leave automatic duplicate numbering enabled to append -001, -002, etc. where needed, or disable it to block duplicate proposals. Names are validated conservatively; unsupported punctuation, blank names or leading/trailing whitespace must be corrected.
5. Preview the current/proposed names, object type, assigned style and status. Unchanged, locked, referenced and API-read-only names are not Ready.
6. Check only the desired Ready rows, confirm, and apply. The tool rechecks names against unchecked objects, uses temporary unique names during the transaction, and verifies selected/unselected names and styles before commit. The drawing is not saved automatically.

The inventory scans named model-space Civil objects plus networks, sites, alignments, alignment profiles/sample-line groups and surfaces. COGO points use PointName, not PointNumber or RawDescription. Feature lines may have an empty name before naming. Ordinary AutoCAD lines/solids do not have an individual Civil object name and are not assigned invented names. Styles, layers, block definitions, pressure pipe runs and catalog names are not renamed by this workflow. Some Civil types may reject name changes at runtime; the managed transaction aborts rather than silently reporting success.

IMPORTANT: installed 2024 metadata exposes gravity Part.Name and PressurePart.Name as getter-only overrides. Pipes, structures, pressure pipes, fittings and appurtenances are listed read-only with an explanation. No private API or base-property setter is used to bypass this restriction. Use Civil 3D native part properties for these names. This release therefore does not claim it can rename every drawing entity.

Name uniqueness is checked conservatively by category and known parent scope (network parts, alignment profiles, site feature lines). Native rules remain authoritative. Renaming objects based on their assigned style means copying the style NAME into an object name; it does not evaluate Civil naming templates or restore dynamic parcel-name templates. Native parcels or computed names may have additional restrictions. No geometry or style assignment is deliberately edited.

## Batch Parts Swapper

Open CivilPro > Smart Tools > Batch Parts Swapper.

The Network type list reads actual gravity/pressure network counts from the active drawing. Choose Pipe Networks or Pressure Pipe Networks, an available network, and a compatible part type. Changing these filters removes old incompatible checks. Preview identifies parts outside the chosen network/type. Reference and locked objects are protected.

### Pipe Networks (gravity)

Choose pipe or structure, an available parts list and replacement family/size. Preview and apply checked parts. The existing managed SwapPartFamilyAndSize workflow retains connection checks and protects connected unselected geometry. Native Civil swap/invert semantics apply. A failure aborts the managed batch; no automatic save occurs.

### Pressure Pipe Networks

Choose pressure pipes, fittings or appurtenances from one network. Preview shows Ready for native handoff, not a completed swap. Choose Open Civil 3D Swap Parts. CivilPro highlights the checked parts, closes its dialog and queues Autodesk SwapPressureNetworkParts. If the native command asks for selection again, select/confirm the highlighted parts from that same network and press Enter. Choose the replacement type/family/size in Civil 3D's dialog and confirm there.

The verified installed 2024 public .NET API has no PressurePart.SwapPartSize method. The newer 2026 API documents it, but this does not make that member available in a 2024 assembly. Native assisted handoff uses the supported 2024 command rather than deleting/recreating pressure parts or calling private members. It cannot promise automatic part replacement, exact preselection consumption, rollback across the native command, or a verified completion count. Native Cancel/Undo and design checks are owned by Civil 3D; inspect the result and connected parts before saving. Path-based pressure run dependencies are handled by the native command, not rebuilt by CivilPro.

Official guidance: https://help.autodesk.com/cloudhelp/2024/ENU/Civil3D-UserGuide/files/GUID-0BD38014-05FA-4033-ACF4-9ECC8BCFC642.htm and command reference https://help.autodesk.com/cloudhelp/2023/ENG/Civil3D-UserGuide/files/GUID-A687E84F-4F57-44AA-B203-C8614F32AC1C.htm . Newer API comparison: https://help.autodesk.com/cloudhelp/2026/ENU/Civil3D-API/files/html/f7f8e4a0-5183-efa0-c247-e44390373f98.htm . Public signatures were checked against the local 2024 assemblies.

## Test workbook

Samples/NetworkImport/CivilPro-Network-Import-Test.xlsx contains 8 gravity pipes, 9 shared nodes, 400 m total plan length and two branch joins. XYZ are synthetic centreline coordinates in metres. Review and Read Me tabs explain the sample. The reference 300 mm diameter is informational: the current importer uses one selected catalog pipe size and structure size, not per-row Excel sizes. Its actual reader accepted the workbook; native model creation remains to be tested on a drawing copy.

## Native acceptance checks

- Test existing-name and style-name modes on two surfaces/alignments, prefix/suffix, case matching, unchanged rows and duplicates.
- Confirm filtered/unselected/locked/reference objects retain names; test checking only a subset after preview, stale previews, failure rollback and Undo.
- Confirm COGO point names change without changing point numbers/descriptions; confirm read-only network parts are clearly blocked.
- Test gravity pipe and structure swaps with a valid catalog and shared connections; inspect geometry and undo.
- Test pressure network detection, single-network selection, native handoff, selection confirmation, native Cancel, valid replacement and native Undo. Inspect run/connection/design-check results; no automated native success is asserted.
