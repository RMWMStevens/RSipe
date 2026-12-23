#!/usr/bin/env bash
#
# The helpers that the shell tests in deploy/tests/ share: the counters, the check functions,
# run_test, run_check and finish. A test of a whole server script sources lib-backup.sh or
# lib-deploy.sh, which source this one and define new_server for their fake machine. A test of a
# monthly check sources this file itself. This file is not run on its own.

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

# run_check <name> <expected exit code> <text the output must hold, or empty>: runs the script
# $check with the fake programs of $work/bin first on PATH, and counts the result.
run_check() {
    local name="$1" want_code="$2" want_text="$3"
    code=0
    out="$(PATH="${work}/bin:${PATH}" bash "${check:?}" 2>&1)" || code=$?
    if [[ "$code" -eq "$want_code" && "$out" == *"$want_text"* ]]; then
        echo "ok - ${name}"
        passed=$((passed + 1))
    else
        echo "not ok - ${name}: exit ${code}, wanted ${want_code} with '${want_text}'"
        printf '%s\n' "$out" | sed 's/^/    | /'
        failed=$((failed + 1))
    fi
}

# finish: prints the counts and fails when a test failed.
finish() {
    echo "${passed} passed, ${failed} failed"
    (( failed == 0 ))
}
