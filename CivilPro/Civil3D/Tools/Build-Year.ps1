param([Parameter(Mandatory=$true)][ValidateSet('2025','2026')][string]$Year,[ValidateSet('Net8','Net10')][string]$Runtime='Net8',[string]$Civil3DInstallDir,[string]$Civil3DReferenceDir,[string]$AecReferenceDir)
$ErrorActionPreference='Stop'
$modernRoot=Split-Path -Parent $PSScriptRoot
$root=Split-Path -Parent $modernRoot
if(-not $Civil3DInstallDir){$Civil3DInstallDir=Join-Path $env:ProgramFiles ('Autodesk\AutoCAD '+$Year)}
if(-not $Civil3DReferenceDir){$Civil3DReferenceDir=Join-Path $Civil3DInstallDir 'C3D'}
if(-not $AecReferenceDir){$AecReferenceDir=$Civil3DInstallDir}
$report=Join-Path $modernRoot ('ReferenceReports\Civil3D-'+$Year+'-'+$Runtime+'.json')
$check=& (Join-Path $PSScriptRoot 'Test-References.ps1') -Year $Year -Runtime $Runtime -Civil3DInstallDir $Civil3DInstallDir -Civil3DReferenceDir $Civil3DReferenceDir -AecReferenceDir $AecReferenceDir -ReportPath $report
if(-not $check.Ready){$check.References|Where-Object Problem|Format-Table Name,Problem,Path -AutoSize|Out-Host;throw ('Matching SDK/reference set unavailable, or runtime mismatch. No DLL/package produced. Report: '+$report)}
$project=Join-Path $modernRoot ($Year+'\CivilPro.Civil3D'+$Year+'.csproj')
dotnet build $project -c Release "-p:Civil3DRuntime=$Runtime" "-p:Civil3DInstallDir=$Civil3DInstallDir" "-p:Civil3DReferenceDir=$Civil3DReferenceDir" "-p:AecReferenceDir=$AecReferenceDir"
if($LASTEXITCODE -ne 0){throw 'Target compilation failed. Do not distribute an older DLL as a newly compatible build.'}
$tfm=if($Runtime -eq 'Net10'){'net10.0-windows'}else{'net8.0-windows'}
$dll=Join-Path $modernRoot ($Year+'\bin\'+$Runtime+'\Release\'+$tfm+'\CivilPro.dll')
if(-not(Test-Path -LiteralPath $dll)){throw 'Expected target DLL was not produced.'}
$bundle=Join-Path $modernRoot ('dist\'+$Year+'-'+$Runtime+'\CivilPro.bundle')
$destination=Join-Path $bundle 'Contents\Windows'
New-Item -ItemType Directory -Force -Path $destination|Out-Null
Copy-Item -LiteralPath $dll -Destination $destination -Force
[xml]$manifest=Get-Content -LiteralPath (Join-Path $root 'PackageContents.xml') -Raw
$requirements=$manifest.ApplicationPackage.Components.RuntimeRequirements
$series=if($Year -eq '2025'){'R25.0'}else{'R25.1'}
$requirements.SeriesMin=$series;$requirements.SeriesMax=$series
$manifest.ApplicationPackage.Components.Description='CivilPro Civil 3D '+$Year+' '+$Runtime+' - native testing required'
$manifest.Save((Join-Path $bundle 'PackageContents.xml'))
Copy-Item -LiteralPath (Join-Path $modernRoot 'README.md') -Destination $bundle -Force
$docs=Join-Path $bundle 'Docs';New-Item -ItemType Directory -Force -Path $docs|Out-Null
Get-ChildItem -LiteralPath (Join-Path $root 'Docs') -File|Copy-Item -Destination $docs -Force
$notices=Join-Path $bundle 'ThirdParty\AcadCtb';New-Item -ItemType Directory -Force -Path $notices|Out-Null
Copy-Item -LiteralPath (Join-Path $root 'ThirdParty\AcadCtb\LICENSE.txt'),(Join-Path $root 'ThirdParty\AcadCtb\ORIGIN.txt') -Destination $notices -Force
$zip=Join-Path (Split-Path -Parent $bundle) ('CivilPro-Civil3D'+$Year+'-'+$Runtime+'-Testing.bundle.zip')
Compress-Archive -LiteralPath $bundle -DestinationPath $zip -Force
'Build/package completed against supplied references; native host validation still required.'
Get-Item -LiteralPath $zip
