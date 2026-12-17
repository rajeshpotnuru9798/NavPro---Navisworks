param([Parameter(Mandatory=$true)][ValidateSet('2025','2026')][string]$Year,[ValidateSet('Net8','Net10')][string]$Runtime='Net8',[string]$Civil3DInstallDir,[string]$Civil3DReferenceDir,[string]$AecReferenceDir,[string]$ReportPath)
$ErrorActionPreference='Stop'
if(-not $Civil3DInstallDir){$Civil3DInstallDir=Join-Path $env:ProgramFiles ('Autodesk\AutoCAD '+$Year)}
if(-not $Civil3DReferenceDir){$Civil3DReferenceDir=Join-Path $Civil3DInstallDir 'C3D'}
if(-not $AecReferenceDir){$AecReferenceDir=$Civil3DInstallDir}
$expectedCivil=if($Year -eq '2025'){'13.7'}else{'13.8'}
$expectedCad=if($Year -eq '2025'){'25.0'}else{'25.1'}
$references=@()
foreach($name in @('AcMgd','AcDbMgd','AcCoreMgd','AcExportLayout','AdWindows','AecBaseMgd','AeccDbMgd','AeccPressurePipesMgd')){
 $folder=if($name -like 'Aecc*'){$Civil3DReferenceDir}elseif($name -eq 'AecBaseMgd'){$AecReferenceDir}else{$Civil3DInstallDir}
 $path=Join-Path $folder ($name+'.dll');$problem=$null;$version=$null
 if(-not(Test-Path -LiteralPath $path -PathType Leaf)){$problem='Missing'}
 else{
  try{$version=[Reflection.AssemblyName]::GetAssemblyName($path).Version.ToString()}catch{$problem='Invalid managed assembly'}
  if(-not $problem -and $name -in @('AeccDbMgd','AeccPressurePipesMgd') -and -not $version.StartsWith($expectedCivil+'.')){$problem='Wrong Civil release; expected '+$expectedCivil+'.x'}
  if(-not $problem -and $name -in @('AcMgd','AcDbMgd','AcCoreMgd') -and -not $version.StartsWith($expectedCad+'.')){$problem='Wrong AutoCAD release; expected '+$expectedCad+'.x'}
 }
 $references+=[pscustomobject]@{Name=$name;Path=$path;Version=$version;Problem=$problem}
}
$runtimeFile=Join-Path $Civil3DReferenceDir 'AeccDbMgd.runtimeconfig.json'
$detectedRuntime=$null
if(Test-Path -LiteralPath $runtimeFile){$config=Get-Content -LiteralPath $runtimeFile -Raw|ConvertFrom-Json;$detectedRuntime=$config.runtimeOptions.tfm}
$runtimeMismatch=$detectedRuntime -and (($Runtime -eq 'Net8' -and $detectedRuntime -ne 'net8.0') -or ($Runtime -eq 'Net10' -and $detectedRuntime -ne 'net10.0'))
$report=[pscustomobject]@{Year=$Year;RequestedRuntime=$Runtime;DetectedRuntime=$detectedRuntime;Ready=(@($references|Where-Object Problem).Count -eq 0 -and -not $runtimeMismatch);RuntimeMismatch=[bool]$runtimeMismatch;References=$references;Note='Reference readiness only; no native host compatibility is certified.'}
if($ReportPath){New-Item -ItemType Directory -Force -Path (Split-Path -Parent ([IO.Path]::GetFullPath($ReportPath)))|Out-Null;$report|ConvertTo-Json -Depth 5|Set-Content -LiteralPath $ReportPath -Encoding UTF8}
$report
