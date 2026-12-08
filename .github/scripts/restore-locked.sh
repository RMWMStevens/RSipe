#!/usr/bin/env bash
#
# Restores with the lock files as they are (locked mode), and when that fails, says how to fix the
# lock files. ci.yml runs it. Runs on Linux and in Git Bash on Windows:
#
#   bash .github/scripts/restore-locked.sh <solution>

set -euo pipefail

solution="${1:?usage: restore-locked.sh <solution>}"

if dotnet restore "$solution" --locked-mode; then
    exit 0
fi

# The SDK that global.json names, because "dotnet" picks it from there.
sdk="$(dotnet --version 2>/dev/null || echo unknown)"
echo "::error::Locked restore failed with .NET SDK ${sdk}. When the log shows NU1004 (a lock file is out of date): run 'dotnet restore ${solution} --force-evaluate' with SDK ${sdk}, the one in global.json, and commit the changed packages.lock.json files."
exit 1
