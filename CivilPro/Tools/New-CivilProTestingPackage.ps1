param([string]$PackagePath, [string]$OutputRoot)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
if(-not $PackagePath){$PackagePath=Join-Path $root 'CivilPro.bundle.zip'}
if(-not $OutputRoot){$OutputRoot=Join-Path $root 'Shared for Testing'}
$package=(Resolve-Path -LiteralPath $PackagePath).Path
Add-Type -AssemblyName System.IO.Compression.FileSystem
$inputZip=[IO.Compression.ZipFile]::OpenRead($package)
try {
    $entry=$inputZip.GetEntry('CivilPro.bundle/PackageContents.xml')
    if(-not $entry){throw 'Bundle archive has no root CivilPro.bundle/PackageContents.xml.'}
    $reader=[IO.StreamReader]::new($entry.Open())
    try{[xml]$manifest=$reader.ReadToEnd()}finally{$reader.Dispose()}
}finally{$inputZip.Dispose()}
$version=[string]$manifest.ApplicationPackage.AppVersion
if($version -notmatch '^\d+\.\d+\.\d+$'){throw 'Unexpected package version.'}
$output=[IO.Path]::GetFullPath($OutputRoot)
$release=Join-Path $output ('CivilPro-'+$version)
$shareZip=Join-Path $output ('CivilPro-'+$version+'-Testing.zip')
if((Test-Path -LiteralPath $release) -or (Test-Path -LiteralPath $shareZip)){throw 'Versioned testing snapshot already exists; not overwriting it.'}
New-Item -ItemType Directory -Path $release -Force | Out-Null
Expand-Archive -LiteralPath $package -DestinationPath $release
$dll=Join-Path $release 'CivilPro.bundle\Contents\Windows\CivilPro.dll'
if((Get-Item -LiteralPath $dll).VersionInfo.FileVersion -ne ($version+'.0')){throw 'Manifest/DLL version mismatch.'}
if(Get-ChildItem -LiteralPath (Join-Path $release 'CivilPro.bundle') -Recurse -File | Where-Object{$_.Name -match '^(AcMgd|AcDbMgd|AcCoreMgd|Aecc.*)\.dll$'}){throw 'Autodesk API DLLs must not be redistributed.'}
$dubai=[TimeZoneInfo]::ConvertTimeFromUtc([DateTime]::UtcNow,[TimeZoneInfo]::FindSystemTimeZoneById('Arabian Standard Time'))
foreach($pair in @(@('Team-Testing-Guide.txt','START HERE.txt'),@('Team-Testing-Checklist.txt','TEST CHECKLIST.txt'))){
    $template=Get-Content -LiteralPath (Join-Path $root ('Docs\'+$pair[0])) -Raw
    $template.Replace('{{VERSION}}',$version).Replace('{{DATE}}',$dubai.ToString('yyyy-MM-dd')) | Set-Content -LiteralPath (Join-Path $release $pair[1]) -Encoding UTF8
}
$notes="CivilPro $version - internal test snapshot`r`nPublisher attribution: Rajesh Potnuru - Jacobs`r`nFocus: Smart Renamer, network-aware gravity/pressure Parts Swapper and Network Import test workbook; also includes NWC Export and prior workflows. See Docs/Workflow-Tools-2.8.md for exact supported scope and limitations.`r`nSee the bundled README and Docs for version history and supported behavior.`r`nBuild/metadata/detached UI and policy checks are not native Civil 3D certification.`r`nThis full bundle contains no drawings, SDK assemblies, source code or installation backups.`r`nThe DLL is unsigned; follow the recipient's IT approval process.`r`n"
Copy-Item -LiteralPath (Join-Path $root 'Tools\Install-CivilProBundle.ps1') -Destination $release
$notes | Set-Content -LiteralPath (Join-Path $release 'RELEASE NOTES.txt') -Encoding UTF8
$files=@(Get-ChildItem -LiteralPath $release -File -Recurse | Sort-Object FullName)
$files | ForEach-Object{(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash+'  '+$_.FullName.Substring($release.Length+1).Replace('\','/')} | Set-Content -LiteralPath (Join-Path $release 'SHA256SUMS.txt') -Encoding UTF8
$payload=@(Get-ChildItem -LiteralPath $release | ForEach-Object FullName)
Compress-Archive -LiteralPath $payload -DestinationPath $shareZip
$archive=[IO.Compression.ZipFile]::OpenRead($shareZip)
$sha=[Security.Cryptography.SHA256]::Create()
try {
    $expected=@(Get-ChildItem -LiteralPath $release -Recurse -File)
    if(@($archive.Entries|Where-Object{$_.Name}).Count -ne $expected.Count){throw 'Testing ZIP file count mismatch.'}
    foreach($file in $expected){
        $entry=$archive.GetEntry($file.FullName.Substring($release.Length+1).Replace('\','/'))
        if(-not $entry){throw 'Testing ZIP entry missing.'}
        $stream=$entry.Open();try{$actual=[BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','')}finally{$stream.Dispose()}
        if($actual -ne (Get-FileHash -LiteralPath $file.FullName).Hash){throw 'Testing ZIP content hash mismatch.'}
    }
}finally{$archive.Dispose();$sha.Dispose()}
(Get-FileHash -LiteralPath $shareZip).Hash+'  '+[IO.Path]::GetFileName($shareZip) | Set-Content -LiteralPath ($shareZip+'.sha256.txt') -Encoding UTF8
"Verified $($expected.Count) archived files. Testing package: $shareZip"
Get-Item -LiteralPath $shareZip





