[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

$projectPath = Join-Path $PSScriptRoot 'WavAudioAnalyzer.csproj'
$outputPath = Join-Path $PSScriptRoot 'publish\win-x64'

if (-not (Test-Path -LiteralPath $projectPath -PathType Leaf)) {
    throw "Project file not found: $projectPath"
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw '.NET SDK 10 is required but the dotnet command was not found.'
}

& dotnet publish $projectPath `
    --configuration Release `
    --runtime win-x64 `
    --self-contained true `
    --output $outputPath `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:DebugType=None `
    -p:DebugSymbols=false

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE."
}

$executablePath = Join-Path $outputPath 'WavAudioAnalyzer.exe'
if (-not (Test-Path -LiteralPath $executablePath -PathType Leaf)) {
    throw "Publish completed, but the expected executable was not created: $executablePath"
}

$symbolFiles = Get-ChildItem -LiteralPath $outputPath -Filter '*.pdb' -File -Recurse
if ($symbolFiles) {
    $symbolFiles | Remove-Item -Force
}

$unexpectedFiles = Get-ChildItem -LiteralPath $outputPath -File -Recurse |
    Where-Object { $_.FullName -ne $executablePath }
if ($unexpectedFiles) {
    $unexpectedPaths = ($unexpectedFiles.FullName -join [Environment]::NewLine)
    throw "Publish output contains files other than the standalone executable:`n$unexpectedPaths"
}

Write-Host "Standalone executable created: $executablePath"
