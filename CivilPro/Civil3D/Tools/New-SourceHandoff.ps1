param([ValidatePattern('^[A-Za-z0-9-]*$')][string]$Revision='')
$ErrorActionPreference='Stop'
$modernRoot=Split-Path -Parent $PSScriptRoot
$root=Split-Path -Parent $modernRoot
$name='CivilPro-Civil3D-2025-2026-Source-Handoff'
if($Revision){$name+='-'+$Revision}
$output=Join-Path $root 'Shared for Testing'
$release=Join-Path $output $name
$zip=Join-Path $output ($name+'.zip')
if((Test-Path -LiteralPath $release) -or (Test-Path -LiteralPath $zip)){throw 'Source handoff already exists; refusing to overwrite the snapshot.'}
New-Item -ItemType Directory -Path $release -Force|Out-Null
$files=@()
foreach($folder in @('Backend','Frontend','Properties','ThirdParty','Civil3D','Docs','Tests')){
 $files+=Get-ChildItem -LiteralPath (Join-Path $root $folder) -Recurse -File | Where-Object{
  $_.FullName -notmatch '\\(bin|obj|dist|Artifacts|ReferenceReports|WorkbookPreview|JacobsBranding)\\' -and
  $_.Extension -in @('.cs','.csproj','.sln','.props','.targets','.ps1','.md','.txt','.png','.xaml','.xml')
 }
}
foreach($fileName in @('CivilPro.csproj','CivilPro.sln','PackageContents.xml','README.md')){$files+=Get-Item -LiteralPath (Join-Path $root $fileName)}
foreach($file in $files){
 $target=Join-Path $release $file.FullName.Substring($root.Length+1)
 New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force|Out-Null
 Copy-Item -LiteralPath $file.FullName -Destination $target
 if((Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath $target).Hash){throw 'Source snapshot copy mismatch.'}
}
@'
CIVILPRO - CIVIL 3D 2025/2026 SOURCE HANDOFF
This is SOURCE / BUILD PREPARATION, NOT an installable plug-in release.
No 2025/2026 compatible DLL is included or certified.

Read Civil3D/README.md. A teammate can build on a matching Civil 3D machine,
or supply an organization-approved matching SDK/reference folder so the build
laptop does not need either full application installed.

From this extracted root, in PowerShell 7:
  ./Civil3D/Tools/Test-References.ps1 -Year 2025
  ./Civil3D/Tools/Build-Year.ps1 -Year 2025 -Runtime Net8
Use -Year 2026 for 2026. Build only the year whose complete references are
available. For the corresponding .NET 10-updated hosts choose -Runtime Net10.
See the README for explicit external reference-folder parameters.

Local checks: 15 build-setup checks passed. The original 2024 target builds.
Modern builds correctly stop on missing or wrong-version references.
That is not a successful 2025/2026 compilation or a native host test.

After a real target build passes, Build-Year creates a restricted year/runtime
testing bundle. Review every tool on drawing copies in that host before use.
Do not install this source ZIP in ApplicationPlugins or NETLOAD a .cs file.
Do not relabel the existing 2024 DLL as a 2025/2026 build.
Do not overwrite the working 2024 CivilPro.bundle with an unverified package.

This snapshot contains source, assets, notices and detached tests, not Autodesk
reference binaries, project DWGs, installed backups or proprietary fonts.
Its checksums prove file integrity, not signing or native compatibility.
Publisher attribution: Rajesh Potnuru - Jacobs
'@ | Set-Content -LiteralPath (Join-Path $release 'START HERE.txt') -Encoding UTF8
$expected=@(Get-ChildItem -LiteralPath $release -Recurse -File | Sort-Object FullName)
$expected|ForEach-Object{(Get-FileHash -LiteralPath $_.FullName).Hash+'  '+$_.FullName.Substring($release.Length+1).Replace('\','/')}|Set-Content -LiteralPath (Join-Path $release 'SHA256SUMS.txt') -Encoding UTF8
Compress-Archive -LiteralPath @(Get-ChildItem -LiteralPath $release|ForEach-Object FullName) -DestinationPath $zip
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive=[IO.Compression.ZipFile]::OpenRead($zip);$sha=[Security.Cryptography.SHA256]::Create()
try{
 $expected=@(Get-ChildItem -LiteralPath $release -Recurse -File)
 if(@($archive.Entries|Where-Object{$_.Name}).Count -ne $expected.Count){throw 'Handoff ZIP count mismatch.'}
 foreach($file in $expected){
  $entry=$archive.GetEntry($file.FullName.Substring($release.Length+1).Replace('\','/'))
  if(-not $entry){throw 'Handoff ZIP entry missing.'}
  $stream=$entry.Open();try{$hash=[BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','')}finally{$stream.Dispose()}
  if($hash -ne (Get-FileHash -LiteralPath $file.FullName).Hash){throw 'Handoff ZIP hash mismatch.'}
 }
}finally{$archive.Dispose();$sha.Dispose()}
(Get-FileHash -LiteralPath $zip).Hash+'  '+[IO.Path]::GetFileName($zip)|Set-Content -LiteralPath ($zip+'.sha256.txt') -Encoding UTF8
'Verified '+$expected.Count+' source-handoff ZIP entries. Not an installable plug-in.'
Get-Item -LiteralPath $zip
