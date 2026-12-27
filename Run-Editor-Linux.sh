#!/usr/bin/env bash
set -euo pipefail
root=$(cd "$(dirname "$0")" && pwd)
cd "$root"
exec dotnet run --project src/FruitsAtelier.Linux -c Release -- "$@"
