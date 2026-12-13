#!/usr/bin/env bash
#
# Checks that the Require lines in deploy/rsipe-com-ssl.conf hold exactly the IP ranges Cloudflare
# publishes, and says what to add or remove. Cloudflare adds a range to its lists before it uses it,
# but gives no lead time (developers.cloudflare.com/fundamentals/concepts/cloudflare-ip-addresses/).
# Runs once a month in .github/workflows/cloudflare-ips.yml. It needs only bash, curl and the usual
# text tools, so it also runs on the PC:
#
#   bash deploy/tests/check-cloudflare-ips.sh

set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
readonly CONF="${script_dir}/../rsipe-com-ssl.conf"

work="$(mktemp -d)"
trap 'rm -rf -- "$work"' EXIT

fail() {
    echo "check-cloudflare-ips: $*" >&2
    exit 1
}

# The ranges in the active Require lines, without the machine's own addresses.
grep -E "^[[:space:]]*Require expr" "$CONF" | grep -oE "ipmatch '[^']+'" | cut -d"'" -f2 |
    grep -vxF -e 127.0.0.1/32 -e ::1/128 | sort -u > "${work}/conf" ||
    fail "no Cloudflare range found in ${CONF}"

# Each list to its own file, so one failed download stops the check.
for v in 4 6; do
    curl -fsS --retry 3 --retry-all-errors --max-time 20 -o "${work}/v${v}" "https://www.cloudflare.com/ips-v${v}" ||
        fail "could not read https://www.cloudflare.com/ips-v${v}: run the check again later"
    grep -q . "${work}/v${v}" || fail "https://www.cloudflare.com/ips-v${v} is empty: run the check again later"
done
grep -hv '^$' "${work}/v4" "${work}/v6" | sort -u > "${work}/cloudflare"
if grep -qvxE '[0-9a-fA-F.:]+/[0-9]{1,3}' "${work}/cloudflare"; then
    fail "Cloudflare's lists hold a line that is not an IP range: run the check again later"
fi

missing="$(comm -13 "${work}/conf" "${work}/cloudflare")"
extra="$(comm -23 "${work}/conf" "${work}/cloudflare")"
if [[ -z "$missing" && -z "$extra" ]]; then
    echo "deploy/rsipe-com-ssl.conf lets in all $(wc -l < "${work}/cloudflare") of Cloudflare's ranges, and no other"
    exit 0
fi

{
    echo "check-cloudflare-ips: deploy/rsipe-com-ssl.conf differs from https://www.cloudflare.com/ips/."
    if [[ -n "$missing" ]]; then
        echo "Add a Require line for:"
        echo "$missing"
    fi
    if [[ -n "$extra" ]]; then
        echo "Remove the Require line for:"
        echo "$extra"
    fi
    echo 'Then install the file on the server again: docs/features/deployment.md, "Only Cloudflare".'
    echo 'Also add each new range as a RemoteIPTrustedProxy line in /etc/apache2/conf-available/cloudflare-remoteip.conf (server-wide), so the per-client limits see the visitor.'
} >&2
exit 1
