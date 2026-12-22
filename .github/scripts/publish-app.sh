#!/usr/bin/env bash
#
# Publishes RSipe the way the release is published: framework-dependent, because the server runs
# Ubuntu's ASP.NET Core 10 runtime, which Ubuntu patches by itself. ci.yml uses it for the release,
# and start-time.yml for both builds it compares, so they are built alike. Needs Node on PATH (the
# publish strips the wwwroot comments with it), the wasm-tools workload, and RUNTIME_ID as both
# workflows set it:
#
#   RUNTIME_ID=linux-x64 bash .github/scripts/publish-app.sh <source tree> <output folder>
#
# The output folder must be new or empty: dotnet publish never empties it.

set -euo pipefail

source_tree="${1:?usage: publish-app.sh <source tree> <output folder>}"
output="${2:?usage: publish-app.sh <source tree> <output folder>}"
runtime_id="${RUNTIME_ID:?set RUNTIME_ID, for example linux-x64, as ci.yml does}"

if [[ -e "$output" && -n "$(ls -A "$output")" ]]; then
  echo "publish-app.sh: ${output} is not empty. Give a new or empty folder: dotnet publish never empties it, so files of an earlier publish would stay and count in the size check." >&2
  exit 1
fi

# The publish runs its own restore (start-time.yml has no restore step), so it locks it here.
# DevelopmentTools=false leaves the Development sign-in and mail sender out of the release (RSipe.App.csproj).
dotnet publish "${source_tree}/src/RSipe.App" -c Release -r "$runtime_id" --no-self-contained \
  -p:RestoreLockedMode=true -p:DevelopmentTools=false -o "$output"
