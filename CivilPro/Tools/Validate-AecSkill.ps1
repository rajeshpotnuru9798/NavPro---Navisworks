param([string]$SkillPath = (Join-Path $env:USERPROFILE '.codex\skills\aec-development-skills'))
$ErrorActionPreference = 'Stop'
# Read-only fallback structure check when the supplied Python validator is
# unavailable. This is NOT a general YAML parser or a behavioral skill test.
$root = (Resolve-Path -LiteralPath $SkillPath).Path
$entry = Get-Content -LiteralPath (Join-Path $root 'SKILL.md') -Raw
if ($entry -notmatch '\A---\r?\n(?<front>[\s\S]*?)\r?\n---\r?\n') { throw 'Missing YAML frontmatter.' }
$front = $Matches.front
if ($front -notmatch '(?m)^name: (?<name>[a-z0-9-]+)\s*$') { throw 'Missing valid skill name.' }
$skillName = $Matches.name.Trim()
if ($skillName -ne 'aec-development-skills' -or $skillName.Length -gt 64 -or $skillName -match '(^-|-$|--)') { throw 'Invalid skill name.' }
if ($front -notmatch '(?m)^description: (?<description>.+)$') { throw 'Missing description.' }
$description = $Matches.description.Trim()
if ($description.Length -gt 1024 -or $description -match '[<>]' -or $description -match '^\[TODO:') { throw 'Invalid description.' }
if ($entry -match '(?m)^\s*\[TODO:') { throw 'Unfinished scaffold.' }
foreach ($link in [regex]::Matches($entry, '\]\((references/[^)]+)\)')) {
    if (-not (Test-Path -LiteralPath (Join-Path $root $link.Groups[1].Value) -PathType Leaf)) { throw ('Missing reference: ' + $link.Groups[1].Value) }
}
$metadata = Get-Content -LiteralPath (Join-Path $root 'agents\openai.yaml') -Raw
if ($metadata -notmatch 'display_name: "AEC Development Skills"' -or
    $metadata -notmatch 'default_prompt: "[^"\r\n]*\$aec-development-skills[^"\r\n]*"' -or
    $metadata -notmatch 'allow_implicit_invocation: true') { throw 'Skill interface metadata does not match the requested skill.' }
'AEC Development Skills: naming, frontmatter fields, scaffold, local links and interface policy checks passed. Python/general YAML/behavioral validation not performed.'
