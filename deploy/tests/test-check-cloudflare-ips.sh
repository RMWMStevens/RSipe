#!/usr/bin/env bash
#
# Tests deploy/tests/check-cloudflare-ips.sh with a fake curl that serves two small lists, so it
# needs no network:
#
#   bash deploy/tests/test-check-cloudflare-ips.sh

set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

work="$(mktemp -d)"
trap 'rm -rf -- "$work"' EXIT

# The script finds the conf next to its own folder, so it runs from a copy of that layout.
mkdir -p "${work}/deploy/tests" "${work}/bin"
cp "${script_dir}/check-cloudflare-ips.sh" "${work}/deploy/tests/"
check="${work}/deploy/tests/check-cloudflare-ips.sh"

# The fake curl writes $FAKE_V4 or $FAKE_V6 to the -o file; FAKE_FAIL=4 or 6 fails that list.
# The lists end without a newline, as Cloudflare's do.
cat > "${work}/bin/curl" <<'EOF'
#!/usr/bin/env bash
out=""
url=""
while [[ $# -gt 0 ]]; do
    case "$1" in
        -o) out="$2"; shift 2 ;;
        http*) url="$1"; shift ;;
        *) shift ;;
    esac
done
v="${url##*ips-v}"
[[ "${FAKE_FAIL:-}" == "$v" ]] && exit 22
if [[ "$v" == 4 ]]; then printf '%s' "$FAKE_V4" > "$out"; else printf '%s' "$FAKE_V6" > "$out"; fi
EOF
chmod +x "${work}/bin/curl"

write_conf() {
    cat > "${work}/deploy/rsipe-com-ssl.conf" <<EOF
<Location "/">
    Require expr "%{CONN_REMOTE_ADDR} -ipmatch '127.0.0.1/32'"
    Require expr "%{CONN_REMOTE_ADDR} -ipmatch '::1/128'"
    Require expr "%{CONN_REMOTE_ADDR} -ipmatch '173.245.48.0/20'"
    Require expr "%{CONN_REMOTE_ADDR} -ipmatch '2400:cb00::/32'"
$1
</Location>
EOF
}

passed=0
failed=0
output=""
code=0

# run_check <name> <expected exit code> <text the output must hold, or empty>, with FAKE_* set.
run_check() {
    local name="$1" want_code="$2" want_text="$3"
    code=0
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

export FAKE_V4=$'173.245.48.0/20'
export FAKE_V6=$'2400:cb00::/32'
unset FAKE_FAIL

write_conf ""
run_check "the lists and the conf match" 0 "all 2 of Cloudflare's ranges, and no other"

FAKE_V4=$'173.245.48.0/20\n198.51.100.0/24'
run_check "a range only Cloudflare lists is named to add" 1 "Add a Require line for:"
[[ "$output" == *"198.51.100.0/24"* ]] || { echo "FAIL - the new range is not named" >&2; failed=$((failed + 1)); }
FAKE_V4=$'173.245.48.0/20'

write_conf "    Require expr \"%{CONN_REMOTE_ADDR} -ipmatch '203.0.113.0/24'\""
run_check "a range only the conf holds is named to remove" 1 "Remove the Require line for:"
[[ "$output" == *"203.0.113.0/24"* ]] || { echo "FAIL - the extra range is not named" >&2; failed=$((failed + 1)); }

write_conf "    # Require expr \"%{CONN_REMOTE_ADDR} -ipmatch '203.0.113.0/24'\""
run_check "a commented-out Require line does not count" 0 "all 2 of Cloudflare's ranges"

cat > "${work}/deploy/rsipe-com-ssl.conf" <<'EOF'
<Location "/">
    Require expr "%{CONN_REMOTE_ADDR} -ipmatch '127.0.0.1/32'"
</Location>
EOF
run_check "a conf without a Cloudflare range stops the check" 1 "no Cloudflare range found"

write_conf ""
export FAKE_FAIL=6
run_check "a failed download stops the check" 1 "could not read https://www.cloudflare.com/ips-v6"
[[ "$output" != *"Remove the Require line"* ]] || { echo "FAIL - advice after a failed download" >&2; failed=$((failed + 1)); }
unset FAKE_FAIL

FAKE_V6=""
run_check "an empty list stops the check" 1 "ips-v6 is empty"
[[ "$output" != *"Remove the Require line"* ]] || { echo "FAIL - advice after an empty list" >&2; failed=$((failed + 1)); }
FAKE_V6=$'2400:cb00::/32'

FAKE_V4=$'<html>blocked</html>'
run_check "a list that holds HTML stops the check" 1 "not an IP range"
FAKE_V4=$'173.245.48.0/20'

echo "test-check-cloudflare-ips: ${passed} passed, ${failed} failed"
[[ "$failed" -eq 0 ]]
