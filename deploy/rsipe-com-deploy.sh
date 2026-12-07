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
# stdin. The script unpacks the release, runs its migration bundle, switches the `current`
# symlink, restarts the service and checks its health. When the check fails, it switches back.

set -euo pipefail
umask 077

readonly APP_DIR="${HOME}/app"
readonly RELEASES_DIR="${APP_DIR}/releases"
readonly CURRENT_LINK="${APP_DIR}/current"
readonly DATA_DIR="${APP_DIR}/data"
# Same value as in rsipe-com.service. The bundle runs the app's startup, which stops without it.
readonly CONNECTION_STRING="Data Source=${DATA_DIR}/rsipe.db"
readonly SERVICE="rsipe-com"
readonly HEALTH_URL="http://127.0.0.1:5082/api/v1/health"
readonly APP_EXECUTABLE="RSipe.App"
readonly MIGRATION_BUNDLE="efbundle"
# On SQLite, a lock left by a bundle that was stopped makes the next bundle wait forever.
readonly MIGRATION_TIMEOUT_SECONDS=300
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

# 2. Receive and unpack the tarball in a temporary folder.
mkdir -p "$RELEASES_DIR"
incoming="$(mktemp -d "${RELEASES_DIR}/.incoming.XXXXXX")"
trap 'rm -rf -- "$incoming"' EXIT

# Read one byte more than the limit, so an oversized upload is rejected instead of cut off.
head -c $((MAX_UPLOAD_BYTES + 1)) > "${incoming}/app.tar.gz"
size="$(stat -c %s "${incoming}/app.tar.gz")"
(( size > 0 )) || fail "the upload is empty"
(( size <= MAX_UPLOAD_BYTES )) || fail "the upload is larger than ${MAX_UPLOAD_BYTES} bytes"

mkdir "${incoming}/files"
tar -xzf "${incoming}/app.tar.gz" -C "${incoming}/files" --no-same-owner
rm -- "${incoming}/app.tar.gz"
[[ -z "$(find "${incoming}/files" -type l -print -quit)" ]] || fail "the release contains symlinks"
for executable in "$APP_EXECUTABLE" "$MIGRATION_BUNDLE"; do
    [[ -f "${incoming}/files/${executable}" ]] || fail "the release has no ${executable}"
    chmod 700 "${incoming}/files/${executable}"
done

# 3. Migrate the database before the switch. A rollback keeps the migrated schema, so every
#    migration must also work with the release before it. The bundle unpacks its native
#    libraries (SQLite) into the temporary folder, so they go away with it.
echo "deploy: running the migration bundle"
mkdir "${incoming}/bundle-extract"
migration_status=0
(cd "${incoming}/files" \
    && ConnectionStrings__RSipe="$CONNECTION_STRING" DOTNET_BUNDLE_EXTRACT_BASE_DIR="${incoming}/bundle-extract" \
        timeout -k 10 "$MIGRATION_TIMEOUT_SECONDS" "./${MIGRATION_BUNDLE}") || migration_status=$?
if (( migration_status == 124 )); then
    fail "the migration did not finish within ${MIGRATION_TIMEOUT_SECONDS} seconds; the live release was" \
        "not changed. A lock left by an earlier, stopped migration can cause this: ${MIGRATION_LOCK_DOCS}"
fi
(( migration_status == 0 )) || fail "the migration failed; the live release was not changed"
rm -- "${incoming}/files/${MIGRATION_BUNDLE}"
mv "${incoming}/files" "$new_dir"

# 4. Switch to the new release, restart, and switch back when it is not healthy.
previous=""
if [[ -L "$CURRENT_LINK" ]]; then
    previous="$(readlink -e "$CURRENT_LINK" || true)"
fi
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
