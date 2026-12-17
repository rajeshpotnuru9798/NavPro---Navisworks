param([switch]$SkipBuild)
$ErrorActionPreference='Stop'
$autoRoot=Split-Path -Parent $PSScriptRoot
$projectRoot=Split-Path -Parent $autoRoot
Push-Location $projectRoot
try {
 if(-not $SkipBuild){
  dotnet build AutoCAD/CivilPro.AutoCAD.sln -c Release
  if($LASTEXITCODE -ne 0){throw 'AutoCAD builds failed.'}
  dotnet build AutoCAD/Tests/CivilPro.AutoCAD.Tests.csproj -c Release
  if($LASTEXITCODE -ne 0){throw 'AutoCAD checks failed to build.'}
  & './AutoCAD/Tests/bin/Release/net8.0-windows/CivilPro.AutoCAD.Tests.exe'
  if($LASTEXITCODE -ne 0){throw 'AutoCAD checks failed.'}
 }
 $bundle=Join-Path $autoRoot 'dist\CivilPro.AutoCAD.bundle'
 foreach($year in @('2024','2025')){
  $framework=if($year -eq '2024'){'net48'}else{'net8.0-windows'}
  $destination=Join-Path $bundle ('Contents\'+$year)
  New-Item -ItemType Directory -Force -Path $destination | Out-Null
  Copy-Item -LiteralPath (Join-Path $autoRoot ($year+'\bin\Release\'+$framework+'\CivilPro.AutoCAD.dll')) -Destination $destination -Force
 }
 Copy-Item -LiteralPath (Join-Path $autoRoot 'PackageContents.xml') -Destination $bundle -Force
 Copy-Item -LiteralPath (Join-Path $autoRoot 'README.md') -Destination $bundle -Force
 $zip=Join-Path $autoRoot 'CivilPro.AutoCAD.bundle.zip'
 Compress-Archive -LiteralPath $bundle -DestinationPath $zip -Force
 Get-Item -LiteralPath $zip
}finally{Pop-Location}
