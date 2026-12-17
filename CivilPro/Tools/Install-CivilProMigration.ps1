param([string]$PackagePath=(Join-Path (Split-Path $PSScriptRoot -Parent) 'CivilPro.bundle.zip'))
$ErrorActionPreference='Stop'
if(Get-Process acad -ErrorAction SilentlyContinue){throw 'Close Civil 3D normally before product migration.'}
$plugins=[IO.Path]::GetFullPath((Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins'))
$target=Join-Path $plugins 'CivilPro.bundle'
& (Join-Path $PSScriptRoot 'Install-CivilProBundle.ps1') -PackagePath $PackagePath -TargetBundlePath $target -StatusFile (Join-Path (Split-Path $PSScriptRoot -Parent) 'dist\installation-status.json')
[xml]$manifest=Get-Content -LiteralPath (Join-Path $target 'PackageContents.xml') -Raw
if($manifest.ApplicationPackage.Name -ne 'CivilPro'){throw 'CivilPro install verification failed; legacy bundle retained.'}
$source=Join-Path (Split-Path $PSScriptRoot -Parent) 'dist\CivilPro.bundle'
foreach($file in Get-ChildItem -LiteralPath $source -Recurse -File){$relative=$file.FullName.Substring($source.Length+1);if((Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath (Join-Path $target $relative)).Hash){throw 'Installed package mismatch; legacy bundle retained.'}}
if(Get-Process acad -ErrorAction SilentlyContinue){throw 'Civil 3D opened; close it before retiring the old bundle.'}
$archive=Join-Path $env:LOCALAPPDATA ('CivilPro\Backups\Legacy-'+[DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')+'-'+[Guid]::NewGuid().ToString('N').Substring(0,8))
New-Item -ItemType Directory -Path $archive -Force|Out-Null
foreach($folder in Get-ChildItem -LiteralPath $plugins -Directory|Where-Object{$_.Name -eq 'Mytools.bundle' -or $_.Name -like 'Mytools.bundle.backup-*'}){
 $resolved=[IO.Path]::GetFullPath($folder.FullName)
 if((Split-Path $resolved -Parent) -ne $plugins){throw 'Legacy path outside explicit plug-in directory.'}
 Move-Item -LiteralPath $resolved -Destination (Join-Path $archive $folder.Name)
}
'CivilPro installed and verified. Legacy bundle/backup folders preserved at: '+$archive
