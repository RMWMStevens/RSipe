#!/usr/bin/env bash
#
# Publishes RSipe the way the release is published: framework-dependent, because the server runs
# Ubuntu's ASP.NET Core 10 runtime, which Ubuntu patches by itself. ci.yml uses it for the release,
# and start-time.yml for both builds it compares, so they are built alike. Needs the wasm-tools
# workload (install-wasm-tools.sh), and RUNTIME_ID as both workflows set it:
#
#   RUNTIME_ID=linux-x64 bash .github/scripts/publish-app.sh <source tree> <output folder>

set -euo pipefail

source_tree="${1:?usage: publish-app.sh <source tree> <output folder>}"
output="${2:?usage: publish-app.sh <source tree> <output folder>}"
runtime_id="${RUNTIME_ID:?set RUNTIME_ID, for example linux-x64, as ci.yml does}"

# From inside the source tree, because "dotnet" picks the SDK from the global.json of the current
# folder, not of the project: each tree is then published with its own SDK.
output="$(realpath -m "$output")"
cd "$source_tree"
dotnet publish src/RSipe.App -c Release -r "$runtime_id" --no-self-contained -o "$output"
