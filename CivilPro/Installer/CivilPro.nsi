; Built with NSIS 3.12+. All payload paths are generated from a verified bundle.
Unicode true
RequestExecutionLevel user
ManifestDPIAware true
CRCCheck on
SetCompressor /SOLID lzma
!include MUI2.nsh
!include LogicLib.nsh
!include x64.nsh
!include WordFunc.nsh
!include FileFunc.nsh
!ifndef TARGET
  !define TARGET "$APPDATA\Autodesk\ApplicationPlugins\CivilPro.bundle"
  !define TARGET_PARENT "$APPDATA\Autodesk\ApplicationPlugins"
  !define CONTROL "$APPDATA\CivilPro\Installer\Civil3D2024"
  !define REGKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\CivilPro-Civil3D2024"
!endif
Name "CivilPro for Civil 3D 2024"
OutFile "${OUTPUT}"
InstallDir "${TARGET}"
VIProductVersion "${VERSION}.0"
VIAddVersionKey /LANG=1033 "ProductName" "CivilPro for Civil 3D 2024"
VIAddVersionKey /LANG=1033 "CompanyName" "Rajesh Potnuru - Jacobs"
VIAddVersionKey /LANG=1033 "FileDescription" "CivilPro per-user Windows installer"
VIAddVersionKey /LANG=1033 "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=1033 "LegalCopyright" "Rajesh Potnuru - Jacobs"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TEXT "Install CivilPro ${VERSION} for Civil 3D 2024 (64-bit) for this Windows user.$\r$\n$\r$\nSave drawings and close all AutoCAD/Civil 3D sessions first. Existing CivilPro files are backed up outside Autodesk's plug-in folder.$\r$\n$\r$\nThis package does not include Civil 3D 2025/2026 support. It does not change Autodesk loading-security settings."
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TEXT "CivilPro is installed for the current Windows user.$\r$\n$\r$\nOpen Civil 3D 2024 and look for the CivilPro ribbon. Autodesk may ask you to approve this unsigned plug-in under your organization's policy.$\r$\n$\r$\nUninstall using Windows Settings > Apps. Backups are kept in %APPDATA%\CivilPro\Installer\Civil3D2024."
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE English
Var Stage
Var Backup
Var Step
Var LogFile
Var MoveSource
Var MoveTarget

Function MoveDirectory
  StrCpy $5 0
moveRetry:
  System::Call 'kernel32::MoveFileW(w "$MoveSource", w "$MoveTarget") i.r7 ?e'
  Pop $6
  StrCmp $7 0 0 moveDone
  ; A freshly extracted DLL may still be held by a file scanner. Retry only
  ; access/sharing/lock errors, bounded to five seconds; never relax ACLs.
  ${If} $6 != 5
  ${AndIf} $6 != 32
  ${AndIf} $6 != 33
    Goto moveDone
  ${EndIf}
  IntOp $5 $5 + 1
  IntCmp $5 20 moveDone 0 moveDone
  Sleep 250
  Goto moveRetry
moveDone:
FunctionEnd

Function LogStep
  System::Store "F"
  Push $8
  Push $9
  FileOpen $8 "$LogFile" a
  FileSeek $8 0 END
  FileWrite $8 "$Step$\r$\n"
  FileClose $8
  Pop $9
  Pop $8
  System::Store "f"
FunctionEnd

!macro CheckHost PREFIX
Function ${PREFIX}CheckHost
!ifdef ISOLATED_TEST
  ; Only the build script's validated Tests/Artifacts target can define this.
  ; It never accesses an installed Autodesk bundle or production uninstall key.
  Return
!else
  nsExec::ExecToStack '"$SYSDIR\tasklist.exe" /FI "IMAGENAME eq acad.exe" /NH'
  Pop $0
  Pop $1
  ${If} $0 != 0
    StrCpy $Step "Host process check failed. tasklist returned: $0. $1"
!if "${PREFIX}" == ""
    Call LogStep
!endif
    MessageBox MB_OK|MB_ICONSTOP "Cannot check for running AutoCAD/Civil 3D sessions. No files were changed. Close the applications and retry." /SD IDOK
    SetErrorLevel 2
    Quit
  ${EndIf}
  ${If} $1 ${Contains} "acad.exe"
!if "${PREFIX}" == ""
    StrCpy $Step "Blocked: acad.exe is running. Close all CAD sessions and retry."
    Call LogStep
!endif
    MessageBox MB_OK|MB_ICONSTOP "Save your drawings and close every AutoCAD/Civil 3D session, then run this installer again. No files were changed." /SD IDOK
    SetErrorLevel 2
    Quit
  ${EndIf}
!endif
FunctionEnd
!macroend
!insertmacro CheckHost ""
!insertmacro CheckHost "un."

Function .onInit
  SetShellVarContext current
  StrCpy $INSTDIR "${TARGET}"
  StrCpy $LogFile "$TEMP\CivilPro-Civil3D2024-Setup.log"
  StrCpy $Step "CivilPro ${VERSION} installer ${REVISION}. Target: $INSTDIR. Control: ${CONTROL}. User: $PROFILE"
  Call LogStep
  ${IfNot} ${RunningX64}
    StrCpy $Step "Blocked: Windows is not 64-bit."
    Call LogStep
    MessageBox MB_OK|MB_ICONSTOP "CivilPro requires 64-bit Windows." /SD IDOK
    SetErrorLevel 3
    Quit
  ${EndIf}
  SetRegView 64
  ClearErrors
  ReadRegDWORD $0 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
  ; Some enterprise installations expose the framework registration in one view.
  IfErrors 0 frameworkRead
  SetRegView 32
  ReadRegDWORD $0 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
  SetRegView 64
frameworkRead:
  ${If} $0 < 528040
    StrCpy $Step "Blocked: .NET Framework 4.8 registration unavailable. Release value: $0"
    Call LogStep
    MessageBox MB_OK|MB_ICONSTOP "Install Microsoft .NET Framework 4.8 or newer, then retry." /SD IDOK
    SetErrorLevel 3
    Quit
  ${EndIf}
  Call CheckHost
  ; Prevent an old installer from replacing a newer plug-in, including manual installs.
  IfFileExists "$INSTDIR\Contents\Windows\CivilPro.dll" 0 versionDone
  ClearErrors
  GetDLLVersion "$INSTDIR\Contents\Windows\CivilPro.dll" $0 $1
  IfErrors versionDone
  IntOp $2 $0 >> 16
  IntOp $3 $0 & 0xFFFF
  IntOp $4 $1 >> 16
  IntOp $5 $1 & 0xFFFF
  ${VersionCompare} "$2.$3.$4.$5" "${VERSION}.0" $6
  ${If} $6 == 1
    StrCpy $Step "Blocked: a newer DLL is installed ($2.$3.$4.$5)."
    Call LogStep
    MessageBox MB_OK|MB_ICONSTOP "A newer CivilPro DLL is already installed. This installer will not downgrade it." /SD IDOK
    SetErrorLevel 4
    Quit
  ${EndIf}
versionDone:
FunctionEnd

Section "CivilPro" Main
  Call CheckHost
  StrCpy $Step "Create writable installer records folder"
  Call LogStep
  ClearErrors
  CreateDirectory "${CONTROL}"
  IfErrors failed
  ClearErrors
  GetTempFileName $Stage "${CONTROL}"
  IfErrors failed
  Delete "$Stage"
  CreateDirectory "$Stage"
  SetOutPath "$Stage\CivilPro.bundle"
  StrCpy $Step "Extract payload"
  Call LogStep
  !include "Payload.nsh"
  IfErrors failed
  SetOutPath "${CONTROL}"
  StrCpy $Step "Backup existing bundle"
  Call LogStep
  ClearErrors
  ; No recursive deletion: move the complete previous bundle to a unique backup.
  IfFileExists "$INSTDIR\*.*" 0 commit
  GetTempFileName $Backup "${CONTROL}"
  IfErrors failed
  Delete "$Backup"
  StrCpy $MoveSource "$INSTDIR"
  StrCpy $MoveTarget "$Backup"
  Call MoveDirectory
  StrCmp $7 0 failed
  DetailPrint "Previous bundle backup: $Backup"
commit:
  StrCpy $Step "Commit staged bundle"
  Call LogStep
  ; Both paths are fixed at build time, avoiding mutable scratch registers.
  ClearErrors
  CreateDirectory "${TARGET_PARENT}"
  IfErrors restore
  ClearErrors
  ; Explicit Unicode directory move returns a useful Windows error on failure.
  StrCpy $MoveSource "$Stage\CivilPro.bundle"
  StrCpy $MoveTarget "$INSTDIR"
  Call MoveDirectory
  StrCmp $7 0 0 committed
  StrCpy $Step "Commit directory move failed with Windows error $6"
  Goto restore
committed:
  RMDir "$Stage"
  SetOutPath "${CONTROL}"
  ClearErrors
  WriteUninstaller "${CONTROL}\Uninstall.exe"
  IfErrors registrationFailed
  WriteRegStr HKCU "${REGKEY}" "DisplayName" "CivilPro for Civil 3D 2024"
  WriteRegStr HKCU "${REGKEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${REGKEY}" "Publisher" "Rajesh Potnuru - Jacobs"
  WriteRegStr HKCU "${REGKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${REGKEY}" "UninstallString" '$\"${CONTROL}\Uninstall.exe$\"'
  WriteRegStr HKCU "${REGKEY}" "QuietUninstallString" '$\"${CONTROL}\Uninstall.exe$\" /S'
  WriteRegDWORD HKCU "${REGKEY}" "NoModify" 1
  WriteRegDWORD HKCU "${REGKEY}" "NoRepair" 1
  IfErrors registrationFailed
  FileOpen $0 "${CONTROL}\LastInstall.txt" w
  FileWrite $0 "CivilPro ${VERSION}, Civil 3D 2024$\r$\nInstalled: $INSTDIR$\r$\nPrevious bundle backup: $Backup$\r$\n"
  FileClose $0
  StrCpy $Step "SUCCESS. CivilPro ${VERSION} installed. Backup: $Backup. Log: $LogFile"
  Call LogStep
  SetErrorLevel 0
  Goto done
restore:
  StrCmp $Backup "" failed
  StrCpy $MoveSource "$Backup"
  StrCpy $MoveTarget "$INSTDIR"
  Call MoveDirectory
  StrCmp $7 0 0 failed
  StrCpy $Step "$Step. RESTORE FAILED; previous bundle remains at $Backup."
failed:
  StrCpy $Step "FAILED at $Step. Target: $INSTDIR. Stage: $Stage. Backup: $Backup"
  Call LogStep
  FileOpen $0 "${CONTROL}\InstallFailure.txt" w
  FileWrite $0 "Step: $Step$\r$\nTarget: $INSTDIR$\r$\nStage: $Stage$\r$\nBackup: $Backup$\r$\n"
  FileClose $0
  MessageBox MB_OK|MB_ICONSTOP "Installation could not finish. Close CAD applications and check folder permissions.$\r$\nLog: $LogFile$\r$\nStaging: $Stage$\r$\nBackup: $Backup$\r$\nShare the log with support; keep staging/backup folders for recovery." /SD IDOK
  SetErrorLevel 5
  Abort
registrationFailed:
  StrCpy $Step "PARTIAL INSTALL: bundle copied but uninstall registration failed. Target: $INSTDIR. Backup: $Backup"
  Call LogStep
  MessageBox MB_OK|MB_ICONSTOP "The bundle was copied, but uninstall registration failed. Keep this installer and rerun it after checking permissions. Bundle: $INSTDIR; backup: $Backup." /SD IDOK
  SetErrorLevel 6
  Abort
done:
SectionEnd

Function un.onInit
  SetShellVarContext current
  SetRegView 64
  ; Ignore /D= and the uninstaller's own directory; always constrain removal.
  StrCpy $INSTDIR "${TARGET}"
  Call un.CheckHost
FunctionEnd

Section "Uninstall"
  Call un.CheckHost
  SetOutPath "$TEMP"
  ClearErrors
  !include "RemovePayload.nsh"
  IfErrors removeFailed
  ; Empty-directory removal preserves any user-added files and backups.
  DeleteRegKey HKCU "${REGKEY}"
  Delete "${CONTROL}\LastInstall.txt"
  Delete "${CONTROL}\Uninstall.exe"
  RMDir "${CONTROL}"
  SetErrorLevel 0
  Goto unDone
removeFailed:
  MessageBox MB_OK|MB_ICONSTOP "Some plug-in files could not be removed. Close CAD and retry. The uninstall entry has been retained." /SD IDOK
  SetErrorLevel 7
  Abort
unDone:
SectionEnd
