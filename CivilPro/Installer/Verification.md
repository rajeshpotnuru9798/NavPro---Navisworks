# CivilPro Windows installer verification — 2026-11-01

- CivilPro 2.5.2.0 / Civil 3D 2024 / .NET Framework 4.8 Release build: passed, zero warnings/errors.
- Existing package checks: 592 passed across Label Overlapper, CTB, Manhole Align, Network Insights, Annotation Assist and Batch Annotation. These include detached policy, SDK doubles and managed UI checks; they are not native Civil 3D tests.
- Registration metadata: 33 commands and required embedded resources verified, including legacy aliases.
- NSIS 3.12 compiler archive verified against the SHA-256 published by SourceForge: `56581f90db321581c5381193d796fffcf2d24b2f8fed2160a6c6a3baa67f2c4f`. Portable compiler is a local build tool, not a runtime prerequisite.
- Isolated silent install: all 32 payload hashes matched and test uninstall registration was created.
- Isolated same-version reinstall: complete prior bundle, including a user-added sentinel, retained in a backup outside the install folder.
- Isolated uninstall: 32 packaged files and test registration removed; user-added file and backup retained.
- Production Setup.exe compiled from the same source with production paths. Its SHA-256 is in `SHA256.txt`.
- Production installation was not run or changed by the installer lifecycle test. No CAD applications were terminated, drawings saved or trust settings changed.

Unverified: native Civil 3D integration, interactive wizard rendering, running-host rejection and downgrade blocking against an actual newer release. The latter guards are implemented but were not exercised in these lifecycle tests. No Civil 3D 2025/2026 binary is included.

Source changes: `CivilPro.csproj` excludes exported source snapshots in `Shared for Testing` and installer sources from its default compile glob. `Installer/CivilPro.nsi`, `Build-Installer.ps1`, `Test-Installer.ps1` and `README.txt` define packaging and reproducible isolated checks.

Compiler reference: https://nsis.sourceforge.io/Docs/Chapter4.html
Archive reference: https://sourceforge.net/projects/nsis/files/NSIS%203/3.12/nsis-3.12.zip/download
