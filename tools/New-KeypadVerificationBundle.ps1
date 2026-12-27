#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $PackageDirectory,
    [Parameter(Mandatory)] [string] $OutputDirectory
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$commit = (& git -C $repoRoot rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0 -or $commit -notmatch '^[0-9a-f]{40}$') { throw 'A committed source checkpoint is required.' }
$status = @(& git -C $repoRoot status --porcelain)
if ($LASTEXITCODE -ne 0 -or $status.Count -gt 0) { throw 'Verification bundle requires a clean checkout.' }
$manifests = @(Get-ChildItem -LiteralPath $PackageDirectory -File -Filter 'Tappy-*-Portable-x64.manifest.json')
if ($manifests.Count -ne 1) { throw 'Provide a directory containing exactly one audited portable manifest.' }
$package = Get-Content -LiteralPath $manifests[0].FullName -Raw | ConvertFrom-Json
if ($package.product -ne 'Tappy' -or $package.source.commit -ne $commit -or $package.source.dirty -ne $false) {
    throw 'Portable package must match the clean source checkpoint.'
}
if ($package.archive.name -notmatch '^Tappy-[0-9.]+-Portable-x64\.zip$') { throw 'Invalid archive filename.' }
$archivePath = Join-Path $PackageDirectory $package.archive.name
if ((Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash -ne $package.archive.sha256) { throw 'Portable archive hash mismatch.' }
$output = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $output) { throw 'Refusing to overwrite an existing verification bundle.' }
$requiredAppFiles = @('Tappy.exe', 'ControllerPacks/controller_registry.json', 'ControllerPacks/trusted-publishers.json')
$zip = [IO.Compression.ZipFile]::OpenRead($archivePath)
try {
    $names = @($zip.Entries | Where-Object Name | ForEach-Object FullName)
    if ($names.Count -ne 3 -or @($names | Select-Object -Unique).Count -ne 3 -or
        @($names | Where-Object { $_ -notin $requiredAppFiles }).Count -gt 0) { throw 'Unexpected app archive entries.' }
} finally { $zip.Dispose() }
New-Item -ItemType Directory -Path $output | Out-Null
[IO.Compression.ZipFile]::ExtractToDirectory($archivePath, (Join-Path $output 'app'))
foreach ($name in @('Tappy.OutputWitness', 'Tappy.DeviceProbe')) {
    $folder = if ($name -eq 'Tappy.OutputWitness') { 'witness' } else { 'probe' }
    $destination = Join-Path $output $folder
    # Publishing properties belong to the executable projects, not global CLI
    # properties that would change the restore graph of their shared libraries.
    & dotnet publish (Join-Path $repoRoot "tools/$name/$name.csproj") -c Release -p:RestoreLockedMode=true --output $destination
    if ($LASTEXITCODE -ne 0) { throw "Failed to publish $name. Partial local bundle retained; do not use it." }
    $files = @(Get-ChildItem -LiteralPath $destination -Recurse -File)
    if ($files.Count -ne 1 -or $files[0].Name -ne "$name.exe") { throw 'Unexpected diagnostic tool payload.' }
    # Help exits before console capture or descriptor enumeration.
    & (Join-Path $destination "$name.exe") --help
    if ($LASTEXITCODE -ne 0) { throw "Unarmed help failed for $name." }
}
Copy-Item -LiteralPath $manifests[0].FullName -Destination (Join-Path $output 'package-manifest.json')
Copy-Item -LiteralPath (Join-Path $repoRoot 'Tappy.slnx') -Destination $output
foreach ($name in @('BundleChecks.ps1', 'Run-KeypadCheck.ps1')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot "keypad-verification/$name") -Destination $output
}
foreach ($pair in @(
    @('KEYPAD_VERIFICATION_QUICK_START.md', 'README.md'),
    @('FIRST_MILESTONE_OPERATOR_RUN.md', 'OPERATOR_RUN.md'),
    @('FIRST_MILESTONE_RECORD_TEMPLATE.md', 'RECORD_TEMPLATE.md'))) {
    Copy-Item -LiteralPath (Join-Path $repoRoot "docs/$($pair[0])") -Destination (Join-Path $output $pair[1])
}
$status = @(& git -C $repoRoot status --porcelain)
if ($LASTEXITCODE -ne 0 -or $status.Count -gt 0) { throw 'Tool publishing changed the checkpoint. Bundle is not approved.' }
$manifest = [ordered]@{
    schemaVersion = 1; product = 'Tappy keypad verification'; generatedUtc = [DateTimeOffset]::UtcNow.ToString('O')
    source = [ordered]@{ commit = $commit; dirty = $false }
    safety = 'Unsigned local operator kit. No tests armed. No device/profile/driver changes. Not a release or certification.'
    files = @(Get-ChildItem -LiteralPath $output -Recurse -File | Sort-Object FullName | ForEach-Object {
        [ordered]@{ path = [IO.Path]::GetRelativePath($output, $_.FullName).Replace('\', '/'); bytes = $_.Length; sha256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash }
    })
}
$manifest | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $output 'bundle-manifest.json') -Encoding UTF8
& (Join-Path $output 'Run-KeypadCheck.ps1')
if ($LASTEXITCODE -ne 0) { throw 'Bundle integrity preflight failed.' }
Write-Host "Prepared only; no physical test started: $output"
