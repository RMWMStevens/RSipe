#!/usr/bin/env bash
#
# Publishes RSipe the way the release is published: framework-dependent, because the server runs
# Ubuntu's ASP.NET Core 10 runtime, which Ubuntu patches by itself. ci.yml uses it for the release,
# and start-time.yml for both builds it compares, so they are built alike. Needs the wasm-tools
# workload, and RUNTIME_ID as both workflows set it:
#
#   RUNTIME_ID=linux-x64 bash .github/scripts/publish-app.sh <source tree> <output folder>

set -euo pipefail

source_tree="${1:?usage: publish-app.sh <source tree> <output folder>}"
output="${2:?usage: publish-app.sh <source tree> <output folder>}"
runtime_id="${RUNTIME_ID:?set RUNTIME_ID, for example linux-x64, as ci.yml does}"

# The publish restores for the runtime id, so it needs its own locked mode: the restore of
# ci.yml covers the solution without one.
dotnet publish "${source_tree}/src/RSipe.App" -c Release -r "$runtime_id" --no-self-contained \
  -p:RestoreLockedMode=true -o "$output"
