#!/usr/bin/env bash
#
# Tests deploy/tests/check-advisories.sh with a fake gh that serves made-up advisories, so it needs
# no network:
#
#   bash deploy/tests/test-check-advisories.sh

set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
repo_dir="$(cd "${script_dir}/../.." && pwd)"

work="$(mktemp -d)"
trap 'rm -rf -- "$work"' EXIT

# The script reads the two versions from its own repo folder, so it runs from a copy of that layout.
mkdir -p "${work}/deploy/tests" "${work}/src/RSipe.App/wwwroot/scanner" "${work}/bin"
cp "${script_dir}/check-advisories.sh" "${work}/deploy/tests/"
check="${work}/deploy/tests/check-advisories.sh"
notice="${work}/src/RSipe.App/wwwroot/scanner/NOTICE.txt"
unit="${work}/deploy/openobserve.service"

# The fake gh prints $FAKE_ZXING (ids) or $FAKE_OPENOBSERVE (id|range|patched lines), as the real
# one does after --jq. FAKE_FAIL names the one whose call fails.
cat > "${work}/bin/gh" <<'EOF'
#!/usr/bin/env bash
case "$*" in
    *affects=zxing-wasm@*) name=zxing; text="${FAKE_ZXING:-}" ;;
    *repos/openobserve/openobserve/security-advisories*) name=openobserve; text="${FAKE_OPENOBSERVE:-}" ;;
    *) exit 2 ;;
esac
[[ "${FAKE_FAIL:-}" == "$name" ]] && exit 1
[[ -z "$text" ]] || printf '%s\n' "$text"
EOF
chmod +x "${work}/bin/gh"

passed=0
failed=0

# run_check <name> <expected exit code> <text the output must hold>, with FAKE_* set.
run_check() {
    local name="$1" want_code="$2" want_text="$3" output code=0
    output="$(PATH="${work}/bin:${PATH}" bash "$check" 2>&1)" || code=$?
    if [[ "$code" -eq "$want_code" && "$output" == *"$want_text"* ]]; then
        echo "ok - ${name}"
        passed=$((passed + 1))
    else
        echo "FAIL - ${name}: exit ${code}, wanted ${want_code} with '${want_text}'" >&2
        echo "$output" >&2
        failed=$((failed + 1))
    fi
}

export FAKE_ZXING="" FAKE_FAIL=""
export FAKE_OPENOBSERVE="GHSA-old|< 1.0.0|1.0.0"

# The repo's own files, so a change in how they name a version fails here and not a month later.
cp "${repo_dir}/src/RSipe.App/wwwroot/scanner/NOTICE.txt" "$notice"
cp "${repo_dir}/deploy/openobserve.service" "$unit"
run_check "both versions are read from the repo's files" 0 "no advisory covers zxing-wasm"

printf 'the reader of zxing-wasm 3.1.9 (MIT license)\n' > "$notice"
printf '# OpenObserve version: 1.2.0\n' > "$unit"

# covered <name> <range> <patched>: an advisory with this range covers 1.2.0; spared: it does not.
covered() {
    FAKE_OPENOBSERVE="GHSA-test|$2|$3"
    run_check "$1" 1 "security/advisories/GHSA-test"
}
spared() {
    FAKE_OPENOBSERVE="GHSA-test|$2|$3"
    run_check "$1" 0 "no advisory covers zxing-wasm 3.1.9 or OpenObserve 1.2.0"
}

covered "a range around the version" ">= 1.0.0, < 1.3.0" "1.3.0"
covered "an upper end that is the version" "<= 1.2.0" ""
covered "the version itself" "1.2.0" "1.2.1"
covered "a range in another notation" "<=v1.10.0" ""
covered "a range that can't be read, without a patched version" "All (before fix)" "TBD"
covered "an open range whose patched version is newer" ">= 1.0.0" "1.3.0"
covered "an empty range without a patched version" "" ""
spared "an upper end below the version" "< 1.2.0" "1.2.0"
spared "a lower end above the version" ">= 1.3.0, < 1.4.0" "1.4.0"
spared "another single version" "0.9.1" "0.10.8"
spared "an open range whose patched version is older" ">= v0.5.2" "v0.5.2"
spared "a range that can't be read, patched in the version" "all before" ">= 1.2.0"

FAKE_OPENOBSERVE="GHSA-3jpx-57gj-w458|All (before fix)|TBD"
run_check "a skipped advisory fails nothing" 0 "no advisory covers"

FAKE_OPENOBSERVE="GHSA-old|< 1.0.0|1.0.0"
FAKE_ZXING="GHSA-wasm"
run_check "an advisory for zxing-wasm fails the check" 1 "zxing-wasm 3.1.9: https://github.com/advisories/GHSA-wasm"
FAKE_ZXING=""

FAKE_FAIL=zxing
run_check "a failed call about zxing-wasm stops the check" 1 "could not ask GitHub about zxing-wasm"
FAKE_FAIL=openobserve
run_check "a failed call about OpenObserve stops the check" 1 "could not ask GitHub about OpenObserve"
FAKE_FAIL=""

FAKE_OPENOBSERVE=""
run_check "no advisory at all for OpenObserve stops the check" 1 "the query no longer works"
FAKE_OPENOBSERVE="GHSA-old|< 1.0.0|1.0.0"

printf '# OpenObserve\n' > "$unit"
run_check "a unit without a version stops the check" 1 "deploy/openobserve.service does not name one version"

echo "test-check-advisories: ${passed} passed, ${failed} failed"
[[ "$failed" -eq 0 ]]
