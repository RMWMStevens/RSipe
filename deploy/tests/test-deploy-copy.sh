#!/usr/bin/env bash
#
# Deploy tests: the copy of the database before a migration. Runs deploy/rsipe-com-deploy.sh with its
# copy step deploy/rsipe-com-db-copy.sh, on a real sqlite3 database: the copy is kept when a migration
# ran, a deploy that fails before the migration changes nothing, and old copies are removed. The
# releases are in test-deploy-release.sh, and the fake server in lib-deploy.sh. Needs Linux, because
# the script switches a symlink, and sqlite3:
#
#   bash deploy/tests/test-deploy-copy.sh

set -euo pipefail

# shellcheck source-path=SCRIPTDIR source=lib-deploy.sh
source "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lib-deploy.sh"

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

test_goes_live_when_nobody_reads_the_output() {
    seed_database
    make_release good healthy
    make_release migrating healthy adds-migration
    deploy "deploy ${RELEASE_1}" "${work}/good.tar.gz"
    deploy_unread "deploy ${RELEASE_2}" "${work}/migrating.tar.gz"

    expect "exit code 0" equals "$code" 0
    expect "the release is live" equals "$(live)" "$RELEASE_2"
    expect "the live database has the new migration" contains "$(history_of "$database")" "20261209000000_AddTags"
    expect "one copy, from before the migration" matches "$(copies)" "^[0-9]{14}-${RELEASE_1}\.db$"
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

run_test test_copies_the_database_before_a_migration
run_test test_goes_live_when_nobody_reads_the_output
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

finish
