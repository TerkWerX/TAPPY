#requires -Version 7.2

function Get-TappyPackageLockHashes {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)] [string] $RepositoryRoot,
        [Parameter(Mandatory)] [string] $SolutionPath
    )

    $root = [IO.Path]::GetFullPath($RepositoryRoot)
    $prefix = $root.TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
    $solution = [IO.Path]::GetFullPath($SolutionPath)
    if (-not $solution.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'The solution must be inside the repository.'
    }

    # The solution is the build boundary. A recursive repository scan also includes
    # ignored experiments and makes a clean-source manifest depend on local clutter.
    [xml]$definition = [IO.File]::ReadAllText($solution)
    $projects = @($definition.SelectNodes('/Solution//Project'))
    if ($projects.Count -eq 0) {
        throw 'The portable build solution does not declare any projects.'
    }
    $seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    $entries = foreach ($project in $projects) {
        $relative = $project.GetAttribute('Path')
        if ([string]::IsNullOrWhiteSpace($relative) -or [IO.Path]::IsPathRooted($relative)) {
            throw 'Every solution project must have a relative path.'
        }
        $projectPath = [IO.Path]::GetFullPath((Join-Path ([IO.Path]::GetDirectoryName($solution)) $relative))
        if (-not $projectPath.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase) -or
            [IO.Path]::GetExtension($projectPath) -ne '.csproj') {
            throw 'A solution project is outside the repository or is not a C# project.'
        }
        if (-not (Test-Path -LiteralPath $projectPath -PathType Leaf)) {
            throw "Declared solution project is missing: $relative"
        }
        $lockPath = Join-Path ([IO.Path]::GetDirectoryName($projectPath)) 'packages.lock.json'
        if (-not (Test-Path -LiteralPath $lockPath -PathType Leaf)) {
            throw "Declared solution project is missing its package lock: $relative"
        }
        if ($seen.Add($lockPath)) {
            [ordered]@{
                path = [IO.Path]::GetRelativePath($root, $lockPath).Replace('\', '/')
                sha256 = (Get-FileHash -LiteralPath $lockPath -Algorithm SHA256).Hash
            }
        }
    }
    return @($entries | Sort-Object { $_.path })
}
