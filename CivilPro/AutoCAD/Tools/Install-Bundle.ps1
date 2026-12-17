param([Parameter(Mandatory=$true)][string]$PackagePath,[int[]]$WaitForProcessIds=@(),[string]$StatusFile)
$ErrorActionPreference='Stop'
$target=Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins\CivilPro.AutoCAD.bundle'
$backup=$null
function Status([string]$state,[string]$message){
 $value=[pscustomobject]@{State=$state;Message=$message;Target=$target;Backup=$backup;TimeUtc=[DateTime]::UtcNow.ToString('o')}
 if($StatusFile){New-Item -ItemType Directory -Force -Path (Split-Path -Parent $StatusFile)|Out-Null;$value|ConvertTo-Json|Set-Content -LiteralPath $StatusFile -Encoding UTF8}
 $value
}
try {
 $package=(Resolve-Path -LiteralPath $PackagePath).Path
 foreach($processId in $WaitForProcessIds){
  $cadProcess=Get-Process -Id $processId -ErrorAction SilentlyContinue
  if($cadProcess){if($cadProcess.ProcessName -ne 'acad'){throw 'Expected acad process.'};Status 'Waiting' 'Save drawings and close all AutoCAD sessions normally to finish installation.';$cadProcess.WaitForExit()}
 }
 # The manifest targets vanilla AutoCAD, not Civil3D. A confirmed Civil 3D
 # process does not load this separate bundle; leave that session alone.
 foreach($cadProcess in @(Get-Process acad -ErrorAction SilentlyContinue)){
  $details=Get-CimInstance Win32_Process -Filter ("ProcessId="+$cadProcess.Id)
  if(-not $details.CommandLine -or $details.CommandLine -notmatch '/product\s+"?C3D\b'){throw 'A standard or unidentified AutoCAD session is still running. Close it normally and retry.'}
 }
 $staging=Join-Path ([IO.Path]::GetTempPath()) ('CivilPro-AutoCAD-install-'+[Guid]::NewGuid().ToString('N'))
 Expand-Archive -LiteralPath $package -DestinationPath $staging
 $source=Join-Path $staging 'CivilPro.AutoCAD.bundle'
 [xml]$manifest=Get-Content -LiteralPath (Join-Path $source 'PackageContents.xml') -Raw
 if($manifest.ApplicationPackage.Name -ne 'CivilPro AutoCAD'){throw 'Wrong bundle identity.'}
 if(Test-Path -LiteralPath $target){
  $backup=Join-Path $env:LOCALAPPDATA ('CivilPro\Backups\AutoCAD-'+[Guid]::NewGuid().ToString('N'))
  New-Item -ItemType Directory -Force -Path (Split-Path -Parent $backup)|Out-Null
  Copy-Item -LiteralPath $target -Destination $backup -Recurse
 }
 Status 'Installing' 'Installing the separate CivilPro AutoCAD bundle.'
 $files=@(Get-ChildItem -LiteralPath $source -Recurse -File | Sort-Object {if($_.Name -eq 'PackageContents.xml'){1}else{0}})
 foreach($file in $files){
  $destination=Join-Path $target $file.FullName.Substring($source.Length+1)
  New-Item -ItemType Directory -Force -Path (Split-Path -Parent $destination)|Out-Null
  Copy-Item -LiteralPath $file.FullName -Destination $destination -Force
  if((Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath $destination).Hash){throw 'Installed file hash mismatch.'}
 }
 Status 'Installed' ("Installed and verified "+$files.Count+" AutoCAD bundle files. Native testing required.")
}catch{Status 'Failed' $_.Exception.Message;throw}
