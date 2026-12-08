#!/usr/bin/env bash
#
# Runs .github/scripts/restore-locked.sh with a fake "dotnet" that succeeds or fails. Runs on Linux
# and in Git Bash on Windows:
#
#   bash .github/scripts/tests/test-restore-locked.sh

set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
readonly RESTORE_SCRIPT="${script_dir}/../restore-locked.sh"

work="$(mktemp -d)"
trap 'rm -rf -- "$work"' EXIT

# The fake dotnet: "dotnet --version" prints 10.0.404; any other call logs its arguments and exits
# with the code in FAKE_DOTNET_EXIT.
mkdir -p "${work}/bin"
cat > "${work}/bin/dotnet" <<'EOF'
#!/usr/bin/env bash
if [[ "$1" == "--version" ]]; then echo "10.0.404"; exit 0; fi
echo "$*" >> "${FAKE_DOTNET_LOG}"
exit "${FAKE_DOTNET_EXIT}"
EOF
chmod +x "${work}/bin/dotnet"

passed=0
failed=0

# run_script <fake exit code>: output in $out, exit code in $code, the fake's calls in $calls.
run_script() {
    : > "${work}/calls.log"
    set +e
    out="$(PATH="${work}/bin:${PATH}" FAKE_DOTNET_LOG="${work}/calls.log" FAKE_DOTNET_EXIT="$1" \
        bash "$RESTORE_SCRIPT" RSipe.slnx 2>&1)"
    code=$?
    set -e
    calls="$(cat "${work}/calls.log")"
}

# contains <text> <part>: true when the text holds the part.
contains() { [[ "$1" == *"$2"* ]]; }

# expect <description> <command...>: passes when the command succeeds.
expect() {
    local description="$1"
    shift
    if "$@"; then
        passed=$((passed + 1))
        echo "ok   ${description}"
    else
        failed=$((failed + 1))
        echo "FAIL ${description}"
        echo "     exit ${code}, output: ${out}"
    fi
}

run_script 0
expect "a good restore passes" test "$code" -eq 0
expect "a good restore restores locked" test "$calls" = "restore RSipe.slnx --locked-mode"
expect "a good restore prints no error line" test -z "$out"

run_script 1
expect "a failed restore fails" test "$code" -eq 1
expect "a failed restore prints one error line" test "$(grep -c '^::error::' <<< "$out")" -eq 1
expect "the error line names the SDK" contains "$out" "SDK 10.0.404"
expect "the error line gives the fix" contains "$out" "dotnet restore RSipe.slnx --force-evaluate"

echo "${passed} passed, ${failed} failed"
[[ $failed -eq 0 ]]
