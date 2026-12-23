#!/usr/bin/env bash
#
# Forced command for the GitHub Actions deploy key of rsipe.com. Install it as a root-owned file:
#
#   install -o root -g root -m 0755 rsipe-com-deploy.sh /usr/local/bin/rsipe-com-deploy
#
# and add the deploy key to ~/.ssh/authorized_keys of the domain user as:
#
#   restrict,command="/usr/local/bin/rsipe-com-deploy" ssh-ed25519 AAAA... rsipe-com-deploy
#
# The key can then do one thing: `deploy <yyyyMMddHHmmss-sha7>`, with the release tarball on
# stdin. The script unpacks the release, copies the database, runs the release's migration bundle
# in the sandboxed unit rsipe-com-migrate.service, switches the `current` symlink, restarts the
# service and checks its health. When the check fails, it switches back and removes the release.
# Only one deploy runs at a time.
#
# The copy step, rsipe-com-db-copy.sh, is installed next to this script as rsipe-com-db-copy.
# docs/migrations.md says how to put a copy back.

set -euo pipefail
umask 077

# When the GitHub job stops, nobody reads the output any more. A write then fails instead of
# ending the script, so the deploy still finishes or rolls back.
trap '' PIPE

readonly APP_DIR="${HOME}/app"
readonly RELEASES_DIR="${APP_DIR}/releases"
readonly CURRENT_LINK="${APP_DIR}/current"
readonly LOCK_FILE="${APP_DIR}/deploy.lock"
readonly DATA_DIR="${APP_DIR}/data"
readonly DATABASE="${DATA_DIR}/rsipe.db"
# Outside data/, so the app and the bundle can read the copies but not change them.
readonly BACKUPS_DIR="${APP_DIR}/backups"
DB_COPY="$(dirname -- "${BASH_SOURCE[0]}")/rsipe-com-db-copy"
readonly DB_COPY
readonly KEEP_COPIES=5
readonly MAX_COPY_AGE_DAYS=30
# The release is unpacked here, because rsipe-com-migrate.service runs the bundle from this folder.
readonly STAGING_DIR="${APP_DIR}/staging"
readonly UPLOAD="${APP_DIR}/upload.tar.gz"
readonly SERVICE="rsipe-com"
readonly MIGRATE_SERVICE="rsipe-com-migrate"
readonly SOCKET="/run/rsipe-com/app.sock"
# curl takes the Host header from this, and AllowedHosts holds 127.0.0.1.
readonly HEALTH_URL="http://127.0.0.1/api/v1/health"
readonly APP_EXECUTABLE="RSipe.App"
readonly MIGRATION_BUNDLE="efbundle"
readonly MIGRATION_LOCK_DOCS="https://learn.microsoft.com/ef/core/providers/sqlite/limitations#concurrent-migrations-protection"
readonly KEEP_RELEASES=3
# For the packed upload and for the unpacked release.
readonly MAX_RELEASE_BYTES=$((250 * 1024 * 1024))
# The deploy job stops after 15 minutes, so no upload takes longer.
readonly UPLOAD_TIMEOUT=15m

# Every message goes through here: a write that fails must not end the script.
say() {
    echo "deploy: $*" || true
}

fail() {
    say "$@" >&2
    exit 1
}

activate() {
    ln -sfn "$1" "${APP_DIR}/current.tmp"
    mv -Tf "${APP_DIR}/current.tmp" "$CURRENT_LINK"
}

healthy() {
    # --retry-all-errors: while the app restarts the socket file is missing, and curl does not
    # retry that by itself.
    curl -fsS --max-time 5 --retry 10 --retry-all-errors --retry-delay 2 \
        --unix-socket "$SOCKET" "$HEALTH_URL" > /dev/null
}

restart_service() {
    sudo -n /usr/bin/systemctl restart "$SERVICE"
}

# The ids of the applied migrations, in order, on one line. Fails when the database can't be read.
migration_history() {
    sqlite3 -safe -batch "$1" \
        "SELECT group_concat(MigrationId, ' ') FROM (SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId);"
}

# Keeps the newest copies, and none older than the age limit. Leaves other files alone.
prune_copies() {
    local cutoff name n=0
    cutoff="$(date -u -d "${MAX_COPY_AGE_DAYS} days ago" +%Y%m%d%H%M%S)"
    while read -r name; do
        n=$((n + 1))
        if (( n > KEEP_COPIES )) || [[ "${name:0:14}" < "$cutoff" ]]; then
            rm -f -- "${BACKUPS_DIR:?}/${name}"
        fi
    done < <(find "$BACKUPS_DIR" -mindepth 1 -maxdepth 1 -type f -printf '%f\n' \
        | grep -E '^[0-9]{14}-([0-9]{14}-[0-9a-f]{7}|none)\.db$' \
        | sort -r)
}

# 1. Accept only "deploy <release-id>".
read -r -a request <<< "${SSH_ORIGINAL_COMMAND:-}"
[[ ${#request[@]} -eq 2 && "${request[0]}" == "deploy" ]] || fail "only 'deploy <release-id>' is allowed"
release="${request[1]}"
[[ "$release" =~ ^[0-9]{14}-[0-9a-f]{7}$ ]] || fail "invalid release id"

new_dir="${RELEASES_DIR}/${release}"
[[ ! -e "$new_dir" ]] || fail "release ${release} already exists"
[[ -d "$DATA_DIR" ]] || fail "the data folder ${DATA_DIR} is missing"

# 2. Receive and unpack the tarball.
mkdir -p "$RELEASES_DIR"
# One deploy at a time, because they share the staging folder. The lock ends with the script.
exec 9> "$LOCK_FILE"
flock -n 9 || fail "another deploy is running; nothing was changed"
# A stopped deploy can leave the staging folder behind.
rm -rf -- "$STAGING_DIR" "$UPLOAD"
trap 'rm -rf -- "$STAGING_DIR" "$UPLOAD"' EXIT

# Read one byte more than the limit, so an oversized upload is rejected instead of cut off. A
# connection that stays half open must not hold the lock for hours.
timeout "$UPLOAD_TIMEOUT" head -c $((MAX_RELEASE_BYTES + 1)) > "$UPLOAD" \
    || fail "the upload failed or took longer than ${UPLOAD_TIMEOUT}; the live release was not changed"
size="$(stat -c %s "$UPLOAD")"
(( size > 0 )) || fail "the upload is empty"
(( size <= MAX_RELEASE_BYTES )) || fail "the upload is larger than ${MAX_RELEASE_BYTES} bytes"

# Count the unpacked bytes before anything is written. head stops gzip at the limit, which gzip
# reports as an error, and tar below refuses a broken archive.
unpacked="$(gzip -dc "$UPLOAD" 2> /dev/null | head -c $((MAX_RELEASE_BYTES + 1)) | wc -c)" || true
(( unpacked <= MAX_RELEASE_BYTES )) \
    || fail "the release unpacks to more than ${MAX_RELEASE_BYTES} bytes; the live release was not changed"

mkdir "$STAGING_DIR"
tar -xzf "$UPLOAD" -C "$STAGING_DIR" --no-same-owner \
    || fail "the upload can't be unpacked, it may be cut off; the live release was not changed"
rm -- "$UPLOAD"
[[ -z "$(find "$STAGING_DIR" -type l -print -quit)" ]] || fail "the release contains symlinks"
for executable in "$APP_EXECUTABLE" "$MIGRATION_BUNDLE"; do
    [[ -f "${STAGING_DIR}/${executable}" ]] || fail "the release has no ${executable}"
    chmod 700 "${STAGING_DIR}/${executable}"
done

# 3. Copy the database, so a failed or wrong migration can be undone by putting the copy back.
#    The name holds the time (UTC) and the release that runs on this schema.
previous="$(readlink -e "$CURRENT_LINK" || true)"
copy=""
if [[ -f "$DATABASE" ]]; then
    [[ -x "$DB_COPY" ]] || fail "the copy step ${DB_COPY} is missing: install deploy/rsipe-com-db-copy.sh" \
        "there, as docs/migrations.md says; the live release was not changed"
    mkdir -p "$BACKUPS_DIR" || fail "could not make ${BACKUPS_DIR} (see above); the live release was not changed"
    copy="${BACKUPS_DIR}/$(date -u +%Y%m%d%H%M%S)-$(basename "${previous:-none}").db"
    say "copying the database to ${copy}"
    "$DB_COPY" "$DATABASE" "$copy" || fail "could not copy the database (see above); the live release was not changed"
    history_before="$(migration_history "$copy")" || history_before="unreadable"
else
    say "no database at ${DATABASE} yet, so no copy before the migration"
fi

# 4. Migrate the database before the switch, in the same sandbox as the app: the bundle comes
#    from the upload, so it must not run with this user's full rights. A rollback keeps the
#    migrated schema, so every migration must also work with the release before it.
say "running the migration bundle (${MIGRATE_SERVICE})"
if ! sudo -n /usr/bin/systemctl start "$MIGRATE_SERVICE"; then
    if [[ -n "$copy" ]]; then
        say "kept the copy from before the migration: ${copy}. To put it back, see docs/migrations.md" >&2
    fi
    result="$(systemctl show -p Result --value "$MIGRATE_SERVICE" || true)"
    case "$result" in
        timeout)
            fail "the migration did not finish within the time limit of ${MIGRATE_SERVICE}.service; the live" \
                "release was not changed. A lock left by an earlier, stopped migration can cause this: ${MIGRATION_LOCK_DOCS}"
            ;;
        success)
            # A unit that never ran, for example because it isn't installed, also reports success.
            fail "could not start ${MIGRATE_SERVICE}.service (see the error above); the live release was not changed"
            ;;
        *)
            fail "the migration failed (result: ${result:-unknown}); the live release was not changed." \
                "Its output is in the journal: journalctl -u ${MIGRATE_SERVICE}"
            ;;
    esac
fi
rm -- "${STAGING_DIR}/${MIGRATION_BUNDLE}"
mv "$STAGING_DIR" "$new_dir"

# 5. Keep the copy only when a migration ran: then it holds the schema and data from before it.
#    When either history can't be read, keep it. Then remove old copies.
if [[ -n "$copy" ]]; then
    history_after="$(migration_history "$DATABASE")" || history_after="unreadable"
    if [[ "$history_before" == "unreadable" || "$history_after" == "unreadable" ]]; then
        say "could not read the migration history (see above), so the copy is kept: ${copy}"
    elif [[ "$history_before" == "$history_after" ]]; then
        rm -f -- "$copy"
        say "no migration ran, so the copy is removed"
    else
        say "kept the copy from before the migration: ${copy}"
    fi
    prune_copies
fi

# 6. Switch to the new release, restart, and switch back when it is not healthy.
activate "$new_dir"

if ! { restart_service && healthy; }; then
    say "${release} did not pass the health check" >&2
    # The first release stays: there is nothing to go back to, and `current` points at it.
    [[ -n "$previous" ]] || exit 1
    activate "$previous"
    outcome="rolled back to $(basename "$previous")"
    { restart_service && healthy; } || outcome+=", but it is not healthy either"
    # Removed after the restart: until then the failed release can still run from this folder.
    rm -rf -- "${new_dir:?}"
    fail "$outcome"
fi
say "${release} is live"

# 7. Keep the newest releases. Never delete the live one: the new release.
find "$RELEASES_DIR" -mindepth 1 -maxdepth 1 -type d -name '[0-9]*' -printf '%f\n' \
    | sort -r \
    | tail -n +$((KEEP_RELEASES + 1)) \
    | while read -r old; do
        [[ "$old" == "$release" ]] || rm -rf -- "${RELEASES_DIR:?}/${old}"
    done
