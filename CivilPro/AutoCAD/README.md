# CivilPro AutoCAD 1.0.0 — testing build

Standard AutoCAD **2024 and 2025, Windows 64-bit**. This is a separate bundle from CivilPro for Civil 3D. It uses no Aecc/Civil 3D references. Do not NETLOAD the original CivilPro.dll in standard AutoCAD.

| Tool | AutoCAD command |
| --- | --- |
| Bind Xrefs | CIVILPRO_ACAD_BINDXREF |
| Export Queue and Preflight | CIVILPRO_ACAD_EXPORTQUEUE |
| DWG/PDF queue compatibility command | CIVILPRO_ACAD_DWGPDFEXPORT |
| Label Overlapper | CIVILPRO_ACAD_LABELOVERLAPPER |
| Contact Info | CIVILPRO_ACAD_CONTACTINFO |

The **CivilPro AutoCAD** ribbon contains Contact Info, Model Clean, Model Export and Smart Tools. No network merge, TIN solid export, Manhole Align, Civil design review, Civil batch/style annotation or Civil quantity takeoff tools are shown: these require Civil 3D's object model. CTB Creator stays deferred/hidden.

Label Overlapper uses standard model-space **DBText, MText, MLeader text and supported dimension text**. Select categories and checked annotations inside its modeless dialog, preview automatic clearance or exact signed WCS X/Y displacement, then approve checked Ready rows. Unchecked annotations stay fixed. It preserves Z, checks contents/styles, multileader arrow endpoints and known dimension definition points, and uses dedicated text-position setters for leaders/dimensions rather than transforming their geometry. If native dimension-fit settings move geometry with the text, preview aborts instead of changing styles or approving that move. DBText translation preserves justification/alignment through TransformBy. Native behavior still needs host testing. Nested block text/attributes, XREF contents, Civil labels/proxies, block-content multileaders and unrecognized dimension subtypes are unsupported/fixed. The scan is conservative WCS XY bounds, including leaders; not text glyph or leader-crossing precision. Paper-space/viewport layout is outside this version.

The exporter keeps native AutoCAD plot/page setup choices and the two DWG modes: separate plain DWG per layout, or one DWG retaining model and selected layouts. The Civil-only EXPORTC3DDRAWING shortcut is hidden. It does not convert proxy/specialized objects into editable Civil geometry; review object-enabler and external-data fidelity before issuing output.

## Build

Open `AutoCAD/CivilPro.AutoCAD.sln` in Visual Studio 2022. The 2025 target requires VS 2022 17.8+ with the .NET 8 Windows desktop SDK; 2024 requires the .NET Framework 4.8 targeting pack. Or from the repository root:

```
dotnet build AutoCAD/CivilPro.AutoCAD.sln -c Release
dotnet build AutoCAD/Tests/CivilPro.AutoCAD.Tests.csproj -c Release
AutoCAD/Tests/bin/Release/net8.0-windows/CivilPro.AutoCAD.Tests.exe
```

Both projects accept `AutoCADInstallDir` as an MSBuild property. References are CopyLocal=false; never redistribute Autodesk assemblies. 2024 targets net48; 2025 targets net8.0-windows, matching the inspected local R25.0.162 runtime configuration. Autodesk's newer 2025 Update 1.4+ uses .NET 10; that update has not been integration-tested with this build. AutoCAD LT and AutoCAD 2026 are not package targets.

## Install and test

Extract the testing ZIP. With AutoCAD closed, copy **CivilPro.AutoCAD.bundle** into `%APPDATA%\Autodesk\ApplicationPlugins`. Keep `PackageContents.xml` directly under the bundle root. The manifest selects Contents/2024 or Contents/2025 for the corresponding host. The existing CivilPro.bundle is separate and must not be replaced.

Start AutoCAD and look for **CivilPro AutoCAD**. The DLLs are unsigned: follow IT approval/signing requirements; do not lower SECURELOAD. For an IT-approved diagnostic NETLOAD, choose only `Contents/2024/CivilPro.AutoCAD.dll` in 2024 or `Contents/2025/CivilPro.AutoCAD.dll` in 2025. Do not load both in one session. Close the host before replacing a loaded DLL.

Test on drawing copies: aligned/rotated text, MText, multileader arrow attachment, dimension definition points and measurement, protected layers, unchecked annotations, automatic/exact placement, modeless pan/zoom/commands, document switching/closing, native Undo, single/nested XREF bind, and DWG/PDF export with saved setups. Confirm no source DWG is overwritten by export. Check plotting and actual overlaps at the project scale. Compile, metadata and detached UI checks do not establish native AutoCAD correctness.

To uninstall/rollback, close AutoCAD, move only CivilPro.AutoCAD.bundle outside ApplicationPlugins, and restore its prior backup if needed. No drawing changes are undone by removing a plug-in.

References: [Autodesk managed compatibility](https://help.autodesk.com/cloudhelp/2025/ENU/AutoCAD-Customization/files/GUID-A6C680F2-DE2E-418A-A182-E4884073338A.htm), [runtime/platform filtering](https://help.autodesk.com/cloudhelp/2024/ENU/AutoCAD-Customization/files/GUID-1591CA01-EF87-48CD-952B-772FE26037F1.htm).
