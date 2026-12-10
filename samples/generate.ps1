# Regenerates the code of all sample projects and the diagrams from shop.blueprint.yaml.
#
#   ./samples/generate.ps1                              builds the tool (Debug) and generates
#   ./samples/generate.ps1 -Configuration Release -NoBuild
#                                                       uses a tool already built, as CI does
param(
    [string] $Configuration = 'Debug',
    [switch] $NoBuild
)
$ErrorActionPreference = 'Stop'

$project = [IO.Path]::Combine($PSScriptRoot, '..', 'src', 'Honu.EntityBlueprint.Tool')
$model   = Join-Path $PSScriptRoot 'shop.blueprint.yaml'
$tool    = [IO.Path]::Combine($project, 'bin', $Configuration, 'net10.0', 'Honu.EntityBlueprint.Tool.dll')

if (-not $NoBuild) {
    dotnet build $project -c $Configuration -v q --nologo | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "building the tool failed" }
}

function Invoke-Generator {
    dotnet $tool $model @args
    if ($LASTEXITCODE -ne 0) { throw "honu-blueprint $args failed" }
}

Invoke-Generator -t xpo     -o ([IO.Path]::Combine($PSScriptRoot, 'Shop.Xpo', 'Generated'))
Invoke-Generator -t ef      -o ([IO.Path]::Combine($PSScriptRoot, 'Shop.Ef', 'Generated'))
Invoke-Generator -t litedb  -o ([IO.Path]::Combine($PSScriptRoot, 'Shop.LiteDb', 'Generated'))
Invoke-Generator -t dto     -o ([IO.Path]::Combine($PSScriptRoot, 'Shop.Dto', 'Generated'))
Invoke-Generator -t mermaid -o (Join-Path $PSScriptRoot 'docs')
Invoke-Generator -t mermaid -o (Join-Path $PSScriptRoot 'docs') --focus Order --depth 1
