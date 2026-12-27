#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ "$(uname -sm)" != 'Linux x86_64' ]]; then
    echo "Build the Linux x64 package on Linux x86_64." >&2
    exit 1
fi

project=src/FruitsAtelier.Linux
rid=linux-x64
version=$(dotnet msbuild "$project/FruitsAtelier.Linux.csproj" -getProperty:Version)
out="$PWD/artifacts/linux"
mkdir -p "$out"
stage=$(mktemp -d "$out/stage.XXXXXXXX")
trap 'rm -rf -- "$stage"' EXIT
app="$stage/FruitsAtelier"
python3 scripts/Build-RecordingEncoder.py "$rid"
dotnet publish "$project" -c Release -r "$rid" --self-contained true -o "$app" \
    -p:RestoreLockedMode=true -p:NuGetLockFilePath=packages.linux-x64.lock.json -p:DebugType=none
cp "artifacts/recording/$rid/ffmpeg" "$app/"
cp "artifacts/recording/$rid/"{ffmpeg,x264}-license.txt "$app/Licenses/"
python3 scripts/Build-MapsetVerifier.py --runtime "$rid" --shared-runtime "$app"
cp -R "artifacts/mapset-verifier/$rid-shared" "$app/mapset-verifier"
chmod +x "$app/"{FruitsAtelier.Linux,FruitsAtelier.Browser,FruitsAtelier.MapsetVerifier.Launcher,ffmpeg}
cp docs/LINUX.md "$app/"
tag=$(python3 -c 'import json; print(json.load(open("eng/mapset-verifier.json"))["tag"])')
cp "artifacts/mapset-verifier/FruitsAtelier-MapsetVerifier-$tag-source.zip" "$out/"
cp artifacts/recording/FruitsAtelier-FFmpeg-source.zip{,.sha256} "$out/"
archive="FruitsAtelier-$version-$rid.tar.gz"
tar -czf "$stage/$archive" -C "$stage" FruitsAtelier
mv "$stage/$archive" "$out/"
(cd "$out" && sha256sum "$archive" > "$archive.sha256")
echo "$out/$archive"
