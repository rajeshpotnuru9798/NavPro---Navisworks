param([Parameter(Mandatory=$true)][string]$PackagePath,[Parameter(Mandatory=$true)][string]$ExpectedSha256,[Parameter(Mandatory=$true)][string]$StatusFile)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
function Status([string]$state,[string]$message){[pscustomobject]@{State=$state;Message=$message;Package=$PackagePath;TimeUtc=[DateTime]::UtcNow.ToString('o')} | ConvertTo-Json | Set-Content -LiteralPath $StatusFile -Encoding UTF8}
try {
    $deadline=[DateTime]::UtcNow.AddHours(2)
    Status 'Waiting' 'Close all AutoCAD/Civil 3D sessions normally; installation waits up to two hours.'
    while(@(Get-Process acad -ErrorAction SilentlyContinue).Count -gt 0){
        if([DateTime]::UtcNow -ge $deadline){Status 'Expired' 'AutoCAD/Civil 3D remained open; nothing was installed.';exit 2}
        Start-Sleep -Seconds 5
    }
    if((Get-FileHash -LiteralPath $PackagePath -Algorithm SHA256).Hash -ne $ExpectedSha256){throw 'Package snapshot hash differs; no installation attempted.'}
    if(@(Get-Process acad -ErrorAction SilentlyContinue).Count -gt 0){throw 'AutoCAD/Civil 3D reopened before installation.'}
    $deployment = @(& (Join-Path $root 'Tools/Install-CivilProBundle.ps1') -PackagePath $PackagePath -StatusFile $StatusFile)
    $installedRecord = $deployment | Where-Object { $_.State -eq 'Installed' } | Select-Object -Last 1
    if (-not $installedRecord) { throw 'Installer did not report successful deployment.' }
    $target=Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins\CivilPro.bundle'
    $staging=Join-Path ([IO.Path]::GetTempPath()) ('CivilPro-verify-'+[guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $staging | Out-Null
    Expand-Archive -LiteralPath $PackagePath -DestinationPath $staging
    $source=Join-Path $staging 'CivilPro.bundle'
    $files=@(Get-ChildItem -LiteralPath $source -Recurse -File)
    foreach($file in $files){$relative=$file.FullName.Substring($source.Length+1);if((Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath (Join-Path $target $relative)).Hash){throw ('Installed verification failed: '+$relative)}}
    [pscustomobject]@{State='Installed';Message="Installed and verified $($files.Count) bundle files.";Package=$PackagePath;Target=$target;Backup=$installedRecord.Backup;TimeUtc=[DateTime]::UtcNow.ToString('o')} | ConvertTo-Json | Set-Content -LiteralPath $StatusFile -Encoding UTF8
} catch {Status 'Failed' $_.Exception.Message;exit 1}
