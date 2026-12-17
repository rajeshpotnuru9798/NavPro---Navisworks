param([string]$StatusFile='C:\Users\RAJESHP\01_Software Development\CivilPro-rename-status.json',[ValidateRange(1,30)][int]$WaitMinutes=15)
$ErrorActionPreference='Stop'
$old='C:\Users\RAJESHP\01_Software Development\Mytools'
$new='C:\Users\RAJESHP\01_Software Development\CivilPro'
if([IO.Path]::GetFullPath($old) -ne $old -or [IO.Path]::GetFullPath($new) -ne $new -or (Split-Path $old -Parent) -ne (Split-Path $new -Parent)){throw 'Invalid explicit folder targets'}
function Status($state,$message){[pscustomobject]@{State=$state;Message=$message;Source=$old;Target=$new;TimeUtc=[DateTime]::UtcNow.ToString('o')}|ConvertTo-Json|Set-Content -LiteralPath $StatusFile -Encoding UTF8}
try{
 if((Test-Path -LiteralPath $new) -and -not(Test-Path -LiteralPath $old)){
  if(-not(Test-Path -LiteralPath (Join-Path $new 'CivilPro.sln'))){throw 'Destination is not the expected CivilPro project'}
  Status 'Completed' 'CivilPro source folder already renamed and verified.';exit 0
 }
 Status 'Waiting' 'Close Codex and VS Code fully and do not reopen Mytools. Waiting for the Windows directory lock; no processes will be terminated.'
 $limit=[DateTime]::UtcNow.AddMinutes($WaitMinutes);$renamed=$false
 do {
  if(Test-Path -LiteralPath $new){if(-not(Test-Path -LiteralPath $old) -and (Test-Path -LiteralPath (Join-Path $new 'CivilPro.sln'))){$renamed=$true;break};throw 'Destination already exists; no overwrite permitted'}
  try{Rename-Item -LiteralPath $old -NewName 'CivilPro' -ErrorAction Stop;$renamed=$true}catch{Start-Sleep -Seconds 2}
 }while(-not $renamed -and [DateTime]::UtcNow -lt $limit)
 if(-not $renamed){Status 'Blocked' 'Folder still held open. Close Codex and VS Code fully, then rerun this helper.';exit 1}
 if(-not (Test-Path -LiteralPath (Join-Path $new 'CivilPro.sln'))){throw 'Renamed source missing CivilPro.sln'}
 Status 'Renamed' 'CivilPro source folder renamed successfully; opening its workspace.'
 & 'C:\Users\RAJESHP\AppData\Local\Programs\Microsoft VS Code\bin\code.cmd' --reuse-window (Join-Path $new 'CivilPro.code-workspace')
 Status 'Completed' 'Folder renamed and CivilPro workspace opening requested. CivilPro bundle already installed.'
}catch{Status 'Failed' $_.Exception.Message;throw}
