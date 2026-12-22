#!/usr/bin/env bash
#
# The fake VPS and the fake home server of the backup tests (test-backup-*.sh): new_server makes them,
# send runs the send script as the backup key's forced command does, and pull runs the pull script as
# cron on the home server does. A fake ssh plays the connection: it runs the send script against the
# fake VPS home. A fake curl records the push to Uptime Kuma, and a fake date sets the time. This file
# is not run on its own.

# shellcheck source-path=SCRIPTDIR
# shellcheck disable=SC2034,SC2154 # the variables are shared with lib-assert.sh and the files that source this one
script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck source=lib-assert.sh
source "${script_dir}/lib-assert.sh"

readonly DEPLOY_DIR="${script_dir}/.."
readonly PULL_SCRIPT="${DEPLOY_DIR}/rsipe-com-backup-pull.sh"
readonly PUSH_URL="http://127.0.0.1:3001/api/push/test-token?status=up&msg=OK&ping="
readonly SERVER_LOGIN="rsipe@server.example"
readonly SSH_CALL="ssh -C -o BatchMode=yes -o StrictHostKeyChecking=yes -o ConnectTimeout=30 -o ServerAliveInterval=15 -o ServerAliveCountMax=4 ${SERVER_LOGIN} send"
readonly PHOTOS_CALL="ssh -o BatchMode=yes -o StrictHostKeyChecking=yes -o ConnectTimeout=30 -o ServerAliveInterval=15 -o ServerAliveCountMax=4 ${SERVER_LOGIN} photos"

# The fake machines of the running test.
server=""
vps_home=""
vps_tmp=""
send_script=""
lserver_home=""
# The pull script the test runs; a test can give it a smaller size limit.
pull_script=""
log=""
live=""

new_server() {
    servers=$((servers + 1))
    server="${work}/server-${servers}"
    vps_home="${server}/vps-home"
    vps_tmp="${server}/vps-tmp"
    send_script="${server}/usr/local/bin/rsipe-com-backup-send"
    lserver_home="${server}/{home-server}-home"
    pull_script="$PULL_SCRIPT"
    log="${server}/calls.log"
    live="${vps_home}/app/data/rsipe.db"
    mkdir -p "${vps_home}/app/data" "$vps_tmp" "${server}/usr/local/bin" "$lserver_home" "${server}/bin"
    : > "$log"
    make_database "$live"
    echo "$PUSH_URL" > "${lserver_home}/kuma-push-url"
    echo "$SERVER_LOGIN" > "${lserver_home}/server-login"

    # As on the VPS: the send script and the copy step in one folder, under their installed names.
    install -m 0755 "${DEPLOY_DIR}/rsipe-com-backup-send.sh" "$send_script"
    install -m 0755 "${DEPLOY_DIR}/rsipe-com-db-copy.sh" "${server}/usr/local/bin/rsipe-com-db-copy"

    # Plays the VPS behind the backup key: runs the send script with the command ssh got. Records
    # its arguments. A file in the server folder makes it fail as ssh does, or send something else.
    # The send script runs without the pull script's file size limit, as on the real server; the
    # cat at the end writes the output, as the real ssh does, under that limit.
    cat > "${server}/bin/ssh" << EOF
#!${BASH}
set -o pipefail
echo "ssh \$*" >> "\$FAKE_LOG"
fake="\${FAKE_LOG%/*}"
if [[ -f "\${fake}/ssh-refused" ]]; then
    echo "${SERVER_LOGIN}: Permission denied (publickey)." >&2
    exit 255
fi
if [[ "\${*: -1}" == photos ]]; then
    if [[ -f "\${fake}/photos-refused" ]]; then
        echo "${SERVER_LOGIN}: Permission denied (publickey)." >&2
        exit 255
    fi
    if [[ -f "\${fake}/photos-sends" ]]; then
        cat "\$(cat "\${fake}/photos-sends")"
        exit
    fi
elif [[ -f "\${fake}/ssh-sends" ]]; then
    cat "\$(cat "\${fake}/ssh-sends")"
    exit
fi
(ulimit -S -f unlimited; HOME=$(printf %q "$vps_home") TMPDIR=$(printf %q "$vps_tmp") SSH_ORIGINAL_COMMAND="\${*: -1}" \
    exec $(printf %q "$send_script")) | cat
EOF

    # Records the URL it gets through "-K -", as the pull script sends it.
    cat > "${server}/bin/curl" << EOF
#!${BASH}
[[ "\$*" == *"-K -" ]] || { echo "fake curl: expected -K - last: \$*" >&2; exit 2; }
echo "push \$(sed -n 's/^url = "\(.*\)"\$/\1/p')" >> "\$FAKE_LOG"
[[ ! -f "\${FAKE_LOG%/*}/curl-fails" ]] || { echo "curl: (7) Failed to connect to 127.0.0.1 port 3001" >&2; exit 7; }
EOF

    # The real date at the time in FAKE_NOW, unless the script asks for another day with -d.
    cat > "${server}/bin/date" << EOF
#!${BASH}
for arg in "\$@"; do [[ "\$arg" != -d ]] || exec $(printf %q "$(command -v date)") "\$@"; done
exec $(printf %q "$(command -v date)") -d "\$FAKE_NOW" "\$@"
EOF
    chmod 755 "${server}/bin/ssh" "${server}/bin/curl" "${server}/bin/date"
}

# make_database <file>: a database like RSipe's, in WAL mode as EF Core makes it, with two
# migrations and enough rows to fill several pages.
make_database() {
    sqlite3 "$1" > /dev/null << 'EOF'
PRAGMA journal_mode = wal;
CREATE TABLE "__EFMigrationsHistory" ("MigrationId" TEXT PRIMARY KEY, "ProductVersion" TEXT NOT NULL);
INSERT INTO "__EFMigrationsHistory" VALUES ('20261206120000_Initial', '10.0.15'), ('20261207200000_AddRecipes', '10.0.15');
CREATE TABLE "Recipes" ("Id" INTEGER PRIMARY KEY, "Name" TEXT NOT NULL);
WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n WHERE i < 400)
INSERT INTO "Recipes" ("Name") SELECT printf('Recipe %d %s', i, replace(hex(zeroblob(100)), '0', 'x')) FROM n;
EOF
}

# The whole content of a database, to compare a copy with the live file.
content() {
    sqlite3 -readonly "$1" .dump
}

# send <ssh command> [PATH]: runs the send script as the backup key's forced command does. Its
# output goes to ${server}/sent.db, its messages to $out.
send() {
    set +e
    out="$(HOME="$vps_home" TMPDIR="$vps_tmp" PATH="${2:-$PATH}" SSH_ORIGINAL_COMMAND="$1" \
        "$send_script" 2>&1 > "${server}/sent.db")"
    code=$?
    set -e
}

# found_on <PATH> <tool>: the file a script with that PATH runs for the tool.
found_on() {
    local PATH="$1"
    command -v "$2"
}

# pull <yyyy-MM-dd HH:mm> [PATH]: runs the pull script as cron on the home server does. Stops
# all tests when the fake ssh or curl would not be the one the script finds, so no test can reach a
# real server.
pull() {
    local path="${2:-${server}/bin:${PATH}}" tool
    for tool in ssh curl; do
        if [[ "$(found_on "$path" "$tool")" != "${server}/bin/${tool}" ]]; then
            echo "test-backup: the fake ${tool} is not first on the PATH; stopping before a test reaches a real server" >&2
            exit 2
        fi
    done
    set +e
    out="$(HOME="$lserver_home" PATH="$path" FAKE_LOG="$log" FAKE_NOW="$1" "$BASH" "$pull_script" 2>&1)"
    code=$?
    set -e
}

# The files in the copies folder that belong to the database copies: not the lock, the photos or their stamps.
copies() {
    find "${lserver_home}/copies" -mindepth 1 -maxdepth 1 ! -name .lock ! -name photos ! -name '.photos-*' -printf '%f\n' 2> /dev/null \
        | sort | paste -sd ' ' -
}

calls() {
    paste -sd '|' "$log"
}
