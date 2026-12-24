#!/usr/bin/env bash
#
# Reports the compressed size of the first download of /app, and fails above the budget.
# It counts every file under wwwroot/app/ of the publish output, except .map files and the .br
# and .gz copies, each at the size of its .br copy where one exists. It also adds up the barcode
# reader in wwwroot/scanner the same way (a limit of its own), and fails when the service worker's
# file list names that folder. Runs on Linux and in Git Bash on Windows:
#
#   bash .github/scripts/check-download-size.sh <publish-dir> [budget-KiB]

set -euo pipefail

# Temporary: raised from 3150 on 2026-12-24 (record 21 of docs/decisions/20261207-start-speed.md),
# until the queued investigation into what to cut from the download has run.
readonly DEFAULT_BUDGET_KIB=3200
readonly LARGEST_FILES=10
# Measured 15 Dec 2026 on a local publish: 332.8 KiB (zxing-wasm 3.1.9).
readonly SCANNER_LIMIT_KIB=400

publish_dir="${1:?usage: check-download-size.sh <publish-dir> [budget-KiB]}"
budget_kib="${2:-$DEFAULT_BUDGET_KIB}"
if [[ ! "$budget_kib" =~ ^[0-9]+$ ]]; then
    echo "size check: the budget must be a whole number of KiB, not '${budget_kib}'" >&2
    exit 2
fi

app_dir="${publish_dir}/wwwroot/app"

# Prints a line, and adds it to the job summary in GitHub Actions.
report() {
    echo "$1"
    if [[ -n "${GITHUB_STEP_SUMMARY:-}" ]]; then echo "$1" >> "$GITHUB_STEP_SUMMARY"; fi
}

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

# The barcode reader that a browser without BarcodeDetector loads on its first scan (docs/features/barcode-scan.md). Its files
# sit in wwwroot/scanner, outside the first download, and the service worker must not precache them: each file at its .br size.
scanner_dir="${publish_dir}/wwwroot/scanner"
if [[ ! -d "$scanner_dir" ]]; then
    echo "size check: ${scanner_dir} is missing, so the barcode reader is not checked" >&2
    exit 1
fi
if [[ ! -f "${app_dir}/service-worker-assets.js" ]]; then
    echo "size check: ${app_dir}/service-worker-assets.js is missing, so the service worker's file list is not checked" >&2
    exit 1
fi

scanner_bytes="$(cd "$scanner_dir" && find . -type f ! -name '*.br' ! -name '*.gz' |
    while read -r file; do
        counted="$file"
        if [[ -f "${file}.br" ]]; then counted="${file}.br"; fi
        wc -c < "$counted"
    done | awk '{ sum += $1 } END { print sum + 0 }')"
report ""
report "Barcode reader (loaded on the first scan, not in the first download): $(kib "$scanner_bytes") KiB (limit ${SCANNER_LIMIT_KIB} KiB)."
if (( scanner_bytes > SCANNER_LIMIT_KIB * 1024 )); then
    echo "size check: the barcode reader is $(kib "$scanner_bytes") KiB, above its limit of ${SCANNER_LIMIT_KIB} KiB" >&2
    exit 1
fi
if grep -q 'scanner/' "${app_dir}/service-worker-assets.js"; then
    echo "size check: the service worker's file list names the barcode reader, so every install would download it" >&2
    exit 1
fi
