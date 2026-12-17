param(
    [Parameter(Mandatory = $true)]
    [string]$PackagePath,
    [string]$TargetBundlePath = (Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins\CivilPro.bundle'),
    [int]$WaitForProcessId = 0,
    [string]$StatusFile
)

$ErrorActionPreference = 'Stop'
$backupPath = $null

function Write-DeploymentStatus([string]$State, [string]$Message) {
    $record = [pscustomobject]@{
        State = $State
        Message = $Message
        Target = $TargetBundlePath
        Backup = $backupPath
        TimeUtc = [DateTime]::UtcNow.ToString('o')
    }
    if ($StatusFile) {
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $StatusFile) | Out-Null
        $record | ConvertTo-Json | Set-Content -LiteralPath $StatusFile -Encoding UTF8
    }
    $record
}

try {
    $packageFile = (Resolve-Path -LiteralPath $PackagePath).Path
    $TargetBundlePath = [System.IO.Path]::GetFullPath($TargetBundlePath)
    if ((Split-Path -Leaf $TargetBundlePath) -ne 'CivilPro.bundle') {
        throw 'The deployment target must be a specific CivilPro.bundle folder.'
    }

    if ($WaitForProcessId -gt 0) {
        $civilProcess = Get-Process -Id $WaitForProcessId -ErrorAction SilentlyContinue
        if ($civilProcess) {
            if ($civilProcess.ProcessName -ne 'acad') { throw 'Only an AutoCAD/Civil 3D process may be awaited.' }
            Write-DeploymentStatus 'Waiting' 'Close Civil 3D normally to finish installing the prepared bundle.'
            # This runs in a hidden helper, never in Civil 3D's UI thread.
            # Waiting preserves save prompts and does not terminate the app.
            $civilProcess.WaitForExit()
            $civilProcess.Dispose()
        }
    }

    $stageFolder = Join-Path ([System.IO.Path]::GetTempPath()) ('CivilPro-install-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $stageFolder | Out-Null
    Expand-Archive -LiteralPath $packageFile -DestinationPath $stageFolder
    $stagedBundle = Join-Path $stageFolder 'CivilPro.bundle'
    $stagedDll = Join-Path $stagedBundle 'Contents\Windows\CivilPro.dll'
    if (-not (Test-Path -LiteralPath $stagedDll)) { throw 'The package is missing CivilPro.dll.' }
    [xml](Get-Content -LiteralPath (Join-Path $stagedBundle 'PackageContents.xml') -Raw) | Out-Null

    # Check the installed DLL before changing any package files.
    $installedDll = Join-Path $TargetBundlePath 'Contents\Windows\CivilPro.dll'
    if (Test-Path -LiteralPath $installedDll) {
        $dllCheck = [System.IO.File]::Open($installedDll, [System.IO.FileMode]::Open,
            [System.IO.FileAccess]::ReadWrite, [System.IO.FileShare]::ReadWrite)
        $dllCheck.Dispose()
    }

    if (Test-Path -LiteralPath $TargetBundlePath) {
        $backupRoot = Join-Path $env:LOCALAPPDATA 'CivilPro\Backups'
        New-Item -ItemType Directory -Force -Path $backupRoot | Out-Null
        $localTime = [System.TimeZoneInfo]::ConvertTimeFromUtc([DateTime]::UtcNow,
            [System.TimeZoneInfo]::FindSystemTimeZoneById('Arabian Standard Time'))
        $backupPath = Join-Path $backupRoot ('CivilPro.bundle-' + $localTime.ToString('yyyyMMdd-HHmmss') + '-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
        Copy-Item -LiteralPath $TargetBundlePath -Destination $backupPath -Recurse
    }

    Write-DeploymentStatus 'Installing' 'Copying and verifying the latest bundle.'
    # Replace the DLL first, then assets, and publish the manifest last.
    $files = @(Get-ChildItem -LiteralPath $stagedBundle -Recurse -File | Sort-Object {
        if ($_.Name -eq 'CivilPro.dll') { 0 }
        elseif ($_.Name -eq 'PackageContents.xml') { 2 }
        else { 1 }
    })
    foreach ($file in $files) {
        $relativePath = $file.FullName.Substring($stagedBundle.Length + 1)
        $installedFile = Join-Path $TargetBundlePath $relativePath
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $installedFile) | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $installedFile -Force
        if ((Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath $installedFile).Hash) {
            throw "Deployment verification failed for $relativePath."
        }
    }

    Write-DeploymentStatus 'Installed' ("Installed and verified {0} package files." -f $files.Count)
}
catch {
    Write-DeploymentStatus 'Failed' $_.Exception.Message
    throw
}
