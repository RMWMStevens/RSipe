#!/usr/bin/env bash
#
# Fails when a GitHub security advisory covers the version of zxing-wasm or OpenObserve that the repo
# names. Dependabot watches neither: zxing-wasm is copied into wwwroot/scanner, and OpenObserve is a
# program installed by hand on the server. A new version alone fails nothing.
#
# Runs once a month in .github/workflows/cloudflare-ips.yml. It needs only bash, gh (with GH_TOKEN in
# CI) and the usual tools:
#
#   bash deploy/tests/check-advisories.sh

set -euo pipefail

repo_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"

# Advisories skipped by name, each with why.
# GHSA-3jpx-57gj-w458 (low): HTML in the invitation mail of OpenObserve's cloud, never marked fixed.
# RSipe's OpenObserve has no mail server set.
readonly SKIP=" GHSA-3jpx-57gj-w458 "

die() {
    echo "check-advisories: $*" >&2
    exit 1
}

# read_version <file> <sed expression>: the one version the file names.
read_version() {
    local version
    version="$(tr -d '\r' < "${repo_dir}/$1" | sed -n "$2")"
    [[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || die "$1 does not name one version (found '${version}')"
    echo "$version"
}

# at_most <a> <b>: version a is b or older.
at_most() {
    [[ "$(printf '%s\n%s\n' "$1" "$2" | sort -V | head -n 1)" == "$1" ]]
}

# covers <version> <range> <patched versions>: the range of an OpenObserve advisory covers the
# version. The ranges are free text, such as ">= 1.0.0, < 1.2.0". One that can't be read, or has no
# upper end, covers the version unless the patched version is the version or older.
covers() {
    local version="$1" range="$2" patched="$3"
    local clause operator bound upper="no" readable="yes"
    local clause_shape='^[[:space:]]*(<=|>=|<|>|=)?[[:space:]]*v?([0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.]+)?)[[:space:]]*$'
    local patched_shape='^[[:space:]]*(>=)?[[:space:]]*v?([0-9]+\.[0-9]+\.[0-9]+)[[:space:]]*$'
    local -a clauses=()

    # All clauses must be readable before one may rule the version out: in text such as
    # "< 1.0.0 or >= 1.1.0" the first part alone says nothing.
    IFS=',' read -r -a clauses <<< "$range"
    [[ ${#clauses[@]} -gt 0 ]] || readable="no"
    for clause in ${clauses[@]+"${clauses[@]}"}; do
        [[ "$clause" =~ $clause_shape ]] || readable="no"
    done

    if [[ "$readable" == "yes" ]]; then
        for clause in "${clauses[@]}"; do
            [[ "$clause" =~ $clause_shape ]]
            operator="${BASH_REMATCH[1]}"
            bound="${BASH_REMATCH[2]}"
            # sort -V puts 1.2.0 before 1.2.0-rc1, so a lower end such as ">= 1.2.0-rc1" is read
            # as ">= 1.2.0".
            [[ "$operator" == ">" && "$bound" == *-* ]] && operator=">="
            case "$operator" in
                "<") [[ "$version" != "$bound" ]] && at_most "$version" "$bound" || return 1; upper="yes" ;;
                "<=") at_most "$version" "$bound" || return 1; upper="yes" ;;
                ">") [[ "$version" != "$bound" ]] && at_most "$bound" "$version" || return 1 ;;
                ">=") at_most "${bound%%-*}" "$version" || return 1 ;;
                *) [[ "$version" == "$bound" ]] || return 1; upper="yes" ;;
            esac
        done
        [[ "$upper" == "yes" ]] && return 0
    fi

    [[ "$patched" =~ $patched_shape ]] && at_most "${BASH_REMATCH[2]}" "$version" && return 1
    return 0
}

zxing="$(read_version src/RSipe.App/wwwroot/scanner/NOTICE.txt 's/.* zxing-wasm \([0-9][0-9.]*\) .*/\1/p')"
openobserve="$(read_version deploy/openobserve.service 's/^# OpenObserve version: \([0-9.]*\)$/\1/p')"
hits=""

# GitHub's database matches npm versions itself.
found="$(gh api --paginate "advisories?ecosystem=npm&affects=zxing-wasm@${zxing}" \
    --jq '.[] | select(.withdrawn_at == null) | .ghsa_id')" || die "could not ask GitHub about zxing-wasm"
for id in $found; do
    hits+="zxing-wasm ${zxing}: https://github.com/advisories/${id}"$'\n'
done

# GitHub's database has none of OpenObserve's advisories, so this reads the ones in its repository.
# shellcheck disable=SC2016 # $id is jq's, not the shell's
rows="$(gh api --paginate "repos/openobserve/openobserve/security-advisories?per_page=100" --jq '
    .[] | select(.withdrawn_at == null) | .ghsa_id as $id
    | (if (.vulnerabilities | length) == 0 then [{}] else .vulnerabilities end)[]
    | select((.package.name // "") | ascii_downcase | . == "" or contains("openobserve"))
    | [$id, (.vulnerable_version_range // ""), (.patched_versions // "")]
    | map(gsub("[|\r\n]"; " ")) | join("|")')" ||
    die "could not ask GitHub about OpenObserve"
[[ -n "$rows" ]] || die "GitHub lists no advisory for OpenObserve at all, so the query no longer works"
while IFS='|' read -r id range patched; do
    patched="${patched%$'\r'}"
    [[ "$SKIP" == *" ${id} "* ]] && continue
    if covers "$openobserve" "$range" "$patched"; then
        hits+="OpenObserve ${openobserve}: https://github.com/openobserve/openobserve/security/advisories/${id} (${range})"$'\n'
    fi
done <<< "$rows"

if [[ -n "$hits" ]]; then
    echo "check-advisories: GitHub has a security advisory for a version the repo uses."
    printf '%s' "$hits"
    echo "For zxing-wasm: copy a fixed release into src/RSipe.App/wwwroot/scanner and update NOTICE.txt."
    echo "For OpenObserve: install a fixed release on the server and update the version in deploy/openobserve.service."
    exit 1
fi

echo "check-advisories: no advisory covers zxing-wasm ${zxing} or OpenObserve ${openobserve}"
