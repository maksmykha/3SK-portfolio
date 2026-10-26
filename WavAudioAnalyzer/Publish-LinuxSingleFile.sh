#!/usr/bin/env bash
set -euo pipefail

script_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
project_path="$script_dir/WavAudioAnalyzer.csproj"
output_path="$script_dir/publish/linux-x64"
executable_path="$output_path/WavAudioAnalyzer"

if [[ ! -f "$project_path" ]]; then
    printf 'Project file not found: %s\n' "$project_path" >&2
    exit 1
fi

if ! command -v dotnet >/dev/null 2>&1; then
    printf '.NET SDK 10 is required, but the dotnet command was not found.\n' >&2
    exit 1
fi

dotnet publish "$project_path" \
    --configuration Release \
    --runtime linux-x64 \
    --self-contained true \
    --output "$output_path" \
    -p:PublishSingleFile=true \
    -p:IncludeNativeLibrariesForSelfExtract=true \
    -p:DebugType=None \
    -p:DebugSymbols=false

if [[ ! -f "$executable_path" ]]; then
    printf 'Publish completed, but the expected executable was not created: %s\n' "$executable_path" >&2
    exit 1
fi

find "$output_path" -type f -name '*.pdb' -delete

unexpected_files="$(find "$output_path" -type f ! -path "$executable_path" -print)"
if [[ -n "$unexpected_files" ]]; then
    printf 'Publish output contains files other than the standalone executable:\n%s\n' "$unexpected_files" >&2
    exit 1
fi

chmod +x "$executable_path"
printf 'Standalone executable created: %s\n' "$executable_path"
