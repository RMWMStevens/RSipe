#!/usr/bin/env bash
#
# Checks every systemd unit in deploy/ with systemd-analyze verify, the way the server loads it:
# __USER__ becomes this machine's user, and each ExecStart program gets a stand-in, so the check
# finds mistakes in the unit and not on this machine. Needs Linux with systemd and sudo, as on the
# GitHub runner. It writes the stand-ins outside the repo, so it runs only in GitHub Actions:
#
#   bash deploy/tests/test-units.sh

set -euo pipefail

[[ "${GITHUB_ACTIONS:-}" == "true" ]] || {
    echo "test-units: runs only in GitHub Actions, because it writes stand-in programs outside the repo" >&2
    exit 1
}

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
deploy_dir="$(cd "${script_dir}/.." && pwd)"
user="$(id -un)"

work="$(mktemp -d)"
trap 'rm -rf -- "$work"' EXIT

passed=0
failed=0

for source_unit in "${deploy_dir}"/*.service; do
    name="$(basename "$source_unit")"
    unit="${work}/${name}"
    sed "s/__USER__/${user}/g" "$source_unit" > "$unit"

    while read -r program; do
        [[ -x "$program" ]] || sudo install -D -m 0755 /bin/true "$program"
    done < <(sed -n 's/^ExecStart=//p' "$unit" | cut -d ' ' -f 1)

    # verify also warns about units of this machine that it loads along; only lines about this
    # unit count.
    output="$(systemd-analyze verify "$unit" 2>&1 || true)"
    findings="$(grep -F "$name" <<< "$output" || true)"
    if [[ -z "$findings" ]]; then
        echo "ok: ${name}"
        passed=$((passed + 1))
    else
        echo "FAIL: ${name}" >&2
        echo "$findings" >&2
        failed=$((failed + 1))
    fi
done

echo "test-units: ${passed} passed, ${failed} failed"
[[ "$failed" -eq 0 ]]
