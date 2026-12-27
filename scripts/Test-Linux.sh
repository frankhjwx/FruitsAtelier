#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
export SDL_AUDIODRIVER="${SDL_AUDIODRIVER:-dummy}"

failed=0
run() {
    local project=$1
    shift
    if ! dotnet run --project "$project" -c Release --no-build -- "$@"; then
        echo "FAIL $project $*" >&2
        failed=1
    fi
}
if [[ $# == 0 ]]; then
    projects=(tests/FruitsAtelier.{Core,Gameplay,Formats}.Tests macOS/tests/{App,Skinning,SkinArchive} tests/FruitsAtelier.Mac.Tests)
    for project in "${projects[@]}"; do
        dotnet build "$project" -c Release -p:RestoreLockedMode=true
    done
    run tests/FruitsAtelier.Core.Tests
    run tests/FruitsAtelier.Gameplay.Tests
    run tests/FruitsAtelier.Formats.Tests --skip-external-fixtures
    run macOS/tests/Skinning
    run macOS/tests/SkinArchive
    run macOS/tests/App
    run macOS/tests/App --storyboard-drop-check
    run macOS/tests/App --mapset-verifier-check
    run macOS/tests/App --mapset-verifier-engine-check
    run tests/FruitsAtelier.Mac.Tests --offline-audio-check
    run tests/FruitsAtelier.Mac.Tests
    exit "$failed"
fi

if [[ $# != 2 || $1 != --package ]]; then
    echo 'Usage: Test-Linux.sh [--package archive.tar.gz]' >&2
    exit 2
fi
mkdir -p artifacts/linux-check
testroot=$(mktemp -d "$PWD/artifacts/linux-check/clean.XXXXXXXX")
trap 'rm -rf -- "$testroot"' EXIT
tar -xzf "$2" -C "$testroot"
app="$testroot/FruitsAtelier"
for file in FruitsAtelier.Linux FruitsAtelier.Browser FruitsAtelier.MapsetVerifier.Launcher ffmpeg; do
    test -x "$app/$file"
done
for file in libFruitsAtelierAudio.so FruitsAtelier.Browser libSkiaSharp.so; do
    if ldd "$app/$file" | grep 'not found'; then exit 1; fi
done
test -s "$app/mapset-verifier/upstream.json"
test -s "$app/mapset-verifier/SOURCE.txt"
test -s "$app/Licenses/ffmpeg-license.txt"
test -s "$app/Licenses/x264-license.txt"
test ! -e "$app/libbass.so"
export HOME="$testroot/home" XDG_CONFIG_HOME="$testroot/config" XDG_DATA_HOME="$testroot/data" XDG_CACHE_HOME="$testroot/cache"
mkdir -p "$HOME" "$XDG_CONFIG_HOME" "$XDG_DATA_HOME" "$XDG_CACHE_HOME"
cd "$testroot"
for mode in '' --host-check --library-exit-check --linux-package-check --linux-browser-check; do
    echo "Testing packaged editor --smoke-check $mode"
    timeout 180 "$app/FruitsAtelier.Linux" --smoke-check ${mode:+"$mode"}
done
echo 'PASS Linux package'
