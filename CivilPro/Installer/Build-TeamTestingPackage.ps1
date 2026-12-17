param([switch]$SkipInstallerBuild)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
if(-not $SkipInstallerBuild){ & (Join-Path $PSScriptRoot 'Build-Installer.ps1') -SkipBundleBuild; if($LASTEXITCODE){throw 'Installer compilation failed'} }
$bundle=Join-Path $root 'dist\CivilPro.bundle'
[xml]$manifest=Get-Content (Join-Path $bundle 'PackageContents.xml') -Raw
$version=[string]$manifest.ApplicationPackage.AppVersion
$out=Join-Path $root "Shared for Testing\CivilPro-$version-Civil3D2024-Team-Testing-R3"
$setup=Join-Path $root "Shared for Testing\CivilPro-Civil3D2024-$version-Installer-R3\CivilPro-Civil3D2024-$version-Setup-R3.exe"
New-Item -ItemType Directory -Path (Join-Path $out 'Manual Install') -Force | Out-Null
Copy-Item -LiteralPath $setup -Destination $out -Force
Copy-Item -LiteralPath $bundle -Destination (Join-Path $out 'Manual Install') -Recurse -Force
foreach($file in @('START-HERE-R3.txt','Diagnose-CivilPro.ps1','Collect-Diagnostics.cmd','Audit-R3.txt','Verification-R3.txt')){Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination $out -Force}
Copy-Item -LiteralPath (Join-Path $root 'Shared for Testing\CivilPro-2.5.2-User-Guide\CivilPro-2.5.2-Team-Testing-User-Guide.pdf') -Destination $out -Force
$payload=@(Get-ChildItem -LiteralPath $bundle -File -Recurse)
foreach($file in $payload){
    $relative=$file.FullName.Substring($bundle.Length+1)
    $copy=Join-Path $out ('Manual Install\CivilPro.bundle\'+$relative)
    if((Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath $copy).Hash){throw "Bundle hash mismatch: $relative"}
}
$hashes=@(Get-ChildItem -LiteralPath $out -Recurse -File | Where-Object Name -ne 'SHA256.txt' | Sort-Object FullName | ForEach-Object {
    (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash+'  '+$_.FullName.Substring($out.Length+1)
})
$hashes | Set-Content -LiteralPath (Join-Path $out 'SHA256.txt') -Encoding UTF8
$zip=$out+'.zip'
Compress-Archive -LiteralPath $out -DestinationPath $zip -Force
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive=[IO.Compression.ZipFile]::OpenRead($zip)
try{
    $entries=@($archive.Entries | Where-Object {-not $_.FullName.EndsWith('/')})
    foreach($entry in $entries){
        $relative=$entry.FullName.Substring($entry.FullName.IndexOf('/')+1)
        $disk=Join-Path $out $relative
        $stream=$entry.Open()
        $sha=[Security.Cryptography.SHA256]::Create()
        try{$hash=[BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','')}finally{$stream.Dispose();$sha.Dispose()}
        if($hash -ne (Get-FileHash -LiteralPath $disk -Algorithm SHA256).Hash){throw "ZIP entry differs: $relative"}
    }
    "Verified $($payload.Count) manual bundle files and $($entries.Count) ZIP entries."
}finally{$archive.Dispose()}
Get-Item -LiteralPath $zip | Select-Object FullName,Length
