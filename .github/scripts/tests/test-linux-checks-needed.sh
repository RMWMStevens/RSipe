#!/usr/bin/env bash
#
# Runs .github/scripts/linux-checks-needed.sh in a scratch git repo, with a stand-in for gh. Runs on
# Linux and in Git Bash on Windows:
#
#   bash .github/scripts/tests/test-linux-checks-needed.sh

set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
readonly DECIDE_SCRIPT="${script_dir}/../linux-checks-needed.sh"

work="$(mktemp -d)"
trap 'rm -rf -- "$work"' EXIT

# The stand-in: prints STUB_SHA, the head of the last green run, or fails with STUB_EXIT.
gh() {
    (( ${STUB_EXIT:-0} == 0 )) || return "$STUB_EXIT"
    echo "$STUB_SHA"
}
export -f gh

# The cases below are those of a fast run, also when a full CI run runs this test.
export FULL_RUN=false

git_quiet() {
    git -C "${work}/repo" -c user.name=test -c user.email=test@example.com -c commit.gpgsign=false \
        -c core.autocrlf=false "$@" > /dev/null
}

# commit <path>: adds a commit that changes the file.
commit() {
    mkdir -p "$(dirname "${work}/repo/$1")"
    echo "change" >> "${work}/repo/$1"
    git_quiet add -- "$1"
    git_quiet commit -m "change $1"
}

mkdir -p "${work}/repo"
git_quiet init
commit deploy/a.sh
commit .github/b.yml
commit src/c.cs
green="$(git -C "${work}/repo" rev-parse HEAD)"

passed=0
failed=0

# expect <name> <needed> <event> <green sha> <gh exit code> [<changed path>...]: each path is a commit
# on top of the green one.
expect() {
    local name="$1" needed="$2" event="$3" sha="$4" gh_exit="$5" path out got
    shift 5
    git_quiet reset --hard "$green"
    for path in "$@"; do
        commit "$path"
    done

    : > "${work}/output"
    out="$(cd "${work}/repo" && GITHUB_EVENT_NAME="$event" GITHUB_REPOSITORY=example/repo \
        GITHUB_OUTPUT="${work}/output" STUB_SHA="$sha" STUB_EXIT="$gh_exit" bash "$DECIDE_SCRIPT" 2>&1)" || true
    got="$(cat "${work}/output")"

    if [[ "$got" == "needed=${needed}" ]]; then
        echo "ok - ${name}"
        passed=$((passed + 1))
    else
        echo "not ok - ${name}: expected needed=${needed}, got '${got}'"
        printf '%s\n' "$out" | sed 's/^/    | /'
        failed=$((failed + 1))
    fi
}

expect "deploy/ changed" true push "$green" 0 deploy/a.sh
expect ".github/ changed" true push "$green" 0 .github/b.yml
expect "only src/ changed" false push "$green" 0 src/c.cs
expect "deploy/ changed in an older push whose run failed" true push "$green" 0 deploy/a.sh src/c.cs
expect "no green run" true push "" 0 src/c.cs
expect "an unknown commit" true push 0123456789012345678901234567890123456789 0 src/c.cs
expect "gh fails" true push "$green" 1 src/c.cs
expect "a run by hand" true workflow_dispatch "$green" 0
expect "a pull request" true pull_request "$green" 0 src/c.cs
FULL_RUN=true expect "a push in a full run" true push "$green" 0 src/c.cs

echo "${passed} passed, ${failed} failed"
(( failed == 0 ))
