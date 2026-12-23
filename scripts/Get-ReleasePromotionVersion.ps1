[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $TargetVersion,
    [string] $GitRef = $env:GITHUB_REF
)

$ErrorActionPreference = 'Stop'

if ($GitRef -ne 'refs/heads/main') {
    return
}

$stableTag = "v$TargetVersion"
$existingTag = git tag --list $stableTag
if ($LASTEXITCODE -ne 0) { throw 'Failed to inspect stable release tags.' }
if ($existingTag) { return }

$parents = (git rev-list --parents -n 1 HEAD).Split(' ')
if ($LASTEXITCODE -ne 0) { throw 'Failed to inspect release merge parents.' }
if ($parents.Count -lt 3) { return }

$betaPattern = "^$([regex]::Escape($stableTag))-beta\.[1-9][0-9]*$"
$betaTags = git tag --merged HEAD --list "$stableTag-beta.*" --sort=-version:refname
if ($LASTEXITCODE -ne 0) { throw 'Failed to inspect beta release tags.' }

$betaTag = $betaTags | Where-Object { $_ -match $betaPattern } | Select-Object -First 1
if (-not $betaTag) { return }

# A merge introduces the beta lineage to main only when it was not already
# reachable from the first parent. Subsequent commits use GitVersion as usual.
git merge-base --is-ancestor $betaTag $parents[1]
switch ($LASTEXITCODE) {
    0 { return }
    1 { return $TargetVersion }
    default { throw 'Failed to compare the beta release with the main parent.' }
}
