$ErrorActionPreference='Stop'
$modernRoot=Split-Path -Parent $PSScriptRoot
$root=Split-Path -Parent $modernRoot
$checks=0
function Check([bool]$condition,[string]$message){if(-not $condition){throw $message};$script:checks++;Write-Output ('PASS '+$message)}
foreach($year in @('2025','2026')){
 [xml]$project=Get-Content -LiteralPath (Join-Path $modernRoot ($year+'\CivilPro.Civil3D'+$year+'.csproj')) -Raw
 Check ($project.Project.PropertyGroup.Civil3DYear -eq $year) ('Correct target year '+$year)
 Check ($project.Project.Import.Project -eq '..\CivilPro.Modern.props') ('Shared migration settings '+$year)
}
[xml]$settings=Get-Content -LiteralPath (Join-Path $modernRoot 'CivilPro.Modern.props') -Raw
$frameworks=@($settings.Project.PropertyGroup.TargetFramework | ForEach-Object InnerText)
Check ($frameworks -contains 'net8.0-windows' -and $frameworks -contains 'net10.0-windows') 'Both runtime profiles configured'
$references=@($settings.Project.ItemGroup.Reference)
Check ($references.Count -eq 8) 'All eight Autodesk references declared'
Check (@($references|Where-Object{$_.Private -ne 'false'}).Count -eq 0) 'Autodesk references never copied to output'
$target=$settings.Project.Target|Where-Object Name -eq 'ValidateCivil3DReferenceSet'
Check ($null -ne $target -and @($target.Error).Count -ge 4) 'Missing-file and wrong-version MSBuild guards present'
foreach($include in @($settings.Project.ItemGroup.Compile.Include)){
 $resolved=$include.Replace('$(MSBuildThisFileDirectory)',($modernRoot+'\'))
 $matches=if($resolved.Contains('\**\')){Get-ChildItem -LiteralPath ($resolved.Split(@('\**\'),[StringSplitOptions]::None)[0]) -Filter '*.cs' -File -Recurse}else{Get-ChildItem -Path $resolved -File}
 Check (@($matches).Count -gt 0) ('Source include resolves: '+$include)
}
[xml]$legacy=Get-Content -LiteralPath (Join-Path $root 'CivilPro.csproj') -Raw
Check ($legacy.Project.PropertyGroup.TargetFramework -eq 'net48') 'Original 2024 target remains net48'
[xml]$manifest=Get-Content -LiteralPath (Join-Path $root 'PackageContents.xml') -Raw
Check ($manifest.ApplicationPackage.Components.RuntimeRequirements.SeriesMax -eq 'R24.3') 'Working 2024 manifest has not been broadened'
$oldRoot=Join-Path $env:ProgramFiles 'Autodesk\AutoCAD 2024'
if(Test-Path -LiteralPath (Join-Path $oldRoot 'C3D\AeccDbMgd.dll')){
 $wrong=& (Join-Path $PSScriptRoot 'Test-References.ps1') -Year 2025 -Civil3DInstallDir $oldRoot -Civil3DReferenceDir (Join-Path $oldRoot 'C3D') -AecReferenceDir $oldRoot
 Check (-not $wrong.Ready -and @($wrong.References|Where-Object{$_.Problem -like 'Wrong*'}).Count -ge 4) '2024 APIs rejected for 2025 instead of false compatibility'
}
Write-Output ($checks.ToString()+' build-setup checks passed. No modern-target compilation or native compatibility certified.')
