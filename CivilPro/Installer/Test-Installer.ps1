param([string]$MakeNsis = "$env:LOCALAPPDATA\CivilPro\BuildTools\nsis-3.12\makensis.exe", [switch]$SkipHostCheckForIsolatedTest)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
[xml]$package = Get-Content (Join-Path $root 'dist\CivilPro.bundle\PackageContents.xml') -Raw
$version = [string]$package.ApplicationPackage.AppVersion
$id = 'Installer-' + [Guid]::NewGuid().ToString('N') + '- Team Test '
$id = $id.TrimEnd() + [char]0x03A9
$test = Join-Path $root "Tests\Artifacts\$id"
& (Join-Path $PSScriptRoot 'Build-Installer.ps1') -MakeNsis $MakeNsis -SkipBundleBuild -TestRoot $test -IsolatedLifecycleTest:$SkipHostCheckForIsolatedTest | Out-Host
$exe = @(Get-ChildItem (Join-Path $test 'Build') -Filter '*Setup*.exe')[0].FullName
$bundle = Join-Path $test 'Installed\CivilPro.bundle'
$control = Join-Path $test 'Control'
$reg = "HKCU:\Software\CivilPro\InstallerTests\$id"
$manifest = Get-Content (Join-Path $test 'Build\Payload-hashes.json') -Raw | ConvertFrom-Json
$checks = [Collections.Generic.List[string]]::new()
function Run-Setup([string]$path) {
    $p = Start-Process -FilePath $path -ArgumentList '/S' -WindowStyle Hidden -PassThru
    if (-not $p.WaitForExit(45000)) { throw "Installer did not exit within 45 seconds (PID $($p.Id)); inspect manually." }
    if ($p.ExitCode -ne 0) { throw "Installer failed: $($p.ExitCode)" }
}
function Check-Bundle([string]$path) {
    foreach ($file in $manifest) {
        if ((Get-FileHash (Join-Path $path $file.Path) -Algorithm SHA256).Hash -ne $file.SHA256) { throw "Payload mismatch: $($file.Path)" }
    }
}
Run-Setup $exe
Check-Bundle $bundle
if ((Get-ItemProperty $reg).DisplayVersion -ne $version) { throw 'Test uninstall registration missing.' }
$checks.Add("PASS isolated install: $($manifest.Count) payload hashes and uninstall registration")
$checks.Add('PASS fresh target parent with spaces and Unicode in deployment paths')
Set-Content (Join-Path $bundle 'User-added-test.txt') 'preserve me'
Run-Setup $exe
Check-Bundle $bundle
$backups = @(Get-ChildItem $control -Directory | Where-Object { Test-Path (Join-Path $_.FullName 'User-added-test.txt') })
if ($backups.Count -ne 1) { throw 'Reinstall backup missing.' }
Check-Bundle $backups[0].FullName
$checks.Add('PASS reinstall: entire previous bundle preserved outside install location')
Set-Content (Join-Path $bundle 'User-added-test.txt') 'retain on uninstall'
Run-Setup (Join-Path $control 'Uninstall.exe')
# NSIS runs an uninstall copy from TEMP. Wait for its registration cleanup, bounded.
$until = [DateTime]::UtcNow.AddSeconds(20)
while ((Test-Path $reg) -and [DateTime]::UtcNow -lt $until) { Start-Sleep -Milliseconds 200 }
if (Test-Path $reg) { throw 'Uninstall registration remains.' }
foreach ($file in $manifest) { if (Test-Path (Join-Path $bundle $file.Path)) { throw "Uninstall left packaged file $($file.Path)" } }
if (-not (Test-Path (Join-Path $bundle 'User-added-test.txt'))) { throw 'Uninstall deleted a user file.' }
Check-Bundle $backups[0].FullName
$checks.Add('PASS uninstall: packaged files and test registration removed; user file and backup retained')
$checks.Add("Isolated lifecycle build used private paths/registry; host-check bypass: $SkipHostCheckForIsolatedTest. Production host guard is unchanged.")
$checks.Add('NOT TESTED: Civil 3D runtime, interactive wizard rendering, downgrade guard on a real newer release.')
$checks | Set-Content (Join-Path $test 'Verification.txt')
$checks
"Evidence retained at: $test"
