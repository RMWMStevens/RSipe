#!/usr/bin/env bash
#
# Reports the compressed size of the first download of /app, and fails above the budget.
# It counts every file under wwwroot/app/ of the publish output, except .map files and the .br
# and .gz copies, each at the size of its .br copy where one exists. Runs on Linux and in Git
# Bash on Windows:
#
#   bash .github/scripts/check-download-size.sh <publish-dir> [budget-KiB]

set -euo pipefail

readonly DEFAULT_BUDGET_KIB=2900
readonly LARGEST_FILES=10

publish_dir="${1:?usage: check-download-size.sh <publish-dir> [budget-KiB]}"
budget_kib="${2:-$DEFAULT_BUDGET_KIB}"
if [[ ! "$budget_kib" =~ ^[0-9]+$ ]]; then
    echo "size check: the budget must be a whole number of KiB, not '${budget_kib}'" >&2
    exit 2
fi

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
client_project="${script_dir}/../../src/RSipe.Client"
app_dir="${publish_dir}/wwwroot/app"

# Prints a line, and adds it to the job summary in GitHub Actions.
report() {
    echo "$1"
    if [[ -n "${GITHUB_STEP_SUMMARY:-}" ]]; then echo "$1" >> "$GITHUB_STEP_SUMMARY"; fi
}

if [[ ! -d "$client_project" ]]; then
    report "Size check: no client yet (no src/RSipe.Client), so there is nothing to measure."
    exit 0
fi
if [[ ! -d "${app_dir}/_framework" ]]; then
    echo "size check: ${app_dir}/_framework is missing, so the publish holds no client" >&2
    exit 1
fi

# One line per file: "<bytes counted> <path under wwwroot/app>".
sizes="$(cd "$app_dir" && find . -type f ! -name '*.map' ! -name '*.br' ! -name '*.gz' | sort |
    while read -r file; do
        counted="$file"
        if [[ -f "${file}.br" ]]; then counted="${file}.br"; fi
        echo "$(( $(wc -c < "$counted") )) ${file#./}"
    done)"

total_bytes="$(awk '{ sum += $1 } END { print sum + 0 }' <<< "$sizes")"
file_count="$(grep -c . <<< "$sizes" || true)"
kib() { awk -v bytes="$1" 'BEGIN { printf "%.1f", bytes / 1024 }'; }

report "Size check: the first download of /app is $(kib "$total_bytes") KiB in ${file_count} files (budget ${budget_kib} KiB), each file at its .br size where one exists."
report ""
report "Largest files:"
report ""
while read -r bytes file; do
    report "- $(kib "$bytes") KiB \`${file}\`"
done < <(sort -rn <<< "$sizes" | head -n "$LARGEST_FILES")

if (( total_bytes > budget_kib * 1024 )); then
    echo "size check: $(kib "$total_bytes") KiB is above the budget of ${budget_kib} KiB" >&2
    exit 1
fi
