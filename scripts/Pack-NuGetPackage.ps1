[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?$')]
    [string] $Version,

    [Parameter(Mandatory)]
    [string] $NativeAssetsDirectory,

    [bool] $IncludeMacOSNativeAssets = $true,

    [string] $OutputDirectory = 'artifacts'
)

$ErrorActionPreference = 'Stop'

if (-not $IncludeMacOSNativeAssets -and
    $Version -notmatch '^1\.0\.0-(beta|pr)\.[1-9][0-9]*$') {
    throw 'Only the Expressif.Syntax 1.0 beta and its validation packages may omit macOS native assets.'
}
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$projectPath = Join-Path $repositoryRoot 'bindings/csharp/Expressif.Syntax/Expressif.Syntax.csproj'
$nativeAssetsPath = Join-Path $repositoryRoot $NativeAssetsDirectory
$outputPath = Join-Path $repositoryRoot $OutputDirectory

New-Item -ItemType Directory -Path $outputPath -Force | Out-Null

$properties = @(
    "/p:Version=$Version"
    "/p:PackageVersion=$Version"
    "/p:NativeAssetsDirectory=$nativeAssetsPath"
    "/p:IncludeMacOSNativeAssets=$($IncludeMacOSNativeAssets.ToString().ToLowerInvariant())"
)

dotnet pack $projectPath `
    --configuration Release `
    --output $outputPath `
    --no-build `
    --no-restore `
    --disable-build-servers `
    -m:1 `
    @properties
if ($LASTEXITCODE -ne 0) { throw 'NuGet packaging failed.' }
