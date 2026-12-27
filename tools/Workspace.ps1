#requires -Version 7
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Backup','Restore')][string]$Operation,
    [Parameter(Mandatory)][string]$Snapshot,
    [string]$Root = (Join-Path $env:LOCALAPPDATA 'Tappy')
)
$ErrorActionPreference = 'Stop'
$Root = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath($Root))
$Snapshot = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath($Snapshot))
if ((Split-Path $Root -Leaf) -ne 'Tappy' -or
    ($Snapshot + '\').StartsWith($Root + '\',[StringComparison]::OrdinalIgnoreCase) -or
    ($Root + '\').StartsWith($Snapshot + '\',[StringComparison]::OrdinalIgnoreCase)) {
    throw 'Use a separate snapshot folder outside the Tappy workspace.'
}
function Assert-TappyClosed {
    if (Get-Process -Name Tappy -ErrorAction SilentlyContinue) { throw 'Exit Tappy including the notification area first.' }
}
function Get-TappyManifest([string]$Folder) {
    $directory = Get-Item -LiteralPath $Folder -Force
    if (!$directory.PSIsContainer -or ($directory.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Expected a regular folder.' }
    $files = Get-ChildItem -LiteralPath $Folder -Force -Recurse | Sort-Object FullName
    foreach ($item in $files) {
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Linked entries are unsupported.' }
        if (!$item.PSIsContainer) {
            $hash = (Get-FileHash -LiteralPath $item.FullName -Algorithm SHA256).Hash
            "$hash $([IO.Path]::GetRelativePath($Folder,$item.FullName))"
        }
    }
}
Assert-TappyClosed
if ($Operation -eq 'Backup') {
    $manifest = @(Get-TappyManifest $Root)
    if (!$manifest.Count) { throw 'Workspace is empty.' }
    New-Item -Path $Snapshot -ItemType Directory | Out-Null
    $data = Join-Path $Snapshot 'data'
    Copy-Item -LiteralPath $Root -Destination $data -Recurse -Force
    if (Compare-Object $manifest @(Get-TappyManifest $data) -CaseSensitive) { throw 'Backup verification failed.' }
    $manifest | Set-Content -LiteralPath (Join-Path $Snapshot 'Tappy.sha256') -Encoding utf8
    "Verified $($manifest.Count) files in $Snapshot"
    return
}
$data = Join-Path $Snapshot 'data'
$manifest = @(Get-Content -LiteralPath (Join-Path $Snapshot 'Tappy.sha256'))
if (!$manifest.Count -or (Compare-Object $manifest @(Get-TappyManifest $data) -CaseSensitive)) { throw 'Snapshot verification failed.' }
$stage = "$Root.restore-$([guid]::NewGuid())"
$previous = "$Root.previous-$([guid]::NewGuid())"
Copy-Item -LiteralPath $data -Destination $stage -Force -Recurse
if (Compare-Object $manifest @(Get-TappyManifest $stage) -CaseSensitive) { throw 'Restore verification failed.' }
Assert-TappyClosed
if (Test-Path -LiteralPath $Root) {
    [void](Get-TappyManifest $Root)
    [IO.Directory]::Move($Root,$previous)
    "Previous workspace retained at $previous"
}
try { [IO.Directory]::Move($stage,$Root) }
catch {
    if ([IO.Directory]::Exists($previous) -and ![IO.Directory]::Exists($Root)) { [IO.Directory]::Move($previous,$Root) }
    throw
}
"Restored $($manifest.Count) verified files. Review mappings in Rehearsal."
