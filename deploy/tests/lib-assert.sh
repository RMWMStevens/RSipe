#!/usr/bin/env bash
#
# The helpers that the shell tests in deploy/tests/ share: the counters, the check functions, run_test
# and finish. A test file sources lib-backup.sh or lib-deploy.sh, which source this one and define
# new_server for their fake machine. This file is not run on its own.

# shellcheck disable=SC2034 # the variables are used by the files that source this one
work="$(mktemp -d)"
trap 'rm -rf -- "$work"' EXIT

passed=0
failed=0
servers=0

# Output and exit code of the last run.
out=""
code=0
test_failed=0

# expect <description> <command...>: marks the test failed when the command fails.
expect() {
    local description="$1"
    shift
    if ! "$@"; then
        echo "    expected: ${description}" >&2
        test_failed=1
    fi
}

equals() { [[ "$1" == "$2" ]] || { echo "    got: '$1'" >&2; return 1; }; }
matches() { [[ "$1" =~ $2 ]] || { echo "    got: '$1'" >&2; return 1; }; }
contains() { [[ "$1" == *"$2"* ]]; }
not_contains() { [[ "$1" != *"$2"* ]]; }
empty_dir() { [[ -z "$(find "$1" -mindepth 1 -print -quit)" ]]; }

# run_test <function>: makes a fresh fake machine with new_server, runs the test and counts it.
run_test() {
    test_failed=0
    out=""
    new_server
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

# finish: prints the counts and fails when a test failed.
finish() {
    echo "${passed} passed, ${failed} failed"
    (( failed == 0 ))
}
