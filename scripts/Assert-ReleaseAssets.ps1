[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $Version,

    [Parameter(Mandatory)]
    [string] $PythonVersion,

    [Parameter(Mandatory)]
    [AllowEmptyCollection()]
    [string[]] $Names
)

$expected = @(
    "Expressif.Syntax.$Version.nupkg"
    "expressif-syntax-$Version.tgz"
    "expressif-syntax-parser-c-$Version.tar.gz"
    "expressif_syntax-$PythonVersion-cp310-abi3-linux_x86_64.whl"
    "expressif_syntax-$PythonVersion.tar.gz"
)

$differences = Compare-Object -ReferenceObject $expected -DifferenceObject $Names -CaseSensitive
if ($differences) {
    $missing = $differences | Where-Object SideIndicator -eq '<='
    $unexpected = $differences | Where-Object SideIndicator -eq '=>'
    throw "Invalid release assets for $Version. Missing: [$($missing.InputObject -join ', ')]. Unexpected: [$($unexpected.InputObject -join ', ')]."
}
