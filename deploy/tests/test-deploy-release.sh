#!/usr/bin/env bash
#
# Deploy tests: the releases. Runs deploy/rsipe-com-deploy.sh against fake releases on a fake server:
# a good release goes live, a sick one rolls back and is removed, also when the GitHub job stopped, a
# second deploy at the same time is refused, a migration that fails or hangs changes nothing, bad or
# stalled uploads are refused, and only the newest releases stay. Also checks that the unit files and the
# sudoers rule fit the script. The copy of the database before a migration is in
# test-deploy-copy.sh, and the fake server in lib-deploy.sh. Needs Linux, because the script switches
# a symlink, sqlite3 and flock:
#
#   bash deploy/tests/test-deploy-release.sh

set -euo pipefail

# shellcheck source-path=SCRIPTDIR source=lib-deploy.sh
source "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lib-deploy.sh"

# What the deploy leaves next to releases/, current, data/, backups/ and its lock file: nothing,
# after any deploy.
leftovers() {
    find "${home}/app" -mindepth 1 -maxdepth 1 ! -name releases ! -name data ! -name current ! -name backups \
        ! -name deploy.lock -printf '%f\n' | sort | paste -sd ' ' -
}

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
    expect "the failed release is removed" equals "$(releases)" "$RELEASE_1"
}

test_rolls_back_when_nobody_reads_the_output() {
    make_release good healthy
    make_release sick
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"
    deploy_unread "deploy ${RELEASE_2}" "${work}/sick.tar.gz"

    expect "exit code 1" equals "$code" 1
    expect "the release before is live again" equals "$(live)" "$RELEASE_1"
    expect "the release before was restarted and checked" contains "$(calls)" \
        "health ${RELEASE_2}|restart ${RELEASE_1}|health ${RELEASE_1}"
    expect "the failed release is removed" equals "$(releases)" "$RELEASE_1"
}

test_refuses_a_second_deploy_at_the_same_time() {
    make_release good healthy
    mkdir "${home}/app/staging"
    touch "${home}/app/staging/of-the-first" "${home}/app/upload.tar.gz"

    # Holds the lock as a running deploy does.
    exec 8> "${home}/app/deploy.lock"
    flock -n 8
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"
    exec 8>&-

    expect "exit code 1" equals "$code" 1
    expect "'another deploy' in the output" contains "$out" "deploy: another deploy is running"
    expect "nothing ran" equals "$(calls)" ""
    expect "nothing unpacked" equals "$(releases)" ""
    expect "the first deploy's files stay" equals "$(leftovers)" "staging upload.tar.gz"
    expect "the staging folder is not emptied" test -f "${home}/app/staging/of-the-first"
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
    expect "the failed release is removed" equals "$(releases)" "$RELEASE_1"
}

test_unhealthy_first_release_has_nothing_to_roll_back_to() {
    make_release sick
    deploy "deploy ${RELEASE_1}" "${work}/sick.tar.gz"

    expect "exit code 1" equals "$code" 1
    expect "'did not pass' in the output" contains "$out" "deploy: ${RELEASE_1} did not pass the health check"
    expect "no rollback" not_contains "$out" "rolled back"
    expect "current points at the release, not at itself" equals "$(readlink "${home}/app/current")" \
        "${home}/app/releases/${RELEASE_1}"
    expect "the release stays" equals "$(releases)" "$RELEASE_1"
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

test_refuses_an_oversized_upload() {
    # The same script with a 1 KiB limit, installed in place of the real one.
    sed 's/^readonly MAX_RELEASE_BYTES=.*/readonly MAX_RELEASE_BYTES=1024/' "$DEPLOY_SCRIPT" > "${work}/small-limit-deploy"
    install -m 0755 "${work}/small-limit-deploy" "${server}/usr/local/bin/rsipe-com-deploy"
    head -c 2048 /dev/zero > "${work}/big-upload"
    deploy "deploy ${RELEASE_1}" "${work}/big-upload"

    expect "exit code 1" equals "$code" 1
    expect "the limit is named" contains "$out" "the upload is larger than 1024 bytes"
    expect "nothing unpacked" equals "$(releases)" ""
    expect "no upload left" equals "$(find "${home}/app" -maxdepth 1 \( -name upload.tar.gz -o -name staging \) -print)" ""
}

test_refuses_a_release_that_unpacks_over_the_limit() {
    make_release good healthy
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"
    # 1 MiB of zeros packs to about 1 KiB, so only the unpacked size is over a 64 KiB limit.
    make_release big healthy big
    sed 's/^readonly MAX_RELEASE_BYTES=.*/readonly MAX_RELEASE_BYTES=65536/' "$DEPLOY_SCRIPT" > "${work}/small-limit-deploy"
    install -m 0755 "${work}/small-limit-deploy" "${server}/usr/local/bin/rsipe-com-deploy"
    : > "$log"
    deploy "deploy ${RELEASE_2}" "${work}/big.tar.gz"

    expect "exit code 1" equals "$code" 1
    expect "the limit is named" contains "$out" "the release unpacks to more than 65536 bytes"
    expect "the packed upload is under the limit" test "$(stat -c %s "${work}/big.tar.gz")" -lt 65536
    expect "nothing ran" equals "$(calls)" ""
    expect "the release before is still live" equals "$(live)" "$RELEASE_1"
    expect "nothing of the big release is kept" equals "$(releases)" "$RELEASE_1"
    expect "no staging folder or upload left" equals "$(leftovers)" ""
}

test_gives_up_on_an_upload_that_never_ends() {
    # The same script with a 1 s limit, installed in place of the real one.
    sed 's/^readonly UPLOAD_TIMEOUT=.*/readonly UPLOAD_TIMEOUT=1s/' "$DEPLOY_SCRIPT" > "${work}/short-timeout-deploy"
    install -m 0755 "${work}/short-timeout-deploy" "${server}/usr/local/bin/rsipe-com-deploy"
    # A pipe whose writer sends nothing, as a half open connection. The writer ends by itself, so
    # without the limit the test fails instead of hanging.
    mkfifo "${server}/stalled-upload"
    sleep 10 > "${server}/stalled-upload" &
    deploy "deploy ${RELEASE_1}" "${server}/stalled-upload"
    kill "$!" 2> /dev/null || true

    expect "exit code 1" equals "$code" 1
    expect "the limit is named" contains "$out" "took longer than 1s"
    expect "nothing unpacked" equals "$(releases)" ""
    expect "no staging folder or upload left" equals "$(leftovers)" ""
}

test_refuses_an_upload_that_is_cut_off() {
    make_release good healthy
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"
    head -c $(($(stat -c %s "${work}/good.tar.gz") / 2)) "${work}/good.tar.gz" > "${work}/cut.tar.gz"
    deploy "deploy ${RELEASE_2}" "${work}/cut.tar.gz"

    expect "exit code 1" equals "$code" 1
    expect "the reason is given" contains "$out" "the upload can't be unpacked, it may be cut off; the live release was not changed"
    expect "the release before is still live" equals "$(live)" "$RELEASE_1"
    expect "no folder for the cut off release" equals "$(releases)" "$RELEASE_1"
    expect "no staging folder or upload left" equals "$(leftovers)" ""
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

# The unit files and the sudoers rule must fit what the script and the fakes in lib-deploy.sh assume.
test_setup_files_fit_the_script() {
    local app_unit="${DEPLOY_DIR}/rsipe-com.service"
    local migrate_unit="${DEPLOY_DIR}/rsipe-com-migrate.service"
    local sudoers="${DEPLOY_DIR}/sudoers.rsipe-com"
    local line

    # shellcheck disable=SC2016 # the line as it stands in the script, not expanded
    expect "the script stages in app/staging" grep -qxF 'readonly STAGING_DIR="${APP_DIR}/staging"' "$DEPLOY_SCRIPT"
    # shellcheck disable=SC2016 # the line as it stands in the script, not expanded
    expect "the script keeps copies in app/backups" grep -qxF 'readonly BACKUPS_DIR="${APP_DIR}/backups"' "$DEPLOY_SCRIPT"
    # The loop below checks that the migrate unit has the same line.
    expect "the app and the bundle can write only to app/data, not to the copies" equals \
        "$(grep '^ReadWritePaths=' "$app_unit")" 'ReadWritePaths=/home/__USER__/app/data'
    expect "the unit runs the bundle from app/staging" grep -qxF 'ExecStart=/home/__USER__/app/staging/efbundle' "$migrate_unit"
    expect "the unit works in app/staging" grep -qxF 'WorkingDirectory=/home/__USER__/app/staging' "$migrate_unit"
    expect "the app unit runs in Production" grep -qxF 'Environment=ASPNETCORE_ENVIRONMENT=Production' "$app_unit"
    expect "the migrate unit runs in Production" grep -qxF 'Environment=ASPNETCORE_ENVIRONMENT=Production' "$migrate_unit"
    expect "both units have the same connection string" equals \
        "$(grep '^Environment="ConnectionStrings__RSipe=' "$migrate_unit")" \
        "$(grep '^Environment="ConnectionStrings__RSipe=' "$app_unit")"
    expect "the bundle unpacks into the unit's private /tmp" grep -qxF 'Environment=DOTNET_BUNDLE_EXTRACT_BASE_DIR=/tmp' "$migrate_unit"
    # The sandbox and the limits are the same, but for one line: the bundle makes no socket, so it
    # keeps UMask=0077.
    while read -r line; do
        expect "the migrate unit has '${line}'" grep -qxF "$line" "$migrate_unit"
    done < <(sed -n '/^NoNewPrivileges=/,/^UMask=/p' "$app_unit" | grep -vE '^(#|UMask=)' \
        && grep -E '^(MemoryMax|MemorySwapMax|CPUQuota|TasksMax)=' "$app_unit")
    expect "the app unit has all four limits" equals \
        "$(grep -cE '^(MemoryMax|MemorySwapMax|CPUQuota|TasksMax)=' "$app_unit")" 4
    expect "the app unit lets the group use the socket" grep -qxF 'UMask=0007' "$app_unit"
    expect "the migrate unit keeps the group out" grep -qxF 'UMask=0077' "$migrate_unit"
    expect "the script checks the health on the app's socket" grep -qxF \
        'Environment=ASPNETCORE_URLS=http://unix:/run/rsipe-com/app.sock' "$app_unit"
    expect "sudoers allows the migration" grep -qxF '__USER__ ALL=(root) NOPASSWD: /usr/bin/systemctl start rsipe-com-migrate' "$sudoers"
    expect "sudoers allows the restart" grep -qxF '__USER__ ALL=(root) NOPASSWD: /usr/bin/systemctl restart rsipe-com' "$sudoers"
    expect "sudoers allows nothing else" equals "$(grep -c '^__USER__' "$sudoers")" 2
}

run_test test_setup_files_fit_the_script
run_test test_good_release_goes_live
run_test test_unhealthy_release_rolls_back
run_test test_rollback_to_an_unhealthy_release_says_so
run_test test_rolls_back_when_nobody_reads_the_output
run_test test_refuses_a_second_deploy_at_the_same_time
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
run_test test_refuses_an_oversized_upload
run_test test_refuses_a_release_that_unpacks_over_the_limit
run_test test_gives_up_on_an_upload_that_never_ends
run_test test_refuses_an_upload_that_is_cut_off
run_test test_refuses_without_data_folder
run_test test_keeps_the_newest_three_releases
run_test test_never_deletes_the_live_release

finish
