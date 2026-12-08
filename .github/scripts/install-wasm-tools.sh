#!/usr/bin/env bash
#
# Installs the wasm-tools workload set that matches the SDK in global.json (a workload set has the
# same version number as its SDK). Without --version, .NET 10 installs the newest workload set of the SDK's
# feature band, and its runtime packs end up in the client's lock file. ci.yml and start-time.yml
# use it. Run it from the repo root; needs jq:
#
#   bash .github/scripts/install-wasm-tools.sh

set -euo pipefail

version="$(jq -r '.sdk.version // empty' global.json)"
if [[ -z "$version" ]]; then
    echo "install-wasm-tools: global.json names no sdk.version" >&2
    exit 1
fi

dotnet workload install wasm-tools --version "$version"
