# CivilPro — Civil 3D 2025/2026 build preparation

See the [API documentation review and tool-by-tool migration checklist](API-Review.md), based on the supplied Civ API Docs indexes and corroborating Autodesk references. Release/update-specific additions are tracked as candidates, not claimed as implemented or compiled compatibility.

**Status: target builds are not verified and no 2025/2026 release DLL is supplied.** This laptop has Civil 3D 2024 and AutoCAD 2025, but lacks the full Civil 3D 2025/2026 reference sets. Its 2026 Object Enabler includes AeccDbMgd 13.8 but not AeccPressurePipesMgd; substituting 2024 pressure APIs would not establish compatibility. The existing 2024 package is preserved.

Full Civil 3D installations are **not required on the build laptop**. Matching managed reference assemblies can be provided in organization-approved SDK folders, or a teammate with the corresponding Civil 3D installation can run these builds. Actual host testing is required afterward. Do not redistribute Autodesk assemblies with the plug-in.

## Targets and runtime profiles

| Host | Project | AutoCAD API | Civil API |
| --- | --- | --- | --- |
| Civil 3D 2025 | 2025/CivilPro.Civil3D2025.csproj | 25.0.x | 13.7.x |
| Civil 3D 2026 | 2026/CivilPro.Civil3D2026.csproj | 25.1.x | 13.8.x |

Choose `-Runtime Net8` for original .NET 8 hosts. Autodesk's current guidance identifies Civil 3D **2025.2.6+** and **2026.2.2+** as .NET 10 updates: use `-Runtime Net10` for those hosts and confirm the actual runtime/update. Do not edit host runtime configuration to force compatibility. Net8 projects use .NET 8 SDK/Windows desktop support (VS 2022 17.8+); Net10 projects require a .NET 10 SDK/compatible IDE, or the dotnet CLI. Both profiles are configured, but neither modern Civil API set is complete locally.

## Reference folders

Base directory (usually `C:\Program Files\Autodesk\AutoCAD 2025` or `2026`):

- AcMgd.dll
- AcDbMgd.dll
- AcCoreMgd.dll
- AcExportLayout.dll
- AdWindows.dll

Civil reference directory (normally `<base>\C3D`):

- AeccDbMgd.dll
- AeccPressurePipesMgd.dll

AEC reference directory (normally `<base>`):

- AecBaseMgd.dll

Keep the target release's required transitive managed dependencies alongside those references if the compiler requests them. Use a complete matching SDK/reference set, not only an Object Enabler. The project has explicit reference paths, CopyLocal=false, missing-file guards and Civil/AutoCAD version checks. It never falls back to the installed 2024 APIs.

## Build on a teammate's matching Civil 3D workstation

Extract the complete source handoff into a writable development folder. From its root, run in PowerShell 7:

```powershell
./Civil3D/Tools/Build-Year.ps1 -Year 2025 -Runtime Net8
./Civil3D/Tools/Build-Year.ps1 -Year 2026 -Runtime Net8
# For the corresponding .NET 10-updated hosts, choose Net10 instead.
```

Build only the installed year, not both commands by default. Or compile without either application installed, using approved reference folders:

```powershell
./Civil3D/Tools/Build-Year.ps1 -Year 2026 -Runtime Net10 `
  -Civil3DInstallDir 'D:\AutodeskReferences\Civil2026\AutoCAD' `
  -Civil3DReferenceDir 'D:\AutodeskReferences\Civil2026\C3D' `
  -AecReferenceDir 'D:\AutodeskReferences\Civil2026\AEC'
```

You can first run `Test-References.ps1` with the same parameters and `-ReportPath` to inspect readiness without building or loading Autodesk binaries. The helper reads public assembly identities/runtime JSON only. API changes found by a real target compile may still need fixes; the source handoff is not a promise of a successful modern-target build.

## Packaging and installation after successful target compilation

Build-Year creates a year/profile-specific testing ZIP under `Civil3D/dist/<year>-<profile>` only after reference validation and a successful compiler exit. Its root is CivilPro.bundle; the generated manifest is restricted to Civil3D R25.0 or R25.1. No Autodesk API DLLs are copied. It does not modify the original 2024 package or install anything automatically.

Close the target Civil 3D host before installation. Back up its existing CivilPro.bundle outside ApplicationPlugins, then extract/copy the target bundle into `%APPDATA%\Autodesk\ApplicationPlugins`. A per-year testing package replaces that one per-user CivilPro.bundle: it is not a combined 2024/2025/2026 installer. Do not install it over the working 2024 bundle when you still need 2024. A combined bundle should be assembled only after all desired target builds pass verification; never simply broaden the 2024 manifest range.

The DLL remains unsigned unless approved signing is added. Follow IT policy; do not lower SECURELOAD. Verify NETLOAD/registration, icons/dropdowns, modeless drawing access, Undo/rollback, references, labels, pipe/pressure operations, surfaces, exports, document closing and actual geometry in the target host on drawing copies. Re-run the repository's existing detached checks as regressions, but do not label them native 2025/2026 tests.

Sources: [Autodesk .NET Core migration](https://help.autodesk.com/cloudhelp/2025/ENU/Civil3D-DevGuide/files/GUID-E6657034-71E5-4753-8AFD-139DC612B86D.htm), [2025 library references](https://help.autodesk.com/cloudhelp/2025/ENU/Civil3D-DevGuide/files/GUID-267E68C8-AD2D-4F7F-87DF-831018D56CDB.htm), [current .NET 10 transition](https://www.autodesk.com/support/technical/article/caas/sfdcarticles/sfdcarticles/Civil-3D-Requirements-for-products-affected-by-the-Microsoft-NET-10-transition.html).
