# One-time, recoverable mechanical rebrand. Does not traverse reparse points,
# external dependencies, user drawings or sibling products.
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if((Split-Path $root -Leaf) -ne 'Mytools'){throw 'Run only from the original Mytools source folder.'}
$backup=Join-Path $env:LOCALAPPDATA ('CivilPro\Backups\Rename-'+[DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')+'-'+[Guid]::NewGuid().ToString('N').Substring(0,8))
New-Item -ItemType Directory -Path $backup -Force | Out-Null
$files=[Collections.Generic.List[IO.FileInfo]]::new()
$generated=[Collections.Generic.List[string]]::new()
function Collect([string]$folder){
 foreach($item in Get-ChildItem -LiteralPath $folder -Force){
  if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){continue}
  if($item.PSIsContainer){
   if($item.Name -in @('.git','.codex','.agents','node_modules')){continue}
   if($item.Name -in @('bin','obj','dist','Artifacts')){$generated.Add($item.FullName);continue}
   Collect $item.FullName
  } elseif($item.Extension -in @('.cs','.csproj','.sln','.ps1','.md','.xml','.config','.xaml','.json') -or $item.Name -eq 'NuGet.Config'){$files.Add($item)}
 }
}
Collect $root
$zip=[IO.Compression.ZipFile]::Open((Join-Path $backup 'Source-before-rename.zip'),[IO.Compression.ZipArchiveMode]::Create)
try{foreach($file in $files){[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$file.FullName,$file.FullName.Substring($root.Length+1))|Out-Null}}finally{$zip.Dispose()}
foreach($file in $files){
 if($file.FullName -eq $PSCommandPath){continue}
 $text=[IO.File]::ReadAllText($file.FullName)
 $updated=$text.Replace('MYTOOLS','CIVILPRO').Replace('MyTools','CivilPro').Replace('Mytools','CivilPro').Replace('mytools','civilpro')
 if($updated -ne $text){[IO.File]::WriteAllText($file.FullName,$updated,[Text.UTF8Encoding]::new($false))}
 $name=$file.Name.Replace('MyTools','CivilPro').Replace('Mytools','CivilPro').Replace('mytools','civilpro')
 if($name -ne $file.Name){Rename-Item -LiteralPath $file.FullName -NewName $name}
}
foreach($path in $generated){
 $resolved=[IO.Path]::GetFullPath($path)
 if(-not $resolved.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Generated path escaped source root.'}
 $relative=$resolved.Substring($root.Length+1);$target=Join-Path $backup ('Generated\'+$relative)
 New-Item -ItemType Directory -Force -Path (Split-Path $target -Parent)|Out-Null
 Move-Item -LiteralPath $resolved -Destination $target
}
$oldZip=Join-Path $root 'Mytools.bundle.zip';if(Test-Path -LiteralPath $oldZip){Move-Item -LiteralPath $oldZip -Destination (Join-Path $backup 'Mytools.bundle.zip')}
'Renamed source files: '+$files.Count
'Recoverable backup: '+$backup
