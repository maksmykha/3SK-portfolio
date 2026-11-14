#!/usr/bin/env bash
set -euo pipefail

script_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
project="$script_dir/../configs/3SK.csproj"
publish_root="$script_dir/published"
runtime_identifiers=(
    win-x64
    win-arm64
    linux-x64
    linux-arm64
    osx-x64
    osx-arm64
)

for runtime in "${runtime_identifiers[@]}"; do
    output_directory="$publish_root/$runtime"
    rm -rf -- "$output_directory"

    printf 'Publishing %s...\n' "$runtime"
    dotnet publish "$project" \
        --configuration Release \
        --runtime "$runtime" \
        --self-contained true \
        -p:PublishSingleFile=true \
        -p:IncludeNativeLibrariesForSelfExtract=true \
        -p:IncludeAllContentForSelfExtract=true \
        -p:DebugType=None \
        -p:DebugSymbols=false

    executable_name=3SK
    if [[ "$runtime" == win-* ]]; then
        executable_name=3SK.exe
    fi

    if [[ ! -f "$output_directory/$executable_name" ]] ||
        [[ "$(find "$output_directory" -mindepth 1 -maxdepth 1 | wc -l)" -ne 1 ]]; then
        printf 'Publishing for %s did not produce exactly one file (%s) in %s.\n' \
            "$runtime" "$executable_name" "$output_directory" >&2
        exit 1
    fi
done
