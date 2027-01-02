param(
    [Parameter(Mandatory = $true)]
    [string]$PlantUmlJar
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath $PlantUmlJar -PathType Leaf)) {
    throw 'The PlantUML JAR file was not found.'
}

$java = (Get-Command java -ErrorAction Stop).Source
$jarPath = (Resolve-Path -LiteralPath $PlantUmlJar).Path
$repositoryRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../..'))
$outputDirectory = Join-Path $repositoryRoot 'docs/Project Specs/Documentación'
$sourceFiles = @(
    Get-ChildItem -LiteralPath $PSScriptRoot -Recurse -Filter '*.puml' |
        Sort-Object FullName |
        Select-Object -ExpandProperty FullName
)

if ($sourceFiles.Count -eq 0) {
    throw 'No PlantUML diagram sources were found.'
}

$renderArguments = @(
    '-DPLANTUML_LIMIT_SIZE=24000',
    '-jar', $jarPath,
    '-charset', 'UTF-8',
    '-nbthread', '2',
    '-o', $outputDirectory
)

foreach ($format in @('-tsvg', '-tpng')) {
    & $java @renderArguments $format @sourceFiles
    if ($LASTEXITCODE -ne 0) {
        throw "PlantUML rendering failed for format $format."
    }
}

Write-Output "Rendered $($sourceFiles.Count) diagrams as SVG and PNG."
