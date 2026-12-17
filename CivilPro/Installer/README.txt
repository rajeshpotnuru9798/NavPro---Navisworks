CivilPro 2.5.2 - Windows installer for Civil 3D 2024 (64-bit)
Publisher attribution: Rajesh Potnuru - Jacobs

TEAM TESTING - INSTALL
1. Save drawings and close all AutoCAD/Civil 3D sessions.
2. Run CivilPro-Civil3D2024-2.5.2-Setup.exe as your normal Windows user.
   Administrator access is not required. Do not use another user's admin account.
3. Follow the wizard, then open Civil 3D 2024 and check the CivilPro ribbon.
4. Test tools on a COPY of a drawing first.

Installed bundle: %APPDATA%\Autodesk\ApplicationPlugins\CivilPro.bundle
No repeated NETLOAD should be needed with Autodesk automatic plug-in loading enabled.
If the ribbon is absent, check APPAUTOLOAD and your organization's loading policy
with your CAD administrator. Do not disable SECURELOAD.

This EXE and plug-in are unsigned. Publisher attribution does not establish a
verified digital publisher. Windows/Autodesk may show Unknown Publisher; obtain
IT approval if required. The installer does not install certificates or change
trust/security settings, and contains no Autodesk API DLLs.

UPGRADE / REINSTALL
Run the new installer after closing CAD. The old complete CivilPro.bundle is
moved to a unique backup folder under:
%APPDATA%\CivilPro\Installer\Civil3D2024
LastInstall.txt records the backup location. Newer installed DLLs are not downgraded.
Keep backups outside Autodesk\ApplicationPlugins to avoid duplicate loading.
If a legacy Mytools.bundle exists, ask the CAD administrator to move it outside
ApplicationPlugins before testing to avoid loading the same old tools twice.

UNINSTALL
Close CAD, then Windows Settings > Apps > CivilPro for Civil 3D 2024 > Uninstall.
Only packaged file paths are removed. Backups and user-added files are retained.
Uninstall removes the current installation; it does not restore a previous bundle.
For rollback, close CAD and move the backup CivilPro bundle back to the installed
location (preserve the current bundle elsewhere first).

SCOPE / VERIFICATION
Civil 3D 2024 and .NET Framework 4.8 required. This installer is NOT for Civil 3D
2025/2026 or standard AutoCAD. Those releases require their separate builds.
Compilation and isolated installer checks do not prove native Civil 3D behavior.
Verify ribbon, dialogs, preview and changes on a test drawing in Civil 3D 2024.

BUILD FROM SOURCE
Install/obtain NSIS 3.12+ from https://nsis.sourceforge.io/Download.
Run Installer\Build-Installer.ps1 -MakeNsis <path-to-makensis.exe> using PowerShell.
The script builds the bundle and focused checks before compiling the installer.
-SkipBundleBuild is for an already verified dist\CivilPro.bundle.
-TestRoot is restricted to Tests\Artifacts\Installer-* for isolated lifecycle tests.
The NSIS compiler is a build dependency only, not installed on the recipient PC.
