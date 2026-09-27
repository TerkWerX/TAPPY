#requires -Version 7.2
[CmdletBinding()]
param(
    [ValidateSet('rehearsal', 'basic', 'emergency-stop', 'held-unplug')]
    [string] $Scenario = 'rehearsal',
    [switch] $Arm
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'BundleChecks.ps1')
$bundle = Assert-TappyVerificationBundle -Root $PSScriptRoot
Write-Host "Verified local candidate: $($bundle.source.commit)"
if (-not $Arm) {
    Write-Host 'Integrity check only. No application, probe, or input capture was started.'
    Write-Host 'Read README.md. Physical checks require -Arm and a separate READY acknowledgement.'
    exit 0
}
if ([Console]::IsInputRedirected) { throw 'An attended interactive console is required.' }
$appPath = Get-TappyBundlePath $PSScriptRoot 'app/Tappy.exe'
$apps = @(Get-Process -Name Tappy -ErrorAction SilentlyContinue)
if ($apps.Count -ne 1 -or $apps[0].Path -ne $appPath) {
    throw 'Open this bundle app/Tappy.exe manually and close other Tappy instances using their tray Exit command.'
}
$mode = if ($Scenario -eq 'rehearsal') { 'ON (checked)' } else { 'OFF (unchecked)' }
Write-Host ''
Write-Host 'ATTENDED TARGUS / KEYPAD CHECK - not a G13 test or driver certification.'
Write-Host 'Confirm the intended spare keypad, protect the typing keyboard, and use Num Lock ON.'
Write-Host 'The selected NumPad1 control must HOLD F24 UNTIL RELEASE. Preserve the original assignment.'
Write-Host "Manually set Rehearsal $mode. Release all controls and keep THIS console focused."
Write-Host 'Close this window if not ready. Ctrl+C aborts capture; it does NOT release Tappy output.'
Write-Host 'If output sticks, use Ctrl+Shift+Backspace or the mouse/tray Emergency stop.'
if ($Scenario -eq 'emergency-stop') {
    Write-Host 'PREREQUISITE: the separate Rehearsal-on/no-held-keys shortcut check must already have passed. If not, close this console and do that first.'
    Write-Host 'SPECIAL ORDER: hold keypad 1 through repeat, then use Ctrl+Shift+Backspace on the primary keyboard BEFORE releasing keypad 1.'
    Write-Host 'Record that ordering in the manual record; the basic witness cannot prove which emergency control you used.'
}
if ($Scenario -eq 'held-unplug') {
    Write-Host 'Wait for the unplug instruction. Unplug that pad while holding 1; keep it held until the result appears.'
}
if ((Read-Host 'Type READY only after checking all prerequisites') -cne 'READY') {
    Write-Host 'Not armed. No witness was started.'
    exit 2
}
# Revalidate after the operator pause. Hash checks detect changes, not authenticity.
$bundle = Assert-TappyVerificationBundle -Root $PSScriptRoot
$currentApps = @(Get-Process -Name Tappy -ErrorAction SilentlyContinue)
if ($currentApps.Count -ne 1 -or $currentApps[0].Id -ne $apps[0].Id -or $currentApps[0].Path -ne $appPath -or
    @(Get-Process -Name 'Tappy.OutputWitness' -ErrorAction SilentlyContinue).Count -gt 0) {
    throw 'Tappy changed or another witness is running. Nothing was armed; review the setup again.'
}
$witnessScenario = if ($Scenario -eq 'emergency-stop') { 'basic' } else { $Scenario }
$witnessPath = Get-TappyBundlePath $PSScriptRoot 'witness/Tappy.OutputWitness.exe'
$hilRoot = Get-TappyBundlePath $PSScriptRoot 'artifacts/hil'
$before = @(if (Test-Path -LiteralPath $hilRoot) {
    Get-ChildItem -LiteralPath $hilRoot -Recurse -File -Filter 'output-witness.tappy-hil.json' | ForEach-Object FullName
})
$runId = [Guid]::NewGuid().ToString('N')
$resultDirectory = Get-TappyBundlePath $PSScriptRoot "artifacts/operator-runs/$runId"
New-Item -ItemType Directory -Path $resultDirectory -Force | Out-Null
$summary = [ordered]@{
    schemaVersion = 1; product = 'Tappy keypad launcher'; runId = $runId
    startedUtc = [DateTimeOffset]::UtcNow.ToString('O'); finishedUtc = $null
    sourceCommit = $bundle.source.commit
    bundleManifestSha256 = (Get-FileHash -LiteralPath (Join-Path $PSScriptRoot 'bundle-manifest.json') -Algorithm SHA256).Hash
    appSha256 = (Get-FileHash -LiteralPath $appPath -Algorithm SHA256).Hash
    witnessSha256 = (Get-FileHash -LiteralPath $witnessPath -Algorithm SHA256).Hash
    check = $Scenario; witnessScenario = $witnessScenario; exitCode = $null
    outcome = 'InterruptedOrIncomplete'; evidence = @()
    operatorReadyAcknowledged = $true; physicalSourceIndependentlyVerified = $false
    manualRecordStillRequired = $true
}
$resultPath = Join-Path $resultDirectory 'launch-result.json'
$summary | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $resultPath -Encoding UTF8
$launcherCode = 1
Push-Location -LiteralPath $PSScriptRoot
try {
    & $witnessPath --arm --ack-focused-console-only --ack-no-device-attribution --ack-tappy-mode-set --scenario $witnessScenario --original-key NumPad1 --output-key F24 --timeout-seconds 300
    $summary.exitCode = $LASTEXITCODE
    $reports = @(if (Test-Path -LiteralPath $hilRoot) {
        Get-ChildItem -LiteralPath $hilRoot -Recurse -File -Filter 'output-witness.tappy-hil.json' |
            Where-Object { $_.FullName -notin $before }
    })
    $summary.evidence = @($reports | ForEach-Object {
        [ordered]@{ path = $_.FullName.Substring($PSScriptRoot.Length + 1).Replace('\', '/'); sha256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash }
    })
    if ($reports.Count -ne 1) { throw 'Exactly one new aggregate witness report was expected.' }
    $report = Get-Content -LiteralPath $reports[0].FullName -Raw | ConvertFrom-Json
    $summary.outcome = $report.outcome
    Assert-TappyWitnessPass -Report $report -Scenario $witnessScenario -ExitCode $summary.exitCode
    $launcherCode = 0
}
catch {
    $summary.outcome = 'NotPassedOrEvidenceInvalid'
    Write-Warning 'The check did not produce one validated passing result. Preserve the evidence; do not continue to normal output.'
}
finally {
    Pop-Location
    $summary.finishedUtc = [DateTimeOffset]::UtcNow.ToString('O')
    $summary | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $resultPath -Encoding UTF8
    Write-Host ''
    Write-Host "Witness exit code: $($summary.exitCode); launcher validation: $launcherCode"
    Write-Host "Saved result: artifacts/operator-runs/$runId/launch-result.json"
    Write-Host 'Restore Rehearsal ON; if output is held, use Emergency stop. Record the physical observations separately.'
}
[void](Read-Host 'Result is saved. Press Enter when ready to close this check')
exit $launcherCode
