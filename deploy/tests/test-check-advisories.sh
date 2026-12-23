#!/usr/bin/env bash
#
# Tests deploy/tests/check-advisories.sh with a fake gh that serves made-up advisories, so it needs
# no network:
#
#   bash deploy/tests/test-check-advisories.sh

set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
repo_dir="$(cd "${script_dir}/../.." && pwd)"
# shellcheck source-path=SCRIPTDIR source=lib-assert.sh
source "${script_dir}/lib-assert.sh"

# The script reads the two versions from its own repo folder, so it runs from a copy of that layout.
mkdir -p "${work}/deploy/tests" "${work}/src/RSipe.App/wwwroot/scanner" "${work}/bin"
cp "${script_dir}/check-advisories.sh" "${work}/deploy/tests/"
check="${work}/deploy/tests/check-advisories.sh"
notice="${work}/src/RSipe.App/wwwroot/scanner/NOTICE.txt"
unit="${work}/deploy/openobserve.service"

# The fake gh prints $FAKE_ZXING (ids) or $FAKE_OPENOBSERVE (id|range|patched lines), as the real
# one does after --jq. With FAKE_JSON set, the OpenObserve call runs the script's --jq filter over
# that JSON with jq, so the filter is tested too. FAKE_FAIL names the one whose call fails.
cat > "${work}/bin/gh" <<'EOF'
#!/usr/bin/env bash
case "$*" in
    *affects=zxing-wasm@*) name=zxing; text="${FAKE_ZXING:-}" ;;
    *repos/openobserve/openobserve/security-advisories*) name=openobserve; text="${FAKE_OPENOBSERVE:-}" ;;
    *) exit 2 ;;
esac
[[ "${FAKE_FAIL:-}" == "$name" ]] && exit 1
if [[ "$name" == openobserve && -n "${FAKE_JSON:-}" ]]; then
    while [[ "$1" != --jq ]]; do shift; done
    jq -r "$2" <<< "$FAKE_JSON"
    exit
fi
[[ -z "$text" ]] || printf '%s\n' "$text"
EOF
chmod +x "${work}/bin/gh"

export FAKE_ZXING="" FAKE_FAIL="" FAKE_JSON=""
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
covered "a lower end that is a pre-release of the version" ">= 1.2.0-rc1, < 1.3.0" "1.3.0"
covered "a lower end above a pre-release of the version" "> 1.2.0-rc1, < 1.3.0" "1.3.0"
spared "an upper end that is an older pre-release" "<= 1.0.0-rc1" "1.0.0"
covered "two ranges in one text" "<= 0.5.0, >= 0.1.0 or >= 1.1.0" "1.3.0"

# filtered <name> <expected exit code> <text the output must hold> <JSON as GitHub answers>
filtered() {
    FAKE_JSON="$4"
    run_check "$1" "$2" "$3"
    FAKE_JSON=""
}
old='{"ghsa_id":"GHSA-old","withdrawn_at":null,"vulnerabilities":[{"package":{"name":"openobserve"},"vulnerable_version_range":"< 1.0.0","patched_versions":"1.0.0"}]}'
filtered "a withdrawn advisory fails nothing" 0 "no advisory covers" \
    "[${old},{\"ghsa_id\":\"GHSA-gone\",\"withdrawn_at\":\"2026-01-01T00:00:00Z\",\"vulnerabilities\":[]}]"
filtered "another package's range fails nothing" 0 "no advisory covers" \
    "[${old},{\"ghsa_id\":\"GHSA-web\",\"withdrawn_at\":null,\"vulnerabilities\":[{\"package\":{\"name\":\"some-ui\"},\"vulnerable_version_range\":\"< 9.0.0\"}]}]"
filtered "an advisory without a range counts" 1 "security/advisories/GHSA-bare" \
    "[${old},{\"ghsa_id\":\"GHSA-bare\",\"withdrawn_at\":null,\"vulnerabilities\":[]}]"
filtered "a range with || counts" 1 "security/advisories/GHSA-or" \
    "[{\"ghsa_id\":\"GHSA-or\",\"withdrawn_at\":null,\"vulnerabilities\":[{\"package\":{\"name\":\"OpenObserve\"},\"vulnerable_version_range\":\"< 1.0.0 || >= 1.1.0, < 1.3.0\",\"patched_versions\":\"1.3.0\"}]}]"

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

finish
