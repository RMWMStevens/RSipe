#!/usr/bin/env bash
#
# Checks that the Require lines in deploy/rsipe-com-ssl.conf hold exactly the IP ranges Cloudflare
# publishes, and says what to add or remove. Cloudflare adds a range to its lists before it uses it.
# Runs once a month in .github/workflows/cloudflare-ips.yml. It needs only bash, curl and the usual
# text tools, so it also runs on the PC:
#
#   bash deploy/tests/check-cloudflare-ips.sh

set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
readonly CONF="${script_dir}/../rsipe-com-ssl.conf"
readonly LISTS=(https://www.cloudflare.com/ips-v4 https://www.cloudflare.com/ips-v6)

work="$(mktemp -d)"
trap 'rm -rf -- "$work"' EXIT

fail() {
    echo "check-cloudflare-ips: $*" >&2
    exit 1
}

# The ranges in the directives, without the machine's own addresses.
grep -oE "ipmatch '[^']+'" "$CONF" | cut -d"'" -f2 | grep -vxF -e 127.0.0.1/32 -e ::1/128 | sort -u > "${work}/conf" ||
    fail "no Cloudflare range found in ${CONF}"

# Cloudflare's lists end without a newline, so each gets one. The grep keeps only the ranges.
for url in "${LISTS[@]}"; do
    curl -fsS --retry 3 --retry-all-errors --max-time 20 "$url"
    echo
done | grep -oE '^[0-9a-fA-F.:/]+' | sort -u > "${work}/cloudflare" ||
    fail "could not read Cloudflare's lists: run the check again later"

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
} >&2
exit 1
