param([string]$OutputPath = (Join-Path $PSScriptRoot 'CivilPro-Diagnostics.txt'))
# Read-only inspection. The only write is the user-requested local diagnostic report.
$ErrorActionPreference = 'Continue'
$lines = [Collections.Generic.List[string]]::new()
$lines.Add('CivilPro / Civil 3D 2024 deployment diagnostic report')
$lines.Add('UTC: ' + [DateTime]::UtcNow.ToString('o'))
$lines.Add('64-bit OS: ' + [Environment]::Is64BitOperatingSystem)
$lines.Add('APPDATA: ' + $env:APPDATA)
$lines.Add('64-bit PowerShell: ' + [Environment]::Is64BitProcess)
foreach ($view in @([Microsoft.Win32.RegistryView]::Registry64,[Microsoft.Win32.RegistryView]::Registry32)) {
    $base = [Microsoft.Win32.RegistryKey]::OpenBaseKey([Microsoft.Win32.RegistryHive]::LocalMachine,$view)
    try {
        $net = $base.OpenSubKey('SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full')
        if ($net) { try { $lines.Add(".NET $view Release: " + $net.GetValue('Release')) } finally { $net.Dispose() } }
        foreach ($release in @('R24.3','R25.1')) {
            $key = $base.OpenSubKey("SOFTWARE\Autodesk\AutoCAD\$release")
            if ($key) {
                try { foreach ($name in $key.GetSubKeyNames()) {
                    $product = $key.OpenSubKey($name)
                    try { $lines.Add("Registered Autodesk $view $release / $name : " + $product.GetValue('ProductName') + ' | ' + $product.GetValue('AcadLocation')) } finally { $product.Dispose() }
                } } finally { $key.Dispose() }
            }
        }
    } catch { $lines.Add("Registry check $view : " + $_.Exception.Message) } finally { $base.Dispose() }
}
$processes = @(Get-Process acad -ErrorAction SilentlyContinue)
$lines.Add('Running acad.exe sessions: ' + $processes.Count)
foreach ($basePath in @((Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins'),(Join-Path $env:ProgramData 'Autodesk\ApplicationPlugins'),(Join-Path $env:ProgramFiles 'Autodesk\ApplicationPlugins'))) {
    $lines.Add('Autodesk scan folder: ' + $basePath)
    foreach ($name in @('CivilPro.bundle','Mytools.bundle')) {
        $bundle = Join-Path $basePath $name
        if (-not (Test-Path -LiteralPath $bundle)) { continue }
        $lines.Add('FOUND: ' + $bundle)
        $manifest = Join-Path $bundle 'PackageContents.xml'
        if (Test-Path -LiteralPath $manifest) {
            try { [xml]$xml = Get-Content -LiteralPath $manifest -Raw; $lines.Add('Manifest: ' + $xml.ApplicationPackage.AppVersion + ' | ProductCode: ' + $xml.ApplicationPackage.ProductCode + ' | ' + $xml.ApplicationPackage.Components.RuntimeRequirements.OuterXml) } catch { $lines.Add('Manifest parse error: ' + $_.Exception.Message) }
        } else { $lines.Add('MISSING PackageContents.xml') }
        $dll = Join-Path $bundle 'Contents\Windows\CivilPro.dll'
        if (Test-Path -LiteralPath $dll) {
            $lines.Add('DLL version: ' + (Get-Item -LiteralPath $dll).VersionInfo.FileVersion)
            $lines.Add('DLL SHA256: ' + (Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash)
            $zone = Get-Content -LiteralPath $dll -Stream Zone.Identifier -ErrorAction SilentlyContinue
            if ($zone) { $lines.Add('DLL download zone: ' + ($zone -join '; ')) }
        } else { $lines.Add('MISSING CivilPro.dll (or legacy Mytools uses another filename)') }
    }
}
$setupLog = Join-Path $env:TEMP 'CivilPro-Civil3D2024-Setup.log'
if (Test-Path -LiteralPath $setupLog) { $lines.Add('--- Recent setup log ---'); foreach ($line in (Get-Content -LiteralPath $setupLog -Tail 70)) { $lines.Add($line) } }
$loadingLog = Join-Path $env:LOCALAPPDATA 'CivilPro\Logs\CivilPro-loading.log'
if (Test-Path -LiteralPath $loadingLog) { $lines.Add('--- Recent add-in loading log ---'); foreach ($line in (Get-Content -LiteralPath $loadingLog -Tail 50)) { $lines.Add($line) } }
$lines.Add('This report does not execute Autodesk APIs or change loading/trust settings.')
$lines | Set-Content -LiteralPath $OutputPath -Encoding UTF8
Write-Output "Diagnostic report: $OutputPath"
