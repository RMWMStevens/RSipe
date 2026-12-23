#!/usr/bin/env bash
#
# The fake server of the deploy tests (test-deploy-*.sh): a temporary home folder, a fake sudo that plays
# the migration unit and records each service restart, a fake systemctl that reports the migration's
# result, and a fake curl that answers the health check. new_server makes it, make_release writes a
# fake release, and deploy and deploy_unread run deploy/rsipe-com-deploy.sh against them. The deploy
# script and its copy step are installed side by side, as on the server, and the copy step runs the
# real sqlite3 on a real database. This file is not run on its own.

# shellcheck source-path=SCRIPTDIR
# shellcheck disable=SC2034,SC2154 # the variables are shared with lib-assert.sh and the files that source this one
script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck source=lib-assert.sh
source "${script_dir}/lib-assert.sh"

readonly DEPLOY_DIR="${script_dir}/.."
readonly DEPLOY_SCRIPT="${DEPLOY_DIR}/rsipe-com-deploy.sh"
readonly DB_COPY_SCRIPT="${DEPLOY_DIR}/rsipe-com-db-copy.sh"

SQLITE3="$(command -v sqlite3)" || { echo "test-deploy: sqlite3 is missing: install it with 'sudo apt install sqlite3'" >&2; exit 1; }
readonly SQLITE3

# A PATH with every program of /usr/bin except sqlite3, for the test without it.
readonly NO_SQLITE_BIN="${work}/no-sqlite-bin"
mkdir "$NO_SQLITE_BIN"
for program in /usr/bin/*; do
    [[ "${program##*/}" == "sqlite3" ]] || ln -s "$program" "${NO_SQLITE_BIN}/${program##*/}"
done

readonly RELEASE_1="20261207100001-aaaaaaa"
readonly RELEASE_2="20261207100002-bbbbbbb"
readonly RELEASE_3="20261207100003-ccccccc"
readonly RELEASE_4="20261207100004-ddddddd"
readonly RELEASE_5="20261207100005-eeeeeee"

# The fake server of the running test.
server=""
home=""
log=""
database=""
backups=""
# The PATH after the fakes; a test can drop sqlite3 from it.
system_path=""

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

    # Healthy when the live release holds a file named "healthy". Refuses any call that does not go
    # over the app's socket, or that does not try again while the socket file is missing.
    cat > "${server}/bin/curl" << 'EOF'
#!/usr/bin/env bash
url="${*: -1}"
[[ "$url" == "http://127.0.0.1/api/v1/health" && " $* " == *" --unix-socket /run/rsipe-com/app.sock "* \
    && " $* " == *" --retry-all-errors "* ]] || { echo "fake curl: unexpected call: $*" >&2; exit 2; }
echo "health $(basename "$(readlink -e "${HOME}/app/current")")" >> "$FAKE_LOG"
[[ -f "${HOME}/app/current/healthy" ]] || exit 22
EOF
    chmod 755 "${server}/bin/sudo" "${server}/bin/systemctl" "${server}/bin/curl"
}

# make_release <name> [healthy] [adds-migration] [migration-fails] [migration-hangs] [no-app] [no-bundle] [symlink] [big]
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
            big) head -c 1048576 /dev/zero > "${dir}/zeros" ;;
            *) echo "make_release: unknown option ${option}" >&2; exit 2 ;;
        esac
    done
    tar -czf "${work}/${name}.tar.gz" -C "$dir" .
}

# run_script <ssh command> <tarball>: runs the script as the forced command of the deploy key would.
run_script() {
    HOME="$home" PATH="${server}/bin:${system_path}" FAKE_LOG="$log" \
        FAKE_MIGRATE_UNIT="${DEPLOY_DIR}/rsipe-com-migrate.service" SSH_ORIGINAL_COMMAND="$1" \
        "${server}/usr/local/bin/rsipe-com-deploy" < "$2" 2>&1
}

# deploy <ssh command> <tarball>: runs the script and keeps its output and exit code.
deploy() {
    set +e
    out="$(run_script "$@")"
    code=$?
    set -e
}

# As deploy, but as when the GitHub job stops: SSH is gone, so every write of the script fails.
# Its output goes into a pipe whose only reader is closed before the script starts.
deploy_unread() {
    local pipe="${server}/closed-pipe" reader writer
    mkfifo "$pipe"
    exec {reader}<> "$pipe"
    exec {writer}> "$pipe"
    exec {reader}<&-
    set +e
    run_script "$@" >&"$writer"
    code=$?
    set -e
    exec {writer}>&-
    rm -- "$pipe"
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
