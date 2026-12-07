#!/usr/bin/env bash
#
# Runs .github/scripts/check-download-size.sh against fake publish folders. Runs on Linux and in
# Git Bash on Windows:
#
#   bash .github/scripts/tests/test-check-download-size.sh

set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
readonly CHECK_SCRIPT="${script_dir}/../check-download-size.sh"

work="$(mktemp -d)"
trap 'rm -rf -- "$work"' EXIT

passed=0
failed=0
cases=0

# The fake publish folder of the running test.
publish=""
# Output and exit code of the last check.
out=""
code=0
test_failed=0

new_case() {
    cases=$((cases + 1))
    publish="${work}/case-${cases}/publish"
    mkdir -p "${publish}/wwwroot/app"
}

# make_file <path under wwwroot/app> <bytes>
make_file() {
    mkdir -p "$(dirname "${publish}/wwwroot/app/$1")"
    head -c "$2" /dev/zero > "${publish}/wwwroot/app/$1"
}

# A small client: 3 counted files, 3584 bytes = 3.5 KiB.
small_client() {
    make_file _framework/a.wasm 4096
    make_file _framework/a.wasm.br 1024      # a.wasm counts at this size
    make_file _framework/a.wasm.gz 2048      # never counted
    make_file _framework/b.js 2048           # no .br copy, so it counts at its own size
    make_file index.html 1000
    make_file index.html.br 512
    make_file js/app.js.map 9999             # never counted
}

# check [budget-KiB]: runs the script; output in $out, exit code in $code.
check() {
    set +e
    out="$(GITHUB_STEP_SUMMARY="${work}/case-${cases}/summary.md" \
        bash "$CHECK_SCRIPT" "$publish" "$@" 2>&1)"
    code=$?
    set -e
}

expect() {
    local description="$1"
    shift
    if ! "$@"; then
        echo "    expected: ${description}" >&2
        test_failed=1
    fi
}

equals() { [[ "$1" == "$2" ]] || { echo "    got: '$1'" >&2; return 1; }; }
contains() { [[ "$1" == *"$2"* ]]; }

run_test() {
    test_failed=0
    out=""
    new_case
    "$1"
    if (( test_failed )); then
        echo "not ok - $1"
        printf '%s\n' "$out" | sed 's/^/    | /'
        failed=$((failed + 1))
    else
        echo "ok - $1"
        passed=$((passed + 1))
    fi
}

test_fails_without_framework_folder() {
    make_file index.html 1000
    check

    expect "exit code 1" equals "$code" 1
    expect "the missing folder is named" contains "$out" "_framework is missing"
}

test_counts_br_sizes_once_and_skips_maps() {
    small_client
    check 4

    expect "exit code 0" equals "$code" 0
    expect "total of 3.5 KiB in 3 files" contains "$out" "is 3.5 KiB in 3 files (budget 4 KiB)"
    expect "a.wasm at its .br size" contains "$out" "- 1.0 KiB \`_framework/a.wasm\`"
    expect "b.js at its own size" contains "$out" "- 2.0 KiB \`_framework/b.js\`"
    expect "the largest file first" equals "$(grep -m1 '^- ' <<< "$out")" "- 2.0 KiB \`_framework/b.js\`"
    expect "the total in the job summary" contains "$(cat "${work}/case-${cases}/summary.md")" "3.5 KiB in 3 files"
}

test_uses_2900_kib_by_default() {
    small_client
    check

    expect "exit code 0" equals "$code" 0
    expect "the default budget is named" contains "$out" "(budget 2900 KiB)"
}

test_fails_above_budget() {
    small_client
    check 3

    expect "exit code 1" equals "$code" 1
    expect "the budget is named" contains "$out" "3.5 KiB is above the budget of 3 KiB"
}

test_refuses_a_budget_that_is_not_a_number() {
    small_client
    check 2.9MB

    expect "exit code 2" equals "$code" 2
    expect "the bad value is named" contains "$out" "not '2.9MB'"
}

run_test test_fails_without_framework_folder
run_test test_counts_br_sizes_once_and_skips_maps
run_test test_uses_2900_kib_by_default
run_test test_fails_above_budget
run_test test_refuses_a_budget_that_is_not_a_number

echo "${passed} passed, ${failed} failed"
(( failed == 0 ))
