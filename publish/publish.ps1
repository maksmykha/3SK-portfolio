$ErrorActionPreference = 'Stop'

$project = Join-Path $PSScriptRoot '..\configs\3SK.csproj'
$publishRoot = Join-Path $PSScriptRoot 'published'
$runtimeIdentifiers = @(
    'win-x64',
    'win-arm64',
    'linux-x64',
    'linux-arm64',
    'osx-x64',
    'osx-arm64'
)

foreach ($runtime in $runtimeIdentifiers) {
    $outputDirectory = Join-Path $publishRoot $runtime
    if (Test-Path -LiteralPath $outputDirectory) {
        Remove-Item -LiteralPath $outputDirectory -Recurse -Force
    }

    Write-Host "Publishing $runtime..."
    dotnet publish $project `
        --configuration Release `
        --runtime $runtime `
        --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:IncludeAllContentForSelfExtract=true `
        -p:DebugType=None `
        -p:DebugSymbols=false

    if ($LASTEXITCODE -ne 0) {
        throw "Publishing for $runtime failed with exit code $LASTEXITCODE."
    }

    $executableName = if ($runtime.StartsWith('win-')) { '3SK.exe' } else { '3SK' }
    $entries = @(Get-ChildItem -LiteralPath $outputDirectory -Force)
    if ($entries.Count -ne 1 -or $entries[0].Name -ne $executableName -or $entries[0].PSIsContainer) {
        throw "Publishing for $runtime did not produce exactly one file ($executableName) in $outputDirectory."
    }
}
