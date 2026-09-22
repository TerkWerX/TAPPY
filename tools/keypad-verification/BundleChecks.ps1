# PowerShell 7.2+; functions do not start programs.
Set-StrictMode -Version Latest

function Get-TappyBundlePath {
    param([string] $Root, [string] $Relative)
    if ([string]::IsNullOrWhiteSpace($Relative) -or $Relative.Contains('\') -or
        $Relative.Contains(':') -or $Relative.StartsWith('/') -or
        @($Relative.Split('/') | Where-Object { $_ -in @('', '.', '..') }).Count -gt 0) {
        throw 'Invalid bundle-relative path.'
    }
    $rootPath = [IO.Path]::GetFullPath($Root).TrimEnd('\', '/')
    $path = [IO.Path]::GetFullPath((Join-Path $rootPath $Relative))
    if (-not $path.StartsWith($rootPath + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Bundle path escaped its root.'
    }
    $current = $path
    while ($current.Length -ge $rootPath.Length) {
        if ((Test-Path -LiteralPath $current) -and
            ((Get-Item -LiteralPath $current -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw 'Bundle paths must not contain links or junctions.'
        }
        if ($current -eq $rootPath) { break }
        $current = [IO.Path]::GetDirectoryName($current)
    }
    return $path
}

function Assert-TappyVerificationBundle {
    param([string] $Root)
    $manifestPath = Get-TappyBundlePath $Root 'bundle-manifest.json'
    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    if ($manifest.schemaVersion -ne 1 -or $manifest.product -ne 'Tappy keypad verification' -or
        $manifest.source.commit -notmatch '^[0-9a-f]{40}$' -or $manifest.source.dirty -ne $false) {
        throw 'Bundle manifest must identify a clean Tappy checkpoint.'
    }
    $seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($entry in $manifest.files) {
        if (-not $seen.Add($entry.path) -or $entry.path -eq 'bundle-manifest.json' -or
            $entry.path.StartsWith('artifacts/', [StringComparison]::OrdinalIgnoreCase)) {
            throw 'Duplicate or invalid static bundle entry.'
        }
        $path = Get-TappyBundlePath $Root $entry.path
        if (-not (Test-Path -LiteralPath $path -PathType Leaf) -or
            $entry.sha256 -notmatch '^[0-9a-fA-F]{64}$' -or
            (Get-Item -LiteralPath $path).Length -ne $entry.bytes -or
            (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $entry.sha256) {
            throw "Bundle file missing or changed: $($entry.path)"
        }
    }
    foreach ($required in @('app/Tappy.exe', 'app/ControllerPacks/controller_registry.json',
        'app/ControllerPacks/trusted-publishers.json', 'witness/Tappy.OutputWitness.exe',
        'probe/Tappy.DeviceProbe.exe', 'Tappy.slnx', 'Run-KeypadCheck.ps1', 'BundleChecks.ps1',
        'package-manifest.json', 'README.md', 'OPERATOR_RUN.md', 'RECORD_TEMPLATE.md')) {
        if (-not $seen.Contains($required)) { throw "Required bundle file missing from manifest: $required" }
    }
    $package = Get-Content -LiteralPath (Join-Path $Root 'package-manifest.json') -Raw | ConvertFrom-Json
    if ($package.product -ne 'Tappy' -or $package.source.dirty -ne $false -or
        $package.source.commit -ne $manifest.source.commit) { throw 'App and tools are not from the same clean checkpoint.' }
    foreach ($entry in $package.payload) {
        $file = @($manifest.files | Where-Object path -eq ('app/' + $entry.path))
        if ($file.Count -ne 1 -or $file[0].sha256 -ne $entry.sha256 -or $file[0].bytes -ne $entry.bytes) {
            throw 'App payload differs from its portable manifest.'
        }
    }
    return $manifest
}

function Assert-TappyWitnessPass {
    param($Report, [string] $Scenario, [int] $ExitCode)
    $names = @('explicitArmAcknowledged', 'focusedConsoleOnlyAcknowledged',
        'noDeviceAttributionAcknowledged', 'tappyModeSetAcknowledged', 'finiteScenarioCompleted',
        'originalKeyDownRequirementSatisfied', 'originalKeyUpRequirementSatisfied',
        'originalRepeatRequirementSatisfied', 'outputTransitionRequirementSatisfied',
        'noUnexpectedOrDuplicateOutputTransitions', 'heldUnplugRequirementSatisfied',
        'postConditionWindowRequirementSatisfied', 'finalOutputReleased', 'noConsoleReaderFault',
        'withinHardTimeout', 'consoleCleanupCompleted')
    if ($ExitCode -ne 0 -or $Report.schemaVersion -ne 2 -or $Report.product -ne 'Tappy' -or
        $Report.scenario -ne $Scenario -or $Report.outcome -ne 'Passed' -or
        $Report.evidenceScope -ne 'focused-console-pass-through-and-output-witness' -or
        $Report.deviceSourceAttribution -ne 'none' -or $Report.compatibilityTierClaimed -ne 'none' -or
        $Report.expectedKeys.original -ne 'NumPad1' -or $Report.expectedKeys.output -ne 'F24' -or
        $Report.finalState.outputKeyHeld -ne $false) { throw 'Witness result is not a matching keypad pass.' }
    foreach ($name in $names) {
        if ($Report.assertions.$name -isnot [bool] -or -not $Report.assertions.$name) {
            throw "Witness assertion did not pass: $name"
        }
    }
}
