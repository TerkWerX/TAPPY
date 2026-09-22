#requires -Version 7.2
[CmdletBinding()]
param()
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'keypad-verification/BundleChecks.ps1')
$fixture = Join-Path ([IO.Path]::GetTempPath()) ('tappy-keypad-kit-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $fixture | Out-Null
$passed = 0
function Assert-Refused {
    param([scriptblock] $Action)
    $refused = $false
    try { & $Action | Out-Null } catch { $refused = $true }
    if (-not $refused) { throw 'Expected invalid bundle/result to be refused.' }
}
try {
    $paths = @('app/Tappy.exe', 'app/ControllerPacks/controller_registry.json',
        'app/ControllerPacks/trusted-publishers.json', 'witness/Tappy.OutputWitness.exe',
        'probe/Tappy.DeviceProbe.exe', 'Tappy.slnx', 'README.md', 'OPERATOR_RUN.md', 'RECORD_TEMPLATE.md')
    foreach ($relative in $paths) {
        $path = Join-Path $fixture $relative
        New-Item -ItemType Directory -Path ([IO.Path]::GetDirectoryName($path)) -Force | Out-Null
        # Deliberately NOT an executable: a successful no-Arm check must never run it.
        [IO.File]::WriteAllText($path, 'inert test fixture')
    }
    foreach ($name in @('BundleChecks.ps1', 'Run-KeypadCheck.ps1')) {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot "keypad-verification/$name") -Destination $fixture
    }
    $source = @{ commit = ('a' * 40); dirty = $false }
    $payload = @($paths | Where-Object { $_.StartsWith('app/') } | ForEach-Object {
        @{ path = $_.Substring(4); bytes = (Get-Item -LiteralPath (Join-Path $fixture $_)).Length; sha256 = (Get-FileHash -LiteralPath (Join-Path $fixture $_)).Hash }
    })
    @{ product = 'Tappy'; source = $source; payload = $payload } | ConvertTo-Json -Depth 8 |
        Set-Content -LiteralPath (Join-Path $fixture 'package-manifest.json')
    $entries = @(Get-ChildItem -LiteralPath $fixture -Recurse -File | ForEach-Object {
        @{ path = [IO.Path]::GetRelativePath($fixture, $_.FullName).Replace('\', '/'); bytes = $_.Length; sha256 = (Get-FileHash -LiteralPath $_.FullName).Hash }
    })
    $manifest = @{ schemaVersion = 1; product = 'Tappy keypad verification'; source = $source; files = $entries }
    $manifestPath = Join-Path $fixture 'bundle-manifest.json'
    $manifest | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $manifestPath
    [void](Assert-TappyVerificationBundle $fixture)
    $passed++
    # Exercise the actual deployed script without arming or bypassing shell policy.
    & (Join-Path $PSHOME 'pwsh.exe') -NoProfile -NonInteractive -File (Join-Path $fixture 'Run-KeypadCheck.ps1')
    if ($LASTEXITCODE -ne 0 -or (Test-Path -LiteralPath (Join-Path $fixture 'artifacts'))) {
        throw 'No-Arm preflight must succeed without launching fixtures or writing evidence.'
    }
    $passed++
    $appFile = Join-Path $fixture 'app/Tappy.exe'
    [IO.File]::AppendAllText($appFile, 'tampered')
    Assert-Refused { Assert-TappyVerificationBundle $fixture }
    [IO.File]::WriteAllText($appFile, 'inert test fixture')
    $passed++
    foreach ($path in @('../outside', '/rooted', 'C:/absolute', 'app/../outside', 'app\\file', 'app//file')) {
        Assert-Refused { Get-TappyBundlePath $fixture $path }
    }
    $passed++
    $manifest.source.dirty = $true
    $manifest | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $manifestPath
    Assert-Refused { Assert-TappyVerificationBundle $fixture }
    $manifest.source.dirty = $false
    $passed++
    $manifest.files = @($entries | Where-Object path -ne 'Tappy.slnx')
    $manifest | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $manifestPath
    Assert-Refused { Assert-TappyVerificationBundle $fixture }
    $passed++
    $manifest.files = @($entries) + @($entries[0])
    $manifest | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $manifestPath
    Assert-Refused { Assert-TappyVerificationBundle $fixture }
    $passed++
    $assertions = @{}
    foreach ($name in @('explicitArmAcknowledged', 'focusedConsoleOnlyAcknowledged', 'noDeviceAttributionAcknowledged',
        'tappyModeSetAcknowledged', 'finiteScenarioCompleted', 'originalKeyDownRequirementSatisfied',
        'originalKeyUpRequirementSatisfied', 'originalRepeatRequirementSatisfied', 'outputTransitionRequirementSatisfied',
        'noUnexpectedOrDuplicateOutputTransitions', 'heldUnplugRequirementSatisfied', 'postConditionWindowRequirementSatisfied',
        'finalOutputReleased', 'noConsoleReaderFault', 'withinHardTimeout', 'consoleCleanupCompleted')) { $assertions[$name] = $true }
    $report = [pscustomobject]@{ schemaVersion = 2; product = 'Tappy'; scenario = 'held-unplug'; outcome = 'Passed'
        evidenceScope = 'focused-console-pass-through-and-output-witness'; deviceSourceAttribution = 'none'; compatibilityTierClaimed = 'none'
        expectedKeys = @{ original = 'NumPad1'; output = 'F24' }; finalState = @{ outputKeyHeld = $false }; assertions = $assertions }
    Assert-TappyWitnessPass $report 'held-unplug' 0
    $passed++
    Assert-Refused { Assert-TappyWitnessPass $report 'basic' 0 }
    Assert-Refused { Assert-TappyWitnessPass $report 'held-unplug' 6 }
    $passed++
    $report.finalState.outputKeyHeld = $true
    Assert-Refused { Assert-TappyWitnessPass $report 'held-unplug' 0 }
    $report.finalState.outputKeyHeld = $false
    $passed++
    $report.assertions.consoleCleanupCompleted = $false
    Assert-Refused { Assert-TappyWitnessPass $report 'held-unplug' 0 }
    $report.assertions.consoleCleanupCompleted = $true
    $passed++
    $report.evidenceScope = 'focused-console-controller-output-witness'
    Assert-Refused { Assert-TappyWitnessPass $report 'held-unplug' 0 }
    $passed++
    Write-Host "Keypad bundle checks: $passed passed. No physical capture or output was started."
}
finally {
    $tempPrefix = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\', '/') + [IO.Path]::DirectorySeparatorChar
    if (-not [IO.Path]::GetFullPath($fixture).StartsWith($tempPrefix, [StringComparison]::OrdinalIgnoreCase) -or
        [IO.Path]::GetFileName($fixture) -notmatch '^tappy-keypad-kit-[0-9a-f]{32}$') { throw 'Refusing unsafe fixture cleanup.' }
    Remove-Item -LiteralPath $fixture -Recurse -Force
}
