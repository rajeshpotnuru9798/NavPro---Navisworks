param(
    [string]$MakeNsis = "$env:LOCALAPPDATA\CivilPro\BuildTools\nsis-3.12\makensis.exe",
    [switch]$SkipBundleBuild,
    [string]$TestRoot,
    [ValidatePattern('^[A-Za-z0-9-]+$')][string]$InstallerRevision = 'R3',
    [switch]$IsolatedLifecycleTest
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $SkipBundleBuild) { & (Join-Path $root 'Tools\Build-CivilProPackage.ps1'); if ($LASTEXITCODE) { throw 'Bundle build failed.' } }
if (-not (Test-Path -LiteralPath $MakeNsis -PathType Leaf)) { throw 'Provide -MakeNsis pointing to NSIS 3.12+ makensis.exe (https://nsis.sourceforge.io/Download).' }
$bundle = Join-Path $root 'dist\CivilPro.bundle'
[xml]$xml = Get-Content (Join-Path $bundle 'PackageContents.xml') -Raw
foreach($attribute in @('ProductCode','UpgradeCode')) {
    $parsed=[guid]::Empty
    if(-not [guid]::TryParse([string]$xml.ApplicationPackage.GetAttribute($attribute),[ref]$parsed) -or $parsed -eq [guid]::Empty){throw "Missing/invalid bundle $attribute; refusing to package."}
}
$version = [string]$xml.ApplicationPackage.AppVersion
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid package version.' }
if ($xml.ApplicationPackage.Components.RuntimeRequirements.SeriesMin -ne 'R24.3' -or $xml.ApplicationPackage.Components.RuntimeRequirements.SeriesMax -ne 'R24.3') { throw 'Installer supports only the verified 2024 package.' }
$dll = Join-Path $bundle 'Contents\Windows\CivilPro.dll'
if ((Get-Item $dll).VersionInfo.FileVersion -ne "$version.0") { throw 'DLL/package version mismatch.' }
$out = Join-Path $root "Shared for Testing\CivilPro-Civil3D2024-$version-Installer-$InstallerRevision"
if ($TestRoot) { $out = Join-Path ([IO.Path]::GetFullPath($TestRoot)) 'Build' }
New-Item -ItemType Directory -Path $out -Force | Out-Null
$files = @(Get-ChildItem $bundle -File -Recurse | Sort-Object FullName)
$payload = [Collections.Generic.List[string]]::new()
$remove = [Collections.Generic.List[string]]::new()
$dirs = [Collections.Generic.HashSet[string]]::new()
foreach ($file in $files) {
    $relative = $file.FullName.Substring($bundle.Length + 1)
    if ($relative -match '["$\r\n]' -or $file.FullName -match '["$\r\n]') { throw 'Unsafe NSIS payload path.' }
    $parent = Split-Path $relative -Parent
    $payload.Add('ClearErrors')
    $payload.Add('SetOutPath "$Stage\CivilPro.bundle' + $(if ($parent) { '\' + $parent }) + '"')
    $payload.Add('IfErrors failed')
    $payload.Add('File "' + $file.FullName + '"')
    $payload.Add('IfErrors failed')
    $remove.Add('Delete "$INSTDIR\' + $relative + '"')
    $remove.Add('IfErrors removeFailed')
    while ($parent) { [void]$dirs.Add($parent); $parent = Split-Path $parent -Parent }
}
foreach ($dir in ($dirs | Sort-Object Length -Descending)) { $remove.Add('RMDir "$INSTDIR\' + $dir + '"'); $remove.Add('ClearErrors') }
$remove.Add('RMDir "$INSTDIR"')
$remove.Add('ClearErrors')
[IO.File]::WriteAllLines((Join-Path $out 'Payload.nsh'), $payload)
[IO.File]::WriteAllLines((Join-Path $out 'RemovePayload.nsh'), $remove)
$exe = Join-Path $out "CivilPro-Civil3D2024-$version-Setup-$InstallerRevision.exe"
$arguments = @('/V2', "/DVERSION=$version", "/DREVISION=$InstallerRevision", "/DOUTPUT=$exe", "/X!addincludedir `"$out`"")
if ($TestRoot) {
    $test = [IO.Path]::GetFullPath($TestRoot).TrimEnd('\')
    $allowed = [IO.Path]::GetFullPath((Join-Path $root 'Tests\Artifacts\Installer-'))
    if (-not $test.StartsWith($allowed, [StringComparison]::OrdinalIgnoreCase) -or $test -match '["$\r\n]') { throw 'TestRoot must be an isolated Tests\Artifacts\Installer-* folder.' }
    $id = Split-Path $test -Leaf
    $arguments += "/DTARGET=$test\Installed\CivilPro.bundle", "/DTARGET_PARENT=$test\Installed", "/DCONTROL=$test\Control", "/DREGKEY=Software\CivilPro\InstallerTests\$id"
}
if ($IsolatedLifecycleTest) {
    if (-not $TestRoot) { throw 'IsolatedLifecycleTest requires a validated TestRoot.' }
    $arguments += '/DISOLATED_TEST'
}
& $MakeNsis @arguments (Join-Path $PSScriptRoot 'CivilPro.nsi')
if ($LASTEXITCODE -ne 0) { throw "NSIS failed: $LASTEXITCODE" }
$hash = (Get-FileHash $exe -Algorithm SHA256).Hash
Set-Content (Join-Path $out 'SHA256.txt') "$hash  $([IO.Path]::GetFileName($exe))"
$manifest = $files | ForEach-Object { [pscustomobject]@{ Path = $_.FullName.Substring($bundle.Length + 1); SHA256 = (Get-FileHash $_.FullName -Algorithm SHA256).Hash } }
$manifest | ConvertTo-Json | Set-Content (Join-Path $out 'Payload-hashes.json')
Copy-Item (Join-Path $PSScriptRoot 'START-HERE-R3.txt') (Join-Path $out 'README.txt') -Force
Write-Output $exe
