#!/usr/bin/env bash
#
# Runs deploy/rsipe-com-deploy.sh against fake releases on a fake server: a temporary home
# folder, a fake sudo that plays the migration unit and records each service restart, a fake
# systemctl that reports the migration's result, and a fake curl that answers the health check.
# The deploy script and its copy step are installed side by side, as on the server, and the copy
# step runs the real sqlite3 on a real database. Also checks that the unit files and the sudoers
# rule fit the script. Needs Linux, because the script switches a symlink, and sqlite3:
#
#   bash deploy/tests/test-deploy.sh

set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
readonly DEPLOY_DIR="${script_dir}/.."
readonly DEPLOY_SCRIPT="${DEPLOY_DIR}/rsipe-com-deploy.sh"
readonly DB_COPY_SCRIPT="${DEPLOY_DIR}/rsipe-com-db-copy.sh"

SQLITE3="$(command -v sqlite3)" || { echo "test-deploy: sqlite3 is missing: install it with 'sudo apt install sqlite3'" >&2; exit 1; }
readonly SQLITE3

work="$(mktemp -d)"
trap 'rm -rf -- "$work"' EXIT

# A PATH with every program of /usr/bin except sqlite3, for the test without it.
readonly NO_SQLITE_BIN="${work}/no-sqlite-bin"
mkdir "$NO_SQLITE_BIN"
for program in /usr/bin/*; do
    [[ "${program##*/}" == "sqlite3" ]] || ln -s "$program" "${NO_SQLITE_BIN}/${program##*/}"
done

passed=0
failed=0
servers=0

# The fake server of the running test.
server=""
home=""
log=""
database=""
backups=""
# The PATH after the fakes; a test can drop sqlite3 from it.
system_path=""
# Output and exit code of the last deploy.
out=""
code=0
test_failed=0

new_server() {
    servers=$((servers + 1))
    server="${work}/server-${servers}"
    home="${server}/home"
    log="${server}/calls.log"
    database="${home}/app/data/rsipe.db"
    backups="${home}/app/backups"
    system_path="$PATH"
    mkdir -p "${home}/app/releases" "${home}/app/data" "${server}/bin" "${server}/usr/local/bin"
    : > "$log"

    # As on the server: both scripts in one folder, under their installed names.
    install -m 0755 "$DEPLOY_SCRIPT" "${server}/usr/local/bin/rsipe-com-deploy"
    install -m 0755 "$DB_COPY_SCRIPT" "${server}/usr/local/bin/rsipe-com-db-copy"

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

# make_release <name> [healthy] [adds-migration] [migration-fails] [migration-hangs] [no-app] [no-bundle] [symlink]
# Writes the tarball "${work}/<name>.tar.gz".
make_release() {
    local name="$1"
    shift
    local dir="${work}/build/${name}"
    rm -rf -- "$dir"
    mkdir -p "$dir"
    printf '#!/bin/sh\necho app\n' > "${dir}/RSipe.App"
    # Records the connection string it got. When the database exists, a release that holds
    # "adds-migration" adds a table and its history row, and one that holds "migration-fails"
    # adds a table and then fails, as a migration that stops half way.
    cat > "${dir}/efbundle" << 'EOF'
#!/usr/bin/env bash
echo "bundle ${ConnectionStrings__RSipe:-<unset>}" >> "$FAKE_LOG"
database="${ConnectionStrings__RSipe#Data Source=}"
if [[ -f "$database" && -f ./adds-migration ]]; then
    sqlite3 "$database" "CREATE TABLE Tags (Id INTEGER PRIMARY KEY);
        INSERT INTO __EFMigrationsHistory VALUES ('20261209000000_AddTags', '10.0.15');"
fi
if [[ -f "$database" && -f ./migration-fails ]]; then
    sqlite3 "$database" "CREATE TABLE Half (Id INTEGER PRIMARY KEY);"
fi
[[ ! -f ./migration-fails ]]
EOF
    chmod 644 "${dir}/RSipe.App" "${dir}/efbundle"

    local option
    for option in "$@"; do
        case "$option" in
            healthy) touch "${dir}/healthy" ;;
            adds-migration) touch "${dir}/adds-migration" ;;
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
    out="$(HOME="$home" PATH="${server}/bin:${system_path}" FAKE_LOG="$log" \
        FAKE_MIGRATE_UNIT="${DEPLOY_DIR}/rsipe-com-migrate.service" SSH_ORIGINAL_COMMAND="$1" \
        "${server}/usr/local/bin/rsipe-com-deploy" < "$2" 2>&1)"
    code=$?
    set -e
}

# A database as the app leaves it: WAL mode, two applied migrations and three recipes.
seed_database() {
    "$SQLITE3" "$database" "PRAGMA journal_mode=WAL;
        CREATE TABLE __EFMigrationsHistory (MigrationId TEXT PRIMARY KEY, ProductVersion TEXT NOT NULL);
        INSERT INTO __EFMigrationsHistory VALUES ('20261206232257_Initial', '10.0.15'), ('20261208041948_AddRecipes', '10.0.15');
        CREATE TABLE Recipes (Id INTEGER PRIMARY KEY, Title TEXT NOT NULL);
        INSERT INTO Recipes (Title) VALUES ('Pancakes'), ('Lasagne'), ('Soup');" > /dev/null
}

query() { "$SQLITE3" -batch "$1" "$2"; }

history_of() {
    query "$1" "SELECT group_concat(MigrationId, ' ') FROM (SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId);"
}

# What the database holds, schema and rows, as one hash: unlike the file's, it doesn't change when
# SQLite folds the WAL file into the database.
content() { query "$1" .dump | sha256sum | cut -d' ' -f1; }

copies() {
    if [[ -d "$backups" ]]; then find "$backups" -mindepth 1 -maxdepth 1 -printf '%f\n' | sort | paste -sd ' ' -; fi
}

# A copy's name for a time some days ago: <yyyyMMddHHmmss>-<release id>.db
copy_name() { echo "$(date -u -d "$1 days ago" +%Y%m%d%H%M%S)-${RELEASE_1}.db"; }

# The id of the live release, or nothing.
live() {
    if [[ -L "${home}/app/current" ]]; then basename "$(readlink "${home}/app/current")"; fi
}

releases() {
    find "${home}/app/releases" -mindepth 1 -maxdepth 1 -printf '%f\n' | sort | paste -sd ' ' -
}

# What the deploy leaves next to releases/, current, data/ and backups/: nothing, after any deploy.
leftovers() {
    find "${home}/app" -mindepth 1 -maxdepth 1 ! -name releases ! -name data ! -name current ! -name backups \
        -printf '%f\n' | sort | paste -sd ' ' -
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
matches() { [[ "$1" =~ $2 ]] || { echo "    got: '$1'" >&2; return 1; }; }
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

test_refuses_an_oversized_upload() {
    # The same script with a 1 KiB limit, installed in place of the real one.
    sed 's/^readonly MAX_UPLOAD_BYTES=.*/readonly MAX_UPLOAD_BYTES=1024/' "$DEPLOY_SCRIPT" > "${work}/small-limit-deploy"
    install -m 0755 "${work}/small-limit-deploy" "${server}/usr/local/bin/rsipe-com-deploy"
    head -c 2048 /dev/zero > "${work}/big-upload"
    deploy "deploy ${RELEASE_1}" "${work}/big-upload"

    expect "exit code 1" equals "$code" 1
    expect "the limit is named" contains "$out" "the upload is larger than 1024 bytes"
    expect "nothing unpacked" equals "$(releases)" ""
    expect "no upload left" equals "$(find "${home}/app" -maxdepth 1 \( -name upload.tar.gz -o -name staging \) -print)" ""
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

test_copies_the_database_before_a_migration() {
    seed_database
    make_release good healthy
    make_release migrating healthy adds-migration
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"
    deploy "deploy ${RELEASE_2}" "${work}/migrating.tar.gz"

    local copy
    copy="${backups}/$(copies)"
    expect "exit code 0" equals "$code" 0
    expect "the release is live" equals "$(live)" "$RELEASE_2"
    expect "one copy, named by the time and the release before" \
        matches "$(copies)" "^[0-9]{14}-${RELEASE_1}\.db$"
    expect "the output names the copy" contains "$out" "deploy: kept the copy from before the migration: ${copy}"
    expect "the copy passes its check" equals "$(query "$copy" 'PRAGMA quick_check;')" "ok"
    expect "the copy has the rows" equals "$(query "$copy" 'SELECT group_concat(Title) FROM Recipes;')" \
        "Pancakes,Lasagne,Soup"
    expect "the copy has the history from before the migration" equals "$(history_of "$copy")" \
        "20261206232257_Initial 20261208041948_AddRecipes"
    expect "the live database has the new migration" equals "$(history_of "$database")" \
        "20261206232257_Initial 20261208041948_AddRecipes 20261209000000_AddTags"
    expect "only the owner can read the copy" equals "$(stat -c %a "$copy")" 600
    expect "only the owner can open the backups folder" equals "$(stat -c %a "$backups")" 700
}

test_removes_the_copy_when_no_migration_ran() {
    seed_database
    make_release good healthy
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"

    expect "exit code 0" equals "$code" 0
    expect "the copy was made" contains "$out" "deploy: copying the database to ${backups}/"
    expect "'removed' in the output" contains "$out" "deploy: no migration ran, so the copy is removed"
    expect "no copy left" equals "$(copies)" ""
    expect "the release is live" equals "$(live)" "$RELEASE_1"
}

test_keeps_the_copy_when_the_migration_fails() {
    seed_database
    make_release good healthy
    make_release bad-migration healthy migration-fails
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"
    deploy "deploy ${RELEASE_2}" "${work}/bad-migration.tar.gz"

    local copy
    copy="${backups}/$(copies)"
    expect "exit code 1" equals "$code" 1
    expect "one copy, named by the release before" matches "$(copies)" "^[0-9]{14}-${RELEASE_1}\.db$"
    expect "the output names the copy and the restore" contains "$out" \
        "deploy: kept the copy from before the migration: ${copy}. To put it back, see docs/migrations.md"
    expect "'migration failed' in the output" contains "$out" "the migration failed (result: exit-code)"
    expect "the half migration is in the live database" equals "$(query "$database" "SELECT count(*) FROM sqlite_master WHERE name = 'Half';")" 1
    expect "the copy is from before it" equals "$(query "$copy" "SELECT count(*) FROM sqlite_master WHERE name = 'Half';")" 0
    expect "the release before is still live" equals "$(live)" "$RELEASE_1"
}

test_makes_no_copy_without_a_database() {
    make_release good healthy
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"

    expect "exit code 0" equals "$code" 0
    expect "the output says why" contains "$out" "deploy: no database at ${database} yet, so no copy before the migration"
    expect "no backups folder" test ! -e "$backups"
    expect "the release is live" equals "$(live)" "$RELEASE_1"
}

test_keeps_the_copy_when_the_history_cannot_be_read() {
    "$SQLITE3" "$database" "CREATE TABLE Recipes (Id INTEGER PRIMARY KEY, Title TEXT NOT NULL);"
    make_release good healthy
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"

    expect "exit code 0" equals "$code" 0
    expect "the output says why" contains "$out" "deploy: could not read the migration history (see above), so the copy is kept:"
    expect "one copy" matches "$(copies)" "^[0-9]{14}-none\.db$"
    expect "the release is live" equals "$(live)" "$RELEASE_1"
}

test_stops_when_the_backups_folder_cannot_be_made() {
    seed_database
    make_release good healthy
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"
    : > "$log"
    local before
    before="$(content "$database")"
    rmdir "$backups"
    : > "$backups"
    deploy "deploy ${RELEASE_2}" "${work}/good.tar.gz"

    expect "the folder is named" contains "$out" "deploy: could not make ${backups} (see above)"
    expect "exit code 1" equals "$code" 1
    expect "the release before is still live" equals "$(live)" "$RELEASE_1"
    expect "no bundle and no restart" equals "$(calls)" ""
    expect "the database is unchanged" equals "$(content "$database")" "$before"
}

# Checks that the last deploy stopped before the migration and changed nothing.
expect_stopped_before_the_migration() {
    local before="$1"
    expect "exit code 1" equals "$code" 1
    expect "the live release was not changed" contains "$out" "the live release was not changed"
    expect "the release before is still live" equals "$(live)" "$RELEASE_1"
    expect "no folder for the new release" equals "$(releases)" "$RELEASE_1"
    expect "no bundle and no restart" equals "$(calls)" ""
    expect "the database is unchanged" equals "$(content "$database")" "$before"
    expect "no copy and no temporary file" equals "$(copies)" ""
}

test_stops_without_sqlite3() {
    seed_database
    make_release good healthy
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"
    : > "$log"
    local before
    before="$(content "$database")"
    system_path="$NO_SQLITE_BIN"
    deploy "deploy ${RELEASE_2}" "${work}/good.tar.gz"

    expect "how to install it" contains "$out" "db-copy: sqlite3 is missing: install it with 'sudo apt install sqlite3'"
    expect_stopped_before_the_migration "$before"
}

test_stops_without_the_copy_step() {
    seed_database
    make_release good healthy
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"
    : > "$log"
    local before
    before="$(content "$database")"
    rm "${server}/usr/local/bin/rsipe-com-db-copy"
    deploy "deploy ${RELEASE_2}" "${work}/good.tar.gz"

    expect "where to install it" contains "$out" \
        "the copy step ${server}/usr/local/bin/rsipe-com-db-copy is missing: install deploy/rsipe-com-db-copy.sh there"
    expect_stopped_before_the_migration "$before"
}

test_stops_when_the_copy_fails() {
    make_release good healthy
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"
    : > "$log"
    printf 'not a database%.0s' {1..300} > "$database"
    local before
    before="$(sha256sum < "$database")"
    deploy "deploy ${RELEASE_2}" "${work}/good.tar.gz"

    expect "the copy step's error" contains "$out" "file is not a database"
    expect "what to check" contains "$out" "db-copy: the copy of ${database} to "
    expect "'could not copy' in the output" contains "$out" "deploy: could not copy the database (see above)"
    expect "the file is unchanged" equals "$(sha256sum < "$database")" "$before"
    expect "exit code 1" equals "$code" 1
    expect "the release before is still live" equals "$(live)" "$RELEASE_1"
    expect "no bundle and no restart" equals "$(calls)" ""
    expect "no copy and no temporary file" equals "$(copies)" ""
}

test_stops_when_the_copy_fails_its_check() {
    seed_database
    make_release good healthy
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"
    : > "$log"
    local before
    before="$(content "$database")"
    # A sqlite3 that reports a damaged copy, and runs the real one for everything else.
    cat > "${server}/bin/sqlite3" << EOF
#!/usr/bin/env bash
if [[ "\${*: -1}" == "PRAGMA quick_check;" ]]; then
    printf '*** in database main ***\nPage 7: btreeInitPage() returns error code 11\n'
    exit 0
fi
exec "${SQLITE3}" "\$@"
EOF
    chmod 755 "${server}/bin/sqlite3"
    deploy "deploy ${RELEASE_2}" "${work}/good.tar.gz"

    expect "the check's first line" contains "$out" \
        "db-copy: the copy did not pass PRAGMA quick_check: *** in database main ***."
    expect "how to check the database" contains "$out" "may be damaged: check it with sqlite3 -safe"
    expect_stopped_before_the_migration "$before"
}

test_keeps_the_newest_five_copies() {
    seed_database
    make_release good healthy
    make_release migrating healthy adds-migration
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"
    mkdir -p "${backups}/replaced-20261201000000"
    : > "${backups}/notes.txt"
    local day
    local -A name
    for day in 1 2 3 4 5 6; do
        name[$day]="$(copy_name "$day")"
        : > "${backups}/${name[$day]}"
    done
    deploy "deploy ${RELEASE_2}" "${work}/migrating.tar.gz"

    expect "exit code 0" equals "$code" 0
    expect "the new copy and the newest four stay; other files stay" matches "$(copies)" \
        "^${name[4]} ${name[3]} ${name[2]} ${name[1]} [0-9]{14}-${RELEASE_1}\.db notes\.txt replaced-20261201000000$"
}

test_removes_copies_older_than_30_days() {
    seed_database
    make_release good healthy
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"
    local day
    local -A name
    for day in 2 29 31 45; do
        name[$day]="$(copy_name "$day")"
        : > "${backups}/${name[$day]}"
    done
    deploy "deploy ${RELEASE_2}" "${work}/good.tar.gz"

    expect "exit code 0" equals "$code" 0
    expect "also after a deploy without a migration, only copies up to 30 days old stay" \
        equals "$(copies)" "${name[29]} ${name[2]}"
}

# The unit files and the sudoers rule must fit what the script and the fakes above assume.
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
run_test test_refuses_an_oversized_upload
run_test test_refuses_without_data_folder
run_test test_keeps_the_newest_three_releases
run_test test_never_deletes_the_live_release
run_test test_copies_the_database_before_a_migration
run_test test_removes_the_copy_when_no_migration_ran
run_test test_keeps_the_copy_when_the_migration_fails
run_test test_makes_no_copy_without_a_database
run_test test_keeps_the_copy_when_the_history_cannot_be_read
run_test test_stops_when_the_backups_folder_cannot_be_made
run_test test_stops_without_sqlite3
run_test test_stops_without_the_copy_step
run_test test_stops_when_the_copy_fails
run_test test_stops_when_the_copy_fails_its_check
run_test test_keeps_the_newest_five_copies
run_test test_removes_copies_older_than_30_days

echo "${passed} passed, ${failed} failed"
(( failed == 0 ))
