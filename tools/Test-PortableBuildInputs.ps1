#requires -Version 7.2
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PortableBuildInputs.ps1')

$fixtureRoot = Join-Path ([IO.Path]::GetTempPath()) ('tappy-portable-inputs-' + [Guid]::NewGuid().ToString('N'))
$fixtureRoot = [IO.Path]::GetFullPath($fixtureRoot)
New-Item -ItemType Directory -Path $fixtureRoot | Out-Null
$solutionPath = Join-Path $fixtureRoot 'Tappy.slnx'
$passed = 0

function Assert-Throws {
    param([scriptblock] $Action, [string] $ExpectedMessage)
    try { & $Action }
    catch {
        if ($_.Exception.Message -notlike "*$ExpectedMessage*") { throw }
        return
    }
    throw "Expected refusal: $ExpectedMessage"
}

try {
    foreach ($relative in @('src/Tappy.One', 'tests/Tappy.Two', 'tmp/UnrelatedScratch')) {
        $directory = Join-Path $fixtureRoot $relative
        New-Item -ItemType Directory -Path $directory -Force | Out-Null
        [IO.File]::WriteAllText((Join-Path $directory 'project.csproj'), '<Project Sdk="Microsoft.NET.Sdk" />')
        [IO.File]::WriteAllText((Join-Path $directory 'packages.lock.json'), '{"version":1}')
    }
    [IO.File]::WriteAllText($solutionPath, '<Solution><Folder Name="/tests/"><Project Path="tests/Tappy.Two/project.csproj" /></Folder><Project Path="src/Tappy.One/project.csproj" /><Project Path="src/Tappy.One/project.csproj" /></Solution>')
    $entries = @(Get-TappyPackageLockHashes -RepositoryRoot $fixtureRoot -SolutionPath $solutionPath)
    if ($entries.Count -ne 2 -or $entries[0].path -ne 'src/Tappy.One/packages.lock.json' -or
        $entries[1].path -ne 'tests/Tappy.Two/packages.lock.json') {
        throw 'Solution locks must be sorted, deduplicated, and exclude the scratch project.'
    }
    $passed++
    foreach ($entry in $entries) {
        if ($entry.sha256 -ne (Get-FileHash -LiteralPath (Join-Path $fixtureRoot $entry.path) -Algorithm SHA256).Hash) {
            throw 'A lock hash did not match its declared file.'
        }
    }
    $passed++

    [IO.File]::WriteAllText($solutionPath, '<Solution><Project Path="../outside.csproj" /></Solution>')
    Assert-Throws { Get-TappyPackageLockHashes -RepositoryRoot $fixtureRoot -SolutionPath $solutionPath } 'outside the repository'
    $passed++
    [IO.File]::WriteAllText($solutionPath, '<Solution><Project Path="src/Missing/project.csproj" /></Solution>')
    Assert-Throws { Get-TappyPackageLockHashes -RepositoryRoot $fixtureRoot -SolutionPath $solutionPath } 'project is missing'
    $passed++
    New-Item -ItemType Directory -Path (Join-Path $fixtureRoot 'src/NoLock') | Out-Null
    [IO.File]::WriteAllText((Join-Path $fixtureRoot 'src/NoLock/project.csproj'), '<Project />')
    [IO.File]::WriteAllText($solutionPath, '<Solution><Project Path="src/NoLock/project.csproj" /></Solution>')
    Assert-Throws { Get-TappyPackageLockHashes -RepositoryRoot $fixtureRoot -SolutionPath $solutionPath } 'missing its package lock'
    $passed++
    [IO.File]::WriteAllText($solutionPath, '<Solution />')
    Assert-Throws { Get-TappyPackageLockHashes -RepositoryRoot $fixtureRoot -SolutionPath $solutionPath } 'does not declare any projects'
    $passed++
    [IO.File]::WriteAllText($solutionPath, '<Solution><Project /></Solution>')
    Assert-Throws { Get-TappyPackageLockHashes -RepositoryRoot $fixtureRoot -SolutionPath $solutionPath } 'relative path'
    $passed++
    Write-Host "Portable build-input checks: $passed passed."
}
finally {
    $tempPrefix = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
    if (-not $fixtureRoot.StartsWith($tempPrefix, [StringComparison]::OrdinalIgnoreCase) -or
        [IO.Path]::GetFileName($fixtureRoot) -notmatch '^tappy-portable-inputs-[0-9a-f]{32}$') {
        throw 'Refusing cleanup outside the exact generated fixture directory.'
    }
    Remove-Item -LiteralPath $fixtureRoot -Recurse -Force
}
