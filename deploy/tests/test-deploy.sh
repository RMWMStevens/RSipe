#!/usr/bin/env bash
#
# Runs deploy/rsipe-com-deploy.sh against fake releases on a fake server: a temporary home
# folder, a fake sudo that plays the migration unit and records each service restart, a fake
# systemctl that reports the migration's result, and a fake curl that answers the health check.
# Also checks that the unit files and the sudoers rule fit the script. Needs Linux, because the
# script switches a symlink:
#
#   bash deploy/tests/test-deploy.sh

set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
readonly DEPLOY_DIR="${script_dir}/.."
readonly DEPLOY_SCRIPT="${DEPLOY_DIR}/rsipe-com-deploy.sh"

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

    # Runs the bundle as rsipe-com-migrate.service does: in its WorkingDirectory, with its
    # connection string, both read from the unit file. Keeps the result; a release that holds
    # "migration-hangs" ends as a time-out, and a server with "no-migrate-unit" has no unit.
    # Records each restart with the release that is live at that moment.
    cat > "${server}/bin/sudo" << 'EOF'
#!/usr/bin/env bash
unit_value() { sed -n "s|^$1||p" "$FAKE_MIGRATE_UNIT" | sed "s|/home/__USER__|${HOME}|g"; }
case "$*" in
    "-n /usr/bin/systemctl start rsipe-com-migrate")
        if [[ -f "${FAKE_LOG%/*}/no-migrate-unit" ]]; then
            echo "Failed to start rsipe-com-migrate.service: Unit rsipe-com-migrate.service not found." >&2
            exit 5
        fi
        work_dir="$(unit_value 'WorkingDirectory=')"
        connection="$(unit_value 'Environment="ConnectionStrings__RSipe=' | sed 's|"$||')"
        if (cd "$work_dir" && ConnectionStrings__RSipe="$connection" ./efbundle); then
            result=success
        else
            result=exit-code
        fi
        if [[ -f "${work_dir}/migration-hangs" ]]; then result=timeout; fi
        echo "$result" > "${FAKE_LOG%/*}/migrate-result"
        [[ "$result" == "success" ]]
        ;;
    "-n /usr/bin/systemctl restart rsipe-com")
        echo "restart $(basename "$(readlink -e "${HOME}/app/current")")" >> "$FAKE_LOG"
        ;;
    *)
        echo "fake sudo: unexpected: $*" >&2
        exit 1
        ;;
esac
EOF

    cat > "${server}/bin/systemctl" << 'EOF'
#!/usr/bin/env bash
[[ "$*" == "show -p Result --value rsipe-com-migrate" ]] || { echo "fake systemctl: unexpected: $*" >&2; exit 1; }
# systemd reports success for a unit that never ran.
cat "${FAKE_LOG%/*}/migrate-result" 2> /dev/null || echo success
EOF

    # Healthy when the live release holds a file named "healthy".
    cat > "${server}/bin/curl" << 'EOF'
#!/usr/bin/env bash
url="${*: -1}"
[[ "$url" == "http://127.0.0.1:5082/api/v1/health" ]] || { echo "fake curl: unexpected url: $url" >&2; exit 2; }
echo "health $(basename "$(readlink -e "${HOME}/app/current")")" >> "$FAKE_LOG"
[[ -f "${HOME}/app/current/healthy" ]] || exit 22
EOF
    chmod 755 "${server}/bin/sudo" "${server}/bin/systemctl" "${server}/bin/curl"
}

# make_release <name> [healthy] [migration-fails] [migration-hangs] [no-app] [no-bundle] [symlink]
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
            migration-hangs) touch "${dir}/migration-hangs" ;;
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
    out="$(HOME="$home" PATH="${server}/bin:${PATH}" FAKE_LOG="$log" \
        FAKE_MIGRATE_UNIT="${DEPLOY_DIR}/rsipe-com-migrate.service" SSH_ORIGINAL_COMMAND="$1" \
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

# What the deploy leaves next to releases/, current and data/: nothing, after any deploy.
leftovers() {
    find "${home}/app" -mindepth 1 -maxdepth 1 ! -name releases ! -name data ! -name current -printf '%f\n' \
        | sort | paste -sd ' ' -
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

readonly RELEASE_1="20261207100001-aaaaaaa"
readonly RELEASE_2="20261207100002-bbbbbbb"
readonly RELEASE_3="20261207100003-ccccccc"
readonly RELEASE_4="20261207100004-ddddddd"
readonly RELEASE_5="20261207100005-eeeeeee"

test_good_release_goes_live() {
    make_release good healthy
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"

    expect "exit code 0" equals "$code" 0
    expect "'is live' in the output" contains "$out" "deploy: ${RELEASE_1} is live"
    expect "the release is live" equals "$(live)" "$RELEASE_1"
    expect "bundle with the database path, then restart and health check" equals "$(calls)" \
        "bundle Data Source=${home}/app/data/rsipe.db|restart ${RELEASE_1}|health ${RELEASE_1}"
    expect "no bundle left in the release" test ! -e "${home}/app/releases/${RELEASE_1}/efbundle"
    expect "the app is executable by its owner only" equals "$(stat -c %a "${home}/app/releases/${RELEASE_1}/RSipe.App")" 700
    expect "no staging folder or upload left" equals "$(leftovers)" ""
    expect "only the release in releases/" equals "$(releases)" "$RELEASE_1"
}

test_unhealthy_release_rolls_back() {
    make_release good healthy
    make_release sick
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"
    deploy "deploy ${RELEASE_2}" "${work}/sick.tar.gz"

    expect "exit code 1" equals "$code" 1
    expect "'did not pass' in the output" contains "$out" "deploy: ${RELEASE_2} did not pass the health check"
    expect "'rolled back' in the output" contains "$out" "deploy: rolled back to ${RELEASE_1}"
    expect "the release before is healthy" not_contains "$out" "not healthy either"
    expect "the release before is live again" equals "$(live)" "$RELEASE_1"
    expect "restart and health check on the new release, then on the one before" contains "$(calls)" \
        "restart ${RELEASE_2}|health ${RELEASE_2}|restart ${RELEASE_1}|health ${RELEASE_1}"
}

test_rollback_to_an_unhealthy_release_says_so() {
    make_release good healthy
    make_release sick
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"
    rm "${home}/app/releases/${RELEASE_1}/healthy"
    deploy "deploy ${RELEASE_2}" "${work}/sick.tar.gz"

    expect "exit code 1" equals "$code" 1
    expect "'not healthy either' in the output" contains "$out" \
        "deploy: rolled back to ${RELEASE_1}, but it is not healthy either"
    expect "the release before is live again" equals "$(live)" "$RELEASE_1"
}

test_unhealthy_first_release_has_nothing_to_roll_back_to() {
    make_release sick
    deploy "deploy ${RELEASE_1}" "${work}/sick.tar.gz"

    expect "exit code 1" equals "$code" 1
    expect "'did not pass' in the output" contains "$out" "deploy: ${RELEASE_1} did not pass the health check"
    expect "no rollback" not_contains "$out" "rolled back"
    expect "current points at the release, not at itself" equals "$(readlink "${home}/app/current")" \
        "${home}/app/releases/${RELEASE_1}"
}

test_failed_migration_changes_nothing() {
    make_release good healthy
    make_release bad-migration healthy migration-fails
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"
    : > "$log"
    deploy "deploy ${RELEASE_2}" "${work}/bad-migration.tar.gz"

    expect "exit code 1" equals "$code" 1
    expect "'migration failed' with its result" contains "$out" "the migration failed (result: exit-code)"
    expect "where its output is" contains "$out" "journalctl -u rsipe-com-migrate"
    expect "no staging folder or upload left" equals "$(leftovers)" ""
    expect "the bundle ran, and no restart" equals "$(calls)" "bundle Data Source=${home}/app/data/rsipe.db"
    expect "the release before is still live" equals "$(live)" "$RELEASE_1"
    expect "no folder for the failed release" equals "$(releases)" "$RELEASE_1"
}

test_hanging_migration_changes_nothing() {
    make_release good healthy
    make_release hanging-migration healthy migration-hangs
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"
    : > "$log"
    deploy "deploy ${RELEASE_2}" "${work}/hanging-migration.tar.gz"

    expect "exit code 1" equals "$code" 1
    expect "the time limit is named" contains "$out" "did not finish within the time limit of rsipe-com-migrate.service"
    expect "the lock is named, with its docs" contains "$out" "#concurrent-migrations-protection"
    expect "the bundle ran, and no restart" equals "$(calls)" "bundle Data Source=${home}/app/data/rsipe.db"
    expect "the release before is still live" equals "$(live)" "$RELEASE_1"
    expect "no folder for the failed release" equals "$(releases)" "$RELEASE_1"
}

test_missing_migrate_unit_changes_nothing() {
    make_release good healthy
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"
    : > "$log"
    touch "${server}/no-migrate-unit"
    rm "${server}/migrate-result"
    deploy "deploy ${RELEASE_2}" "${work}/good.tar.gz"

    expect "exit code 1" equals "$code" 1
    expect "the start error is shown" contains "$out" "Unit rsipe-com-migrate.service not found"
    expect "'could not start' in the output" contains "$out" "could not start rsipe-com-migrate.service"
    expect "no 'result: success'" not_contains "$out" "result: success"
    expect "nothing ran" equals "$(calls)" ""
    expect "the release before is still live" equals "$(live)" "$RELEASE_1"
    expect "no folder for the failed release" equals "$(releases)" "$RELEASE_1"
}

test_clears_what_a_stopped_deploy_left() {
    make_release good healthy
    mkdir -p "${home}/app/staging"
    touch "${home}/app/staging/stale-file" "${home}/app/upload.tar.gz"
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"

    expect "exit code 0" equals "$code" 0
    expect "the stale file is not in the release" test ! -e "${home}/app/releases/${RELEASE_1}/stale-file"
    expect "no staging folder or upload left" equals "$(leftovers)" ""
}

test_refuses_other_commands() {
    make_release good healthy
    local command
    for command in "" "ls" "deploy" "deploy ${RELEASE_1} extra" "rm -rf /" "deploy ../../etc" \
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
    deploy "deploy ${RELEASE_1}" "${work}/linked.tar.gz"

    expect "exit code 1" equals "$code" 1
    expect "'symlinks' in the output" contains "$out" "the release contains symlinks"
    expect "nothing ran" equals "$(calls)" ""
    expect "nothing unpacked" equals "$(releases)" ""
}

test_refuses_a_release_without_app_or_bundle() {
    make_release no-app healthy no-app
    make_release no-bundle healthy no-bundle
    deploy "deploy ${RELEASE_1}" "${work}/no-app.tar.gz"
    expect "no app: exit code 1" equals "$code" 1
    expect "no app: named" contains "$out" "the release has no RSipe.App"
    deploy "deploy ${RELEASE_1}" "${work}/no-bundle.tar.gz"
    expect "no bundle: exit code 1" equals "$code" 1
    expect "no bundle: named" contains "$out" "the release has no efbundle"
    expect "nothing ran" equals "$(calls)" ""
    expect "nothing unpacked" equals "$(releases)" ""
}

test_refuses_an_existing_release() {
    make_release good healthy
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"
    : > "$log"
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"

    expect "exit code 1" equals "$code" 1
    expect "'already exists' in the output" contains "$out" "release ${RELEASE_1} already exists"
    expect "nothing ran" equals "$(calls)" ""
}

test_refuses_an_empty_upload() {
    deploy "deploy ${RELEASE_1}" /dev/null

    expect "exit code 1" equals "$code" 1
    expect "'empty' in the output" contains "$out" "the upload is empty"
    expect "nothing unpacked" equals "$(releases)" ""
}

test_refuses_without_data_folder() {
    make_release good healthy
    rmdir "${home}/app/data"
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"

    expect "exit code 1" equals "$code" 1
    expect "the missing folder is named" contains "$out" "the data folder ${home}/app/data is missing"
    expect "nothing ran" equals "$(calls)" ""
}

test_keeps_the_newest_three_releases() {
    make_release good healthy
    local release
    for release in "$RELEASE_1" "$RELEASE_2" "$RELEASE_3" "$RELEASE_4"; do
        deploy "deploy ${release}" "${work}/good.tar.gz"
    done

    expect "the newest is live" equals "$(live)" "$RELEASE_4"
    expect "the oldest is gone" equals "$(releases)" "${RELEASE_2} ${RELEASE_3} ${RELEASE_4}"
}

test_never_deletes_the_live_release() {
    make_release good healthy
    local release
    # Each deploy has a lower id than the one before, so the live release sorts oldest.
    for release in "$RELEASE_5" "$RELEASE_4" "$RELEASE_3" "$RELEASE_2" "$RELEASE_1"; do
        deploy "deploy ${release}" "${work}/good.tar.gz"
    done

    expect "the last deploy is live" equals "$(live)" "$RELEASE_1"
    expect "the live release stays next to the newest three" equals "$(releases)" "${RELEASE_1} ${RELEASE_3} ${RELEASE_4} ${RELEASE_5}"
}

# The unit files and the sudoers rule must fit what the script and the fakes above assume.
test_setup_files_fit_the_script() {
    local app_unit="${DEPLOY_DIR}/rsipe-com.service"
    local migrate_unit="${DEPLOY_DIR}/rsipe-com-migrate.service"
    local sudoers="${DEPLOY_DIR}/sudoers.rsipe-com"
    local line

    # shellcheck disable=SC2016 # the line as it stands in the script, not expanded
    expect "the script stages in app/staging" grep -qxF 'readonly STAGING_DIR="${APP_DIR}/staging"' "$DEPLOY_SCRIPT"
    expect "the unit runs the bundle from app/staging" grep -qxF 'ExecStart=/home/__USER__/app/staging/efbundle' "$migrate_unit"
    expect "the unit works in app/staging" grep -qxF 'WorkingDirectory=/home/__USER__/app/staging' "$migrate_unit"
    expect "the app unit runs in Production" grep -qxF 'Environment=ASPNETCORE_ENVIRONMENT=Production' "$app_unit"
    expect "the migrate unit runs in Production" grep -qxF 'Environment=ASPNETCORE_ENVIRONMENT=Production' "$migrate_unit"
    expect "both units have the same connection string" equals \
        "$(grep '^Environment="ConnectionStrings__RSipe=' "$migrate_unit")" \
        "$(grep '^Environment="ConnectionStrings__RSipe=' "$app_unit")"
    expect "the bundle unpacks into the unit's private /tmp" grep -qxF 'Environment=DOTNET_BUNDLE_EXTRACT_BASE_DIR=/tmp' "$migrate_unit"
    while read -r line; do
        expect "the migrate unit has '${line}'" grep -qxF "$line" "$migrate_unit"
    done < <(sed -n '/^NoNewPrivileges=/,/^UMask=/p' "$app_unit")
    expect "sudoers allows the migration" grep -qxF '__USER__ ALL=(root) NOPASSWD: /usr/bin/systemctl start rsipe-com-migrate' "$sudoers"
    expect "sudoers allows the restart" grep -qxF '__USER__ ALL=(root) NOPASSWD: /usr/bin/systemctl restart rsipe-com' "$sudoers"
    expect "sudoers allows nothing else" equals "$(grep -c '^__USER__' "$sudoers")" 2
}

run_test test_setup_files_fit_the_script
run_test test_good_release_goes_live
run_test test_unhealthy_release_rolls_back
run_test test_rollback_to_an_unhealthy_release_says_so
run_test test_unhealthy_first_release_has_nothing_to_roll_back_to
run_test test_failed_migration_changes_nothing
run_test test_hanging_migration_changes_nothing
run_test test_missing_migrate_unit_changes_nothing
run_test test_clears_what_a_stopped_deploy_left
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
