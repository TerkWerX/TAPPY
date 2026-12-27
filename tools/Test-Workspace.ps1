#requires -Version 7
$ErrorActionPreference = 'Stop'
$fixture = Join-Path ([IO.Path]::GetTempPath()) "Tappy-workspace-$([guid]::NewGuid())"
$root = Join-Path $fixture 'Tappy'
$backup = Join-Path $fixture 'snapshot'
New-Item -ItemType Directory -Path "$root/device-tabs/device-2" -Force | Out-Null
$file = "$root/device-tabs/device-2/default.tappy.json"
Set-Content -LiteralPath $file 'original'
Set-Content -LiteralPath "$root/device-tabs.json" '[]'
& "$PSScriptRoot/Workspace.ps1" Backup $backup -Root $root
Set-Content -LiteralPath $file 'modified'
& "$PSScriptRoot/Workspace.ps1" Restore $backup -Root $root
if ((Get-Content -LiteralPath $file) -ne 'original') { throw 'Wrong restored profile.' }
if ((Get-Content "$fixture/Tappy.previous-*/device-tabs/device-2/default.tappy.json") -ne 'modified') { throw 'Missing rollback.' }
Set-Content "$backup/data/device-tabs.json" 'changed'
try {
    & "$PSScriptRoot/Workspace.ps1" Restore $backup -Root $root
    throw 'Modified snapshot accepted.'
} catch { if ($_.Exception.Message -ne 'Snapshot verification failed.') { throw } }
'Workspace restore, retained previous version and changed snapshot checks passed.'
