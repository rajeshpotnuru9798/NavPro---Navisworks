# Civil 3D 2025/2026 API review for CivilPro

Reviewed 30 October 2026. User references: [2025 API index](https://civapidocs.com/2025.htm) and [2026 What's New index](https://civapidocs.com/2026.htm?id=WhatsNew.htm). These are documentation, not a complete downloadable reference-assembly set. Their frame/index pages did not expose all article text to the reader, so the findings below were checked against Autodesk's primary documentation. An unavailable web article is not evidence that an API was removed.

## Findings relevant to the current tools

| Tool / area | Documented release change | Migration decision |
| --- | --- | --- |
| All CivilPro tools | 2025 introduces .NET 8; later serviced hosts move to .NET 10 | Keep separate targets and runtime profiles; confirm the exact target update/reference set. |
| Batch Annotation / Label Overlapper | 2025.2 adds CrossingPipeProfileLabel | Treat profile-view crossing labels separately from the existing model/plan scope; do not assume the current category covers them. |
| Label Overlapper | 2026 documents writable Label.LabelLocation and rejection for pinned labels | Retain the existing placement/pin guards; still verify extents, attachment and Undo in that host. |
| Annotation Assist / Batch Annotation | 2026.1 adds label-style descendant/association APIs | Candidate improvement after SDK verification; retain the existing recursive 2024 path for older hosts. |
| Surface categories / Solid Export | 2026 adds surface origination and partial-reference APIs | Review corridor/grading classification and explicit partial-reference protection before enabling edits. |
| Quantity / pressure tools | 2026.1 adds part-size lookup helpers | Candidate for more reliable catalog identity, with a visible unavailable result; do not assume availability in 2026.0 or 2025. |
| MergeAlignments / ConnectStructure / network split | Changelogs alone do not certify existing overloads or native side effects | Require matching SDK compilation, then geometry, dependency and rollback tests. |

The added 2026.2 channel/pond APIs are outside the existing tool scope. They are not prerequisites for this compatibility work.

## Code review observations

- Existing annotation-style discovery uses ChildrenCount and indexed child styles. It has not been switched to a newer, update-specific descendant API.
- Existing reference guards and LabelLocation placement remain in place. Whether partial-reference handling needs an additional 2026-specific check must be verified against the target SDK and drawings.
- No current service was found editing Surface.Operations; do not introduce that API on referenced surfaces without checking its documented restriction.
- Pressure split/merge and surface-solid APIs still need full target references, including AeccPressurePipesMgd. The local 2026 Object Enabler is not sufficient for the complete product build.
- No production calls were added solely from a new-feature list, and the working 2024 manifest was not broadened.

## Completion gate

1. Supply the matching approved reference set, or build on a teammate's matching Civil 3D workstation.
2. Run Test-References and Build-Year for the exact year/runtime profile.
3. Resolve compiler errors using that release's actual signatures. Only then add release/update-specific adapters as needed.
4. Check registered commands/resources and test drawing copies in the target host, including geometry, labels, partial references, dependencies, native Undo and exports.
5. Publish a version-specific testing bundle only after successful compilation; mark native test results explicitly.

Current status: **2025/2026 projects and source handoff prepared; target compilation and native compatibility remain unverified because the full reference sets are absent.** Fifteen build-setup checks and the original 2024 build passed during preparation. Documentation review does not replace either missing gate.

## Primary Autodesk sources

- [2025 API changes](https://help.autodesk.com/cloudhelp/2025/ENU/Civil3D-DevGuide/files/GUID-6D41D043-4958-40B7-9C7E-45A6D780955B.htm)
- [2026 API changes](https://help.autodesk.com/cloudhelp/2026/ENU/Civil3D-DevGuide/files/GUID-6D41D043-4958-40B7-9C7E-45A6D780955B.htm)
- [2026 LabelLocation](https://help.autodesk.com/cloudhelp/2026/ENU/Civil3D-API/files/html/c21cf97b-aee1-0047-3399-b376796bfbfd.htm)
- [2025 project references](https://help.autodesk.com/cloudhelp/2025/ENU/Civil3D-DevGuide/files/GUID-267E68C8-AD2D-4F7F-87DF-831018D56CDB.htm)
- [Civil 3D .NET 10 transition](https://www.autodesk.com/support/technical/article/caas/sfdcarticles/sfdcarticles/Civil-3D-Requirements-for-products-affected-by-the-Microsoft-NET-10-transition.html)
