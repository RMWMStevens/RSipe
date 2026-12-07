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
# stdin. The script unpacks the release, runs its migration bundle in the sandboxed unit
# rsipe-com-migrate.service, switches the `current` symlink, restarts the service and checks
# its health. When the check fails, it switches back.

set -euo pipefail
umask 077

readonly APP_DIR="${HOME}/app"
readonly RELEASES_DIR="${APP_DIR}/releases"
readonly CURRENT_LINK="${APP_DIR}/current"
readonly DATA_DIR="${APP_DIR}/data"
# The release is unpacked here, because rsipe-com-migrate.service runs the bundle from this folder.
readonly STAGING_DIR="${APP_DIR}/staging"
readonly UPLOAD="${APP_DIR}/upload.tar.gz"
readonly SERVICE="rsipe-com"
readonly MIGRATE_SERVICE="rsipe-com-migrate"
readonly HEALTH_URL="http://127.0.0.1:5082/api/v1/health"
readonly APP_EXECUTABLE="RSipe.App"
readonly MIGRATION_BUNDLE="efbundle"
readonly MIGRATION_LOCK_DOCS="https://learn.microsoft.com/ef/core/providers/sqlite/limitations#concurrent-migrations-protection"
readonly KEEP_RELEASES=3
readonly MAX_UPLOAD_BYTES=$((300 * 1024 * 1024))

fail() {
    echo "deploy: $*" >&2
    exit 1
}

activate() {
    ln -sfn "$1" "${APP_DIR}/current.tmp"
    mv -Tf "${APP_DIR}/current.tmp" "$CURRENT_LINK"
}

healthy() {
    curl -fsS --max-time 5 --retry 10 --retry-connrefused --retry-delay 2 "$HEALTH_URL" > /dev/null
}

restart_service() {
    sudo -n /usr/bin/systemctl restart "$SERVICE"
}

# 1. Accept only "deploy <release-id>".
read -r -a request <<< "${SSH_ORIGINAL_COMMAND:-}"
[[ ${#request[@]} -eq 2 && "${request[0]}" == "deploy" ]] || fail "only 'deploy <release-id>' is allowed"
release="${request[1]}"
[[ "$release" =~ ^[0-9]{14}-[0-9a-f]{7}$ ]] || fail "invalid release id"

new_dir="${RELEASES_DIR}/${release}"
[[ ! -e "$new_dir" ]] || fail "release ${release} already exists"
[[ -d "$DATA_DIR" ]] || fail "the data folder ${DATA_DIR} is missing"

# 2. Receive and unpack the tarball. A stopped deploy can leave the staging folder behind.
mkdir -p "$RELEASES_DIR"
rm -rf -- "$STAGING_DIR" "$UPLOAD"
trap 'rm -rf -- "$STAGING_DIR" "$UPLOAD"' EXIT

# Read one byte more than the limit, so an oversized upload is rejected instead of cut off.
head -c $((MAX_UPLOAD_BYTES + 1)) > "$UPLOAD"
size="$(stat -c %s "$UPLOAD")"
(( size > 0 )) || fail "the upload is empty"
(( size <= MAX_UPLOAD_BYTES )) || fail "the upload is larger than ${MAX_UPLOAD_BYTES} bytes"

mkdir "$STAGING_DIR"
tar -xzf "$UPLOAD" -C "$STAGING_DIR" --no-same-owner
rm -- "$UPLOAD"
[[ -z "$(find "$STAGING_DIR" -type l -print -quit)" ]] || fail "the release contains symlinks"
for executable in "$APP_EXECUTABLE" "$MIGRATION_BUNDLE"; do
    [[ -f "${STAGING_DIR}/${executable}" ]] || fail "the release has no ${executable}"
    chmod 700 "${STAGING_DIR}/${executable}"
done

# 3. Migrate the database before the switch, in the same sandbox as the app: the bundle comes
#    from the upload, so it must not run with this user's full rights. A rollback keeps the
#    migrated schema, so every migration must also work with the release before it.
echo "deploy: running the migration bundle (${MIGRATE_SERVICE})"
if ! sudo -n /usr/bin/systemctl start "$MIGRATE_SERVICE"; then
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

# 4. Switch to the new release, restart, and switch back when it is not healthy.
previous="$(readlink -e "$CURRENT_LINK" || true)"
activate "$new_dir"

if restart_service && healthy; then
    echo "deploy: ${release} is live"
else
    echo "deploy: ${release} did not pass the health check" >&2
    if [[ -n "$previous" ]]; then
        activate "$previous"
        if restart_service && healthy; then
            echo "deploy: rolled back to $(basename "$previous")" >&2
        else
            echo "deploy: rolled back to $(basename "$previous"), but it is not healthy either" >&2
        fi
    fi
    exit 1
fi

# 5. Keep the newest releases. Never delete the live one.
live="$(basename "$(readlink -e "$CURRENT_LINK")")"
find "$RELEASES_DIR" -mindepth 1 -maxdepth 1 -type d -name '[0-9]*' -printf '%f\n' \
    | sort -r \
    | tail -n +$((KEEP_RELEASES + 1)) \
    | while read -r old; do
        [[ "$old" == "$live" ]] || rm -rf -- "${RELEASES_DIR:?}/${old}"
    done
