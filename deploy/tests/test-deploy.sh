#!/usr/bin/env bash
#
# Runs deploy/rsipe-com-deploy.sh against fake releases on a fake server: a temporary home
# folder, a fake sudo that records each service restart, and a fake curl that answers the health
# check. Needs Linux, because the script switches a symlink:
#
#   bash deploy/tests/test-deploy.sh

set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
readonly DEPLOY_SCRIPT="${script_dir}/../rsipe-com-deploy.sh"

work="$(mktemp -d)"
trap 'rm -rf -- "$work"' EXIT

passed=0
failed=0
servers=0

# The fake server of the running test.
server=""
home=""
log=""
# Output and exit code of the last deploy.
out=""
code=0
test_failed=0

new_server() {
    servers=$((servers + 1))
    server="${work}/server-${servers}"
    home="${server}/home"
    log="${server}/calls.log"
    mkdir -p "${home}/app/releases" "${home}/app/data" "${server}/bin"
    : > "$log"

    # Records each restart with the release that is live at that moment.
    cat > "${server}/bin/sudo" << 'EOF'
#!/usr/bin/env bash
[[ "$*" == "-n /usr/bin/systemctl restart rsipe-com" ]] || { echo "fake sudo: unexpected: $*" >&2; exit 1; }
echo "restart $(basename "$(readlink -e "${HOME}/app/current")")" >> "$FAKE_LOG"
EOF

    # Healthy when the live release holds a file named "healthy".
    cat > "${server}/bin/curl" << 'EOF'
#!/usr/bin/env bash
url="${*: -1}"
[[ "$url" == "http://127.0.0.1:5082/api/v1/health" ]] || { echo "fake curl: unexpected url: $url" >&2; exit 2; }
echo "health $(basename "$(readlink -e "${HOME}/app/current")")" >> "$FAKE_LOG"
[[ -f "${HOME}/app/current/healthy" ]] || exit 22
EOF
    chmod 755 "${server}/bin/sudo" "${server}/bin/curl"
}

# make_release <name> [healthy] [migration-fails] [no-app] [no-bundle] [symlink]
# Writes the tarball "${work}/<name>.tar.gz".
make_release() {
    local name="$1"
    shift
    local dir="${work}/build/${name}"
    rm -rf -- "$dir"
    mkdir -p "$dir"
    printf '#!/bin/sh\necho app\n' > "${dir}/RSipe.App"
    # Records the connection string it got, and fails when the release holds "migration-fails".
    cat > "${dir}/efbundle" << 'EOF'
#!/usr/bin/env bash
echo "bundle ${ConnectionStrings__RSipe:-<unset>}" >> "$FAKE_LOG"
[[ ! -f ./migration-fails ]]
EOF
    chmod 644 "${dir}/RSipe.App" "${dir}/efbundle"

    local option
    for option in "$@"; do
        case "$option" in
            healthy) touch "${dir}/healthy" ;;
            migration-fails) touch "${dir}/migration-fails" ;;
            no-app) rm "${dir}/RSipe.App" ;;
            no-bundle) rm "${dir}/efbundle" ;;
            symlink) ln -s /etc/passwd "${dir}/passwd" ;;
            *) echo "make_release: unknown option ${option}" >&2; exit 2 ;;
        esac
    done
    tar -czf "${work}/${name}.tar.gz" -C "$dir" .
}

# deploy <ssh command> <tarball>: runs the script as the forced command of the deploy key would.
deploy() {
    set +e
    out="$(HOME="$home" PATH="${server}/bin:${PATH}" FAKE_LOG="$log" SSH_ORIGINAL_COMMAND="$1" \
        bash "$DEPLOY_SCRIPT" < "$2" 2>&1)"
    code=$?
    set -e
}

# The id of the live release, or nothing.
live() {
    if [[ -L "${home}/app/current" ]]; then basename "$(readlink "${home}/app/current")"; fi
}

releases() {
    find "${home}/app/releases" -mindepth 1 -maxdepth 1 -printf '%f\n' | sort | paste -sd ' ' -
}

calls() {
    paste -sd '|' "$log"
}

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
contains() { [[ "$1" == *"$2"* ]]; }
not_contains() { [[ "$1" != *"$2"* ]]; }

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

readonly R1="20261207100001-aaaaaaa"
readonly R2="20261207100002-bbbbbbb"
readonly R3="20261207100003-ccccccc"
readonly R4="20261207100004-ddddddd"
readonly R5="20261207100005-eeeeeee"

test_good_release_goes_live() {
    make_release good healthy
    deploy "deploy ${R1}" "${work}/good.tar.gz"

    expect "exit code 0" equals "$code" 0
    expect "'is live' in the output" contains "$out" "deploy: ${R1} is live"
    expect "the release is live" equals "$(live)" "$R1"
    expect "bundle with the database path, then restart and health check" equals "$(calls)" \
        "bundle Data Source=${home}/app/data/rsipe.db|restart ${R1}|health ${R1}"
    expect "no bundle left in the release" test ! -e "${home}/app/releases/${R1}/efbundle"
    expect "the app is executable by its owner only" equals "$(stat -c %a "${home}/app/releases/${R1}/RSipe.App")" 700
    expect "no temporary folder left" equals "$(releases)" "$R1"
}

test_unhealthy_release_rolls_back() {
    make_release good healthy
    make_release sick
    deploy "deploy ${R1}" "${work}/good.tar.gz"
    deploy "deploy ${R2}" "${work}/sick.tar.gz"

    expect "exit code 1" equals "$code" 1
    expect "'did not pass' in the output" contains "$out" "deploy: ${R2} did not pass the health check"
    expect "'rolled back' in the output" contains "$out" "deploy: rolled back to ${R1}"
    expect "the release before is live again" equals "$(live)" "$R1"
    expect "restart on the new release, then on the one before" contains "$(calls)" \
        "restart ${R2}|health ${R2}|restart ${R1}"
}

test_unhealthy_first_release_has_nothing_to_roll_back_to() {
    make_release sick
    deploy "deploy ${R1}" "${work}/sick.tar.gz"

    expect "exit code 1" equals "$code" 1
    expect "'did not pass' in the output" contains "$out" "deploy: ${R1} did not pass the health check"
    expect "no rollback" not_contains "$out" "rolled back"
    expect "current points at the release, not at itself" equals "$(readlink "${home}/app/current")" \
        "${home}/app/releases/${R1}"
}

test_failed_migration_changes_nothing() {
    make_release good healthy
    make_release bad-migration healthy migration-fails
    deploy "deploy ${R1}" "${work}/good.tar.gz"
    : > "$log"
    deploy "deploy ${R2}" "${work}/bad-migration.tar.gz"

    expect "exit code 1" equals "$code" 1
    expect "'migration failed' in the output" contains "$out" "the migration failed"
    expect "the bundle ran, and no restart" equals "$(calls)" "bundle Data Source=${home}/app/data/rsipe.db"
    expect "the release before is still live" equals "$(live)" "$R1"
    expect "no folder for the failed release" equals "$(releases)" "$R1"
}

test_refuses_other_commands() {
    make_release good healthy
    local command
    for command in "" "ls" "deploy" "deploy ${R1} extra" "rm -rf /" "deploy ../../etc" \
        "deploy 2026120710000-aaaaaaa" "deploy 20261207100001-AAAAAAA" "deploy 20261207100001-aaaaaa"; do
        deploy "$command" "${work}/good.tar.gz"
        expect "'${command}' is refused" equals "$code" 1
        expect "'${command}' gets a refusal" contains "$out" "deploy: "
    done
    expect "nothing ran" equals "$(calls)" ""
    expect "nothing unpacked" equals "$(releases)" ""
}

test_refuses_a_release_with_a_symlink() {
    make_release linked healthy symlink
    deploy "deploy ${R1}" "${work}/linked.tar.gz"

    expect "exit code 1" equals "$code" 1
    expect "'symlinks' in the output" contains "$out" "the release contains symlinks"
    expect "nothing ran" equals "$(calls)" ""
    expect "nothing unpacked" equals "$(releases)" ""
}

test_refuses_a_release_without_app_or_bundle() {
    make_release no-app healthy no-app
    make_release no-bundle healthy no-bundle
    deploy "deploy ${R1}" "${work}/no-app.tar.gz"
    expect "no app: exit code 1" equals "$code" 1
    expect "no app: named" contains "$out" "the release has no RSipe.App"
    deploy "deploy ${R1}" "${work}/no-bundle.tar.gz"
    expect "no bundle: exit code 1" equals "$code" 1
    expect "no bundle: named" contains "$out" "the release has no efbundle"
    expect "nothing ran" equals "$(calls)" ""
    expect "nothing unpacked" equals "$(releases)" ""
}

test_refuses_an_existing_release() {
    make_release good healthy
    deploy "deploy ${R1}" "${work}/good.tar.gz"
    : > "$log"
    deploy "deploy ${R1}" "${work}/good.tar.gz"

    expect "exit code 1" equals "$code" 1
    expect "'already exists' in the output" contains "$out" "release ${R1} already exists"
    expect "nothing ran" equals "$(calls)" ""
}

test_refuses_an_empty_upload() {
    deploy "deploy ${R1}" /dev/null

    expect "exit code 1" equals "$code" 1
    expect "'empty' in the output" contains "$out" "the upload is empty"
    expect "nothing unpacked" equals "$(releases)" ""
}

test_refuses_without_data_folder() {
    make_release good healthy
    rmdir "${home}/app/data"
    deploy "deploy ${R1}" "${work}/good.tar.gz"

    expect "exit code 1" equals "$code" 1
    expect "the missing folder is named" contains "$out" "the data folder ${home}/app/data is missing"
    expect "nothing ran" equals "$(calls)" ""
}

test_keeps_the_newest_three_releases() {
    make_release good healthy
    local release
    for release in "$R1" "$R2" "$R3" "$R4"; do
        deploy "deploy ${release}" "${work}/good.tar.gz"
    done

    expect "the newest is live" equals "$(live)" "$R4"
    expect "the oldest is gone" equals "$(releases)" "${R2} ${R3} ${R4}"
}

test_never_deletes_the_live_release() {
    make_release good healthy
    local release
    # Each deploy has a lower id than the one before, so the live release sorts oldest.
    for release in "$R5" "$R4" "$R3" "$R2" "$R1"; do
        deploy "deploy ${release}" "${work}/good.tar.gz"
    done

    expect "the last deploy is live" equals "$(live)" "$R1"
    expect "the live release stays next to the newest three" equals "$(releases)" "${R1} ${R3} ${R4} ${R5}"
}

run_test test_good_release_goes_live
run_test test_unhealthy_release_rolls_back
run_test test_unhealthy_first_release_has_nothing_to_roll_back_to
run_test test_failed_migration_changes_nothing
run_test test_refuses_other_commands
run_test test_refuses_a_release_with_a_symlink
run_test test_refuses_a_release_without_app_or_bundle
run_test test_refuses_an_existing_release
run_test test_refuses_an_empty_upload
run_test test_refuses_without_data_folder
run_test test_keeps_the_newest_three_releases
run_test test_never_deletes_the_live_release

echo "${passed} passed, ${failed} failed"
(( failed == 0 ))
