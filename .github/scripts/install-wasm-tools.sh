#!/usr/bin/env bash
#
# Installs the wasm-tools workload set that matches the SDK in the global.json of a source tree
# (SDK 10.0.404 gets workload set 10.0.404), with the SDK of that tree. Without --version, .NET 10
# installs the newest workload set of the SDK's feature band, and its runtime packs end up in the
# client's lock file. ci.yml uses it, and start-time.yml for each tree it builds. Runs on Linux
# and in Git Bash on Windows (needs jq):
#
#   bash .github/scripts/install-wasm-tools.sh <source tree>

set -euo pipefail

source_tree="${1:?usage: install-wasm-tools.sh <source tree>}"

version="$(jq -r '.sdk.version // empty' "${source_tree}/global.json")"
if [[ -z "$version" ]]; then
    echo "install-wasm-tools: ${source_tree}/global.json names no sdk.version" >&2
    exit 1
fi

# From inside the tree, so that its global.json picks the SDK.
cd "$source_tree"
dotnet workload install wasm-tools --version "$version"
