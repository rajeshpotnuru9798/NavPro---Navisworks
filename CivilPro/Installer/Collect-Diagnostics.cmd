@echo off
setlocal
echo CivilPro diagnostics - read-only inspection with a local text report.
echo No Autodesk security settings will be changed.
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -File "%~dp0Diagnose-CivilPro.ps1"
if errorlevel 1 echo Diagnostics could not run. If company policy blocks PowerShell, send the setup error and log to CAD support instead. Do not change execution policy.
pause
endlocal
