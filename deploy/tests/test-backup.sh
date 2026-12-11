#!/usr/bin/env bash
#
# Tests the nightly backup scripts with real sqlite3, on a fake VPS and a fake home server:
# deploy/rsipe-com-backup-send.sh (the backup key's forced command on the VPS, with the copy step
# deploy/rsipe-com-db-copy.sh next to it, as on the server) and deploy/rsipe-com-backup-pull.sh
# (cron on the home server). A fake ssh plays the connection: it runs the send script against the
# fake VPS home. A fake curl records the push to Uptime Kuma, and a fake date sets the time. The
# copy step's own cases are in test-deploy.sh. Needs Linux with sqlite3 and flock:
#
#   bash deploy/tests/test-backup.sh

set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
readonly DEPLOY_DIR="${script_dir}/.."
readonly PULL_SCRIPT="${DEPLOY_DIR}/rsipe-com-backup-pull.sh"
readonly PUSH_URL="http://127.0.0.1:3001/api/push/test-token?status=up&msg=OK&ping="

work="$(mktemp -d)"
trap 'rm -rf -- "$work"' EXIT

passed=0
failed=0
servers=0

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
# Output and exit code of the last run.
out=""
code=0
test_failed=0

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
    echo "rsipe@{server}: Permission denied (publickey)." >&2
    exit 255
fi
if [[ "\${*: -1}" == photos ]]; then
    if [[ -f "\${fake}/photos-refused" ]]; then
        echo "rsipe@{server}: Permission denied (publickey)." >&2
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

hash_of() {
    sha256sum "$1" | cut -d' ' -f1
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

# The photo files the home server keeps, and the stamps of the days they were fetched.
photos() {
    find "${lserver_home}/copies/photos" -mindepth 1 -maxdepth 1 -printf '%f\n' 2> /dev/null | sort | paste -sd ' ' -
}

stamps() {
    find "${lserver_home}/copies" -mindepth 1 -maxdepth 1 -name '.photos-*' -printf '%f\n' 2> /dev/null | sort | paste -sd ' ' -
}

# make_photos <folder> <name>...: photo files with their name as content, in the folder.
make_photos() {
    local folder="$1" name
    shift
    mkdir -p "$folder"
    for name in "$@"; do
        printf 'jpeg %s' "$name" > "${folder}/${name}"
    done
}

# The names in a tar archive, in one line.
archive_names() {
    tar -tf "$1" | sort | paste -sd ' ' -
}

calls() {
    paste -sd '|' "$log"
}

# make_old_copies <first day> <days>: copies dated <days> days from <first day> on.
make_old_copies() {
    local day
    mkdir -p "${lserver_home}/copies"
    for (( day = 0; day < $2; day++ )); do
        echo "copy" > "${lserver_home}/copies/rsipe-$(date -d "$1 +${day} days" +%F).db"
    done
}

# Wrappers for the programs the send script and the copy step run, without sqlite3.
tools_without_sqlite3() {
    local dir="${server}/tools" tool
    mkdir -p "$dir"
    for tool in bash mktemp rm cat dirname mv; do
        printf '#!%s\nexec %q "$@"\n' "$BASH" "$(command -v "$tool")" > "${dir}/${tool}"
        chmod 755 "${dir}/${tool}"
    done
    echo "$dir"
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
empty_dir() { [[ -z "$(find "$1" -mindepth 1 -print -quit)" ]]; }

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

readonly SSH_CALL="ssh -C -o BatchMode=yes -o StrictHostKeyChecking=yes -o ConnectTimeout=30 -o ServerAliveInterval=15 -o ServerAliveCountMax=4 rsipe@{server} send"
readonly PHOTOS_CALL="ssh -o BatchMode=yes -o StrictHostKeyChecking=yes -o ConnectTimeout=30 -o ServerAliveInterval=15 -o ServerAliveCountMax=4 rsipe@{server} photos"

# --- One copy step (R1) ---

test_one_copy_step() {
    expect "only rsipe-com-db-copy.sh runs VACUUM INTO" equals \
        "$(grep -l 'VACUUM INTO' "$DEPLOY_DIR"/*.sh | xargs -n 1 basename | paste -sd ' ' -)" "rsipe-com-db-copy.sh"
}

# --- The send script on the VPS (R2, R3) ---

test_send_writes_a_checked_copy() {
    local before command
    before="$(hash_of "$live")"
    for command in "send" ""; do
        send "$command"
        expect "'${command}': exit code 0" equals "$code" 0
        expect "'${command}': no messages" equals "$out" ""
        expect "'${command}': the output holds the same data" equals "$(content "${server}/sent.db")" "$(content "$live")"
        expect "'${command}': no temporary file left" empty_dir "$vps_tmp"
    done
    expect "the live file is unchanged" equals "$(hash_of "$live")" "$before"
}

test_send_refuses_other_commands() {
    local command
    for command in "ls" "send now" "sendx" "rm -rf /" "deploy 20261207100001-aaaaaaa" "photos now" "photosx" "send photos"; do
        send "$command"
        expect "'${command}' is refused" equals "$code" 1
        expect "'${command}' gets a refusal" contains "$out" "rsipe-com-backup-send: only 'send' or 'photos' is allowed"
        expect "'${command}' writes nothing" test ! -s "${server}/sent.db"
    done
    expect "no temporary file left" empty_dir "$vps_tmp"
}

test_send_without_database_fails() {
    rm "$live"
    send "send"

    expect "exit code 1" equals "$code" 1
    expect "says there is no database" contains "$out" "there is no database at ${live}, so there is nothing to send"
    expect "writes nothing" test ! -s "${server}/sent.db"
}

test_send_without_sqlite3_fails() {
    send "send" "$(tools_without_sqlite3)"

    expect "exit code 1" equals "$code" 1
    expect "names the install" contains "$out" "apt install sqlite3"
    expect "says nothing was sent" contains "$out" "rsipe-com-backup-send: no copy was sent"
    expect "writes nothing" test ! -s "${server}/sent.db"
    expect "no temporary file left" empty_dir "$vps_tmp"
}

test_send_without_copy_step_fails() {
    rm "${server}/usr/local/bin/rsipe-com-db-copy"
    send "send"

    expect "exit code 1" equals "$code" 1
    expect "names the missing copy step" contains "$out" \
        "the copy step ${server}/usr/local/bin/rsipe-com-db-copy is missing: install deploy/rsipe-com-db-copy.sh there"
    expect "writes nothing" test ! -s "${server}/sent.db"
}

test_send_of_a_damaged_database_fails() {
    head -c 8192 /dev/zero | tr '\0' 'x' > "$live"
    rm -f "${live}-wal" "${live}-shm"
    send "send"

    expect "exit code 1" equals "$code" 1
    expect "says the copy failed" contains "$out" "db-copy: the copy of ${live} to "
    expect "says nothing was sent" contains "$out" "no copy was sent"
    expect "writes nothing" test ! -s "${server}/sent.db"
    expect "no temporary file left" empty_dir "$vps_tmp"
}

# --- The pull script on the home server (R4 to R6) ---

test_pull_saves_todays_copy() {
    pull "2026-12-08 03:17"

    local saved="${lserver_home}/copies/rsipe-2026-12-08.db"
    expect "exit code 0" equals "$code" 0
    expect "says it saved the copy" contains "$out" "saved rsipe-2026-12-08.db: "
    expect "says how many migrations" contains "$out" "bytes, 2 migrations"
    expect "only today's copy" equals "$(copies)" "rsipe-2026-12-08.db"
    expect "the copy holds the live data" equals "$(content "$saved")" "$(content "$live")"
    expect "the copy is for its owner only" equals "$(stat -c %a "$saved")" 600
    expect "the copies folder is for its owner only" equals "$(stat -c %a "${lserver_home}/copies")" 700
    expect "the copy, then the photos, then one push" equals "$(calls)" "${SSH_CALL}|${PHOTOS_CALL}|push ${PUSH_URL}"
    expect "the VPS keeps no temporary file" empty_dir "$vps_tmp"
}

test_pull_starts_at_three() {
    pull "2026-12-08 02:59"
    expect "before 03:00: exit code 0" equals "$code" 0
    expect "before 03:00: no output" equals "$out" ""
    expect "before 03:00: no fetch" equals "$(calls)" ""
    expect "before 03:00: no copy" equals "$(copies)" ""

    pull "2026-12-08 03:00"
    expect "at 03:00: a copy" equals "$(copies)" "rsipe-2026-12-08.db"
}

test_pull_catches_up_later_in_the_day() {
    pull "2026-12-08 14:17"
    expect "a missed night is fetched in the afternoon" equals "$(copies)" "rsipe-2026-12-08.db"

    : > "$log"
    pull "2026-12-08 15:17"
    expect "next hour: exit code 0" equals "$code" 0
    expect "next hour: no output" equals "$out" ""
    expect "next hour: a push, no fetch" equals "$(calls)" "push ${PUSH_URL}"
}

test_pushes_only_while_copies_are_on_time() {
    make_old_copies 2026-12-06 1
    pull "2026-12-08 02:17"
    expect "before 03:00 with no copy from yesterday: no push" equals "$(calls)" ""

    make_old_copies 2026-12-07 1
    pull "2026-12-08 02:17"
    expect "before 03:00 with yesterday's copy but not its photos: no push" equals "$(calls)" ""

    touch "${lserver_home}/copies/.photos-2026-12-07"
    pull "2026-12-08 02:17"
    expect "before 03:00 with yesterday's copy and photos: a push, no fetch" equals "$(calls)" "push ${PUSH_URL}"

    : > "$log"
    touch "${server}/ssh-refused"
    pull "2026-12-08 03:17"
    expect "from 03:00 with no copy for today: a fetch, no push" equals "$(calls)" "$SSH_CALL"
}

test_failed_fetch_keeps_every_copy() {
    make_old_copies 2026-11-01 37
    touch "${server}/ssh-refused"
    pull "2026-12-08 03:17"

    expect "exit code 1" equals "$code" 1
    expect "says the fetch failed" contains "$out" "the fetch failed, so there is no copy for 2026-12-08 yet; the next run tries again"
    expect "passes on ssh's error" contains "$out" "Permission denied (publickey)"
    expect "no copy for today" test ! -e "${lserver_home}/copies/rsipe-2026-12-08.db"
    expect "every older copy stays" equals "$(copies | wc -w)" 37
    expect "no push" not_contains "$(calls)" "push"
}

test_damaged_fetch_is_not_kept() {
    make_old_copies 2026-11-01 37
    # Half a copy: what a cut transfer that still ends well would leave.
    sqlite3 "$live" "VACUUM INTO '${server}/whole.db'"
    head -c "$(( $(stat -c %s "${server}/whole.db") / 2 ))" "${server}/whole.db" > "${server}/half.db"
    echo "${server}/half.db" > "${server}/ssh-sends"
    pull "2026-12-08 03:17"

    expect "exit code 1" equals "$code" 1
    expect "says the check failed" contains "$out" "the fetched copy failed its check"
    expect "no copy for today" test ! -e "${lserver_home}/copies/rsipe-2026-12-08.db"
    expect "nothing half-done left" test ! -e "${lserver_home}/copies/.incoming.db"
    expect "every older copy stays" equals "$(copies | wc -w)" 37
    expect "no push" not_contains "$(calls)" "push"
}

test_fetch_without_migration_history_is_not_kept() {
    sqlite3 "${server}/other.db" "CREATE TABLE Notes (Id INTEGER PRIMARY KEY); INSERT INTO Notes VALUES (1);"
    echo "${server}/other.db" > "${server}/ssh-sends"
    pull "2026-12-08 03:17"

    expect "exit code 1" equals "$code" 1
    expect "says it has no migration history" contains "$out" "the fetched copy has no migration history"
    expect "no copy" equals "$(copies)" ""
    expect "no push" not_contains "$(calls)" "push"
}

test_fetch_past_the_size_limit_is_not_kept() {
    make_old_copies 2026-11-20 3
    # The pull script with a limit of 64 KiB, below the test database's size.
    pull_script="${server}/small-pull.sh"
    sed 's/^readonly MAX_COPY_KIB=.*/readonly MAX_COPY_KIB=64/' "$PULL_SCRIPT" > "$pull_script"
    expect "the limit line was replaced" grep -qx 'readonly MAX_COPY_KIB=64' "$pull_script"
    expect "the test database is larger than the limit" test "$(stat -c %s "$live")" -gt $((64 * 1024))
    pull "2026-12-08 03:17"

    expect "exit code 1" equals "$code" 1
    expect "says the limit was reached" contains "$out" "the fetched copy reached the limit of 64 KiB, so it was not kept"
    expect "no copy for today" test ! -e "${lserver_home}/copies/rsipe-2026-12-08.db"
    expect "nothing half-done left" test ! -e "${lserver_home}/copies/.incoming.db"
    expect "every older copy stays" equals "$(copies | wc -w)" 3
    expect "no push" not_contains "$(calls)" "push"
}

test_keeps_30_days() {
    make_old_copies 2026-10-29 40
    touch "${lserver_home}/copies/rsipe-notes.db" "${lserver_home}/copies/notes.txt"
    pull "2026-12-08 03:17"

    local kept
    kept="$(copies)"
    expect "exit code 0" equals "$code" 0
    expect "says what it deleted" contains "$out" "deleted 11 copies from 2026-11-08 or before"
    expect "30 dated copies: 29 older ones and today's" equals "$(grep -o 'rsipe-[0-9-]*\.db' <<< "$kept" | wc -l)" 30
    expect "the oldest kept is from 29 days ago" contains "$kept" "notes.txt rsipe-2026-11-09.db"
    expect "today's is kept" contains "$kept" "rsipe-2026-12-08.db"
    expect "other files stay" contains "$kept" "rsipe-notes.db"
}

test_only_today_stays_after_a_long_gap() {
    make_old_copies 2026-09-01 5
    pull "2026-12-08 03:17"

    expect "only the new copy is left" equals "$(copies)" "rsipe-2026-12-08.db"
}

test_failed_push_keeps_the_copy_and_tries_again() {
    touch "${server}/curl-fails"
    pull "2026-12-08 03:17"
    expect "exit code 1" equals "$code" 1
    expect "says the push failed" contains "$out" "telling Kuma failed; the next run tries again"
    expect "the copy is kept" equals "$(copies)" "rsipe-2026-12-08.db"

    rm "${server}/curl-fails"
    : > "$log"
    pull "2026-12-08 04:17"
    expect "next hour: exit code 0" equals "$code" 0
    expect "next hour: a push, no fetch" equals "$(calls)" "push ${PUSH_URL}"
}

test_push_off() {
    echo "off" > "${lserver_home}/kuma-push-url"
    pull "2026-12-08 03:17"
    expect "exit code 0" equals "$code" 0
    expect "says Kuma is not told" contains "$out" "Kuma is not told, because ${lserver_home}/kuma-push-url says off"
    expect "the copy and the photos, and no push" equals "$(calls)" "${SSH_CALL}|${PHOTOS_CALL}"

    : > "$log"
    pull "2026-12-08 04:17"
    expect "next hour: no output" equals "$out" ""
    expect "next hour: no fetch and no push" equals "$(calls)" ""
}

test_pull_refuses_a_bad_push_url() {
    local value
    for value in "" "ftp://example.com" "http://127.0.0.1:3001/api/push/a b" 'http://x/"' "http://x/\\"; do
        printf '%s\n' "$value" > "${lserver_home}/kuma-push-url"
        pull "2026-12-08 03:17"
        expect "'${value}': exit code 1" equals "$code" 1
        expect "'${value}': says what it needs" contains "$out" "kuma-push-url must hold Kuma's push URL (http://…) or 'off'"
    done
    rm "${lserver_home}/kuma-push-url"
    pull "2026-12-08 03:17"
    expect "missing: says what to do" contains "$out" "kuma-push-url is missing; put Kuma's push URL in it, or 'off'"
    expect "no fetch" equals "$(calls)" ""
}

test_pull_names_a_missing_tool() {
    pull "2026-12-08 03:17" "${server}/bin"

    expect "exit code 1" equals "$code" 1
    expect "names the package" contains "$out" "sqlite3 is missing; install it with: sudo apt install sqlite3"
    expect "no fetch" equals "$(calls)" ""
}

test_pull_runs_one_at_a_time() {
    mkdir -p "${lserver_home}/copies"
    exec 8> "${lserver_home}/copies/.lock"
    flock -n 8
    pull "2026-12-08 03:17"
    exec 8>&-

    expect "exit code 0" equals "$code" 0
    expect "says it stops" contains "$out" "another run is busy, so this one stops"
    expect "no fetch" equals "$(calls)" ""
}

# --- The photos (R14) ---

test_send_photos_archives_only_the_photo_files() {
    local photo_dir="${vps_home}/app/data/photos" before
    make_photos "$photo_dir" aaaaaaaaaaaaaaaaaaaaaa.jpg aaaaaaaaaaaaaaaaaaaaaa-small.jpg bbbbbbbbbbbbbbbbbbbbbb.jpg
    make_photos "$photo_dir" cccccccccccccccccccccc.orphan dddddddddddddddddddddd.jpg.tmp notes.txt
    mkdir -p "${photo_dir}/sub.jpg"
    before="$(find "$photo_dir" -type f -exec sha256sum {} + | sort | sha256sum)"

    send "photos"

    expect "exit code 0" equals "$code" 0
    expect "no messages" equals "$out" ""
    expect "only the .jpg files, with no folder part" equals "$(archive_names "${server}/sent.db")" \
        "aaaaaaaaaaaaaaaaaaaaaa-small.jpg aaaaaaaaaaaaaaaaaaaaaa.jpg bbbbbbbbbbbbbbbbbbbbbb.jpg"
    expect "no temporary file left" empty_dir "$vps_tmp"
    expect "the photo folder is unchanged" equals "$(find "$photo_dir" -type f -exec sha256sum {} + | sort | sha256sum)" "$before"
}

test_send_photos_without_photos_sends_an_empty_archive() {
    send "photos"
    expect "no folder: exit code 0" equals "$code" 0
    expect "no folder: a valid, empty archive" equals "$(archive_names "${server}/sent.db")" ""
    expect "no folder: the shortest archive" equals "$(stat -c %s "${server}/sent.db")" 10240

    mkdir -p "${vps_home}/app/data/photos"
    make_photos "${vps_home}/app/data/photos" notes.txt
    send "photos"
    expect "no .jpg: exit code 0" equals "$code" 0
    expect "no .jpg: a valid, empty archive" equals "$(archive_names "${server}/sent.db")" ""
}

test_send_photos_works_without_a_database() {
    rm "$live"
    make_photos "${vps_home}/app/data/photos" aaaaaaaaaaaaaaaaaaaaaa.jpg
    send "photos"

    expect "exit code 0" equals "$code" 0
    expect "the photo is sent" equals "$(archive_names "${server}/sent.db")" "aaaaaaaaaaaaaaaaaaaaaa.jpg"
}

test_pull_merges_the_photos() {
    make_photos "${vps_home}/app/data/photos" aaaaaaaaaaaaaaaaaaaaaa.jpg aaaaaaaaaaaaaaaaaaaaaa-small.jpg
    pull "2026-12-08 03:17"

    expect "exit code 0" equals "$code" 0
    expect "says what it did" contains "$out" "photos: 2 on the server, 2 new, 0 deleted"
    expect "both files are kept" equals "$(photos)" "aaaaaaaaaaaaaaaaaaaaaa-small.jpg aaaaaaaaaaaaaaaaaaaaaa.jpg"
    expect "the content is the same" equals "$(cat "${lserver_home}/copies/photos/aaaaaaaaaaaaaaaaaaaaaa.jpg")" "jpeg aaaaaaaaaaaaaaaaaaaaaa.jpg"
    expect "the files are for their owner only" equals "$(stat -c %a "${lserver_home}/copies/photos/aaaaaaaaaaaaaaaaaaaaaa.jpg")" 600
    expect "the folder is for its owner only" equals "$(stat -c %a "${lserver_home}/copies/photos")" 700
    expect "a stamp for today" equals "$(stamps)" ".photos-2026-12-08"
    expect "nothing half-done left" test ! -e "${lserver_home}/copies/.incoming-photos"
    expect "no archive left" test ! -e "${lserver_home}/copies/.incoming-photos.tar"
    expect "the push comes after both fetches" equals "$(calls)" "${SSH_CALL}|${PHOTOS_CALL}|push ${PUSH_URL}"
}

test_pull_keeps_a_new_photo_that_is_old_on_the_server() {
    # A photo from 40 days ago that {home-server} does not have yet: the archive holds its old date, and the
    # deletion of photos not seen for 30 days must not take it in the same run.
    make_photos "${vps_home}/app/data/photos" oldoldoldoldoldoldold.jpg
    touch -d "40 days ago" "${vps_home}/app/data/photos/oldoldoldoldoldoldold.jpg"
    pull "2026-12-08 03:17"

    expect "exit code 0" equals "$code" 0
    expect "says it is new and nothing is deleted" contains "$out" "photos: 1 on the server, 1 new, 0 deleted"
    expect "the photo is kept" equals "$(photos)" "oldoldoldoldoldoldold.jpg"
}

test_pull_without_photos_on_the_server_still_stamps() {
    pull "2026-12-08 03:17"

    expect "exit code 0" equals "$code" 0
    expect "says there are none" contains "$out" "photos: 0 on the server, 0 new, 0 deleted"
    expect "a stamp for today" equals "$(stamps)" ".photos-2026-12-08"
    expect "a push" contains "$(calls)" "push ${PUSH_URL}"
}

test_pull_deletes_nothing_when_the_server_sends_no_photos_but_copies_exist() {
    local folder="${lserver_home}/copies/photos"
    make_photos "$folder" oldoldoldoldoldoldold.jpg
    touch -d "40 days ago" "${folder}/oldoldoldoldoldoldold.jpg"
    pull "2026-12-08 03:17"

    expect "exit code 0" equals "$code" 0
    expect "warns and deletes nothing" contains "$out" "the server holds no photos but"
    expect "the old photo stays" equals "$(photos)" "oldoldoldoldoldoldold.jpg"
}

test_pull_keeps_photos_the_server_deleted_for_30_days() {
    local folder="${lserver_home}/copies/photos"
    make_photos "$folder" oldoldoldoldoldoldold.jpg seenseenseenseenseensee.jpg staystaystaystaystaysta.jpg newnewnewnewnewnewnewne.jpg
    make_photos "${vps_home}/app/data/photos" seenseenseenseenseensee.jpg
    # Not on the server any more: one gone for 40 days, one for 29. The seen one is old but on the server.
    touch -d "40 days ago" "${folder}/oldoldoldoldoldoldold.jpg" "${folder}/seenseenseenseenseensee.jpg"
    touch -d "29 days ago" "${folder}/staystaystaystaystaysta.jpg"
    pull "2026-12-08 03:17"

    expect "exit code 0" equals "$code" 0
    expect "says one was deleted" contains "$out" "photos: 1 on the server, 0 new, 1 deleted"
    expect "the one gone for 40 days is deleted, the others stay" equals "$(photos)" \
        "newnewnewnewnewnewnewne.jpg seenseenseenseenseensee.jpg staystaystaystaystaysta.jpg"
    expect "a photo the server still has is seen again" test "$(find "${folder}/seenseenseenseenseensee.jpg" -mtime -1 | wc -l)" -eq 1
    expect "a photo the server no longer has keeps its date" test "$(find "${folder}/staystaystaystaystaysta.jpg" -mtime +28 | wc -l)" -eq 1
}

test_pull_fetches_photos_once_a_day_and_retries_after_a_failure() {
    touch "${server}/photos-refused"
    pull "2026-12-08 03:17"
    expect "exit code 1" equals "$code" 1
    expect "says the photo fetch failed" contains "$out" "the photo fetch failed; the next run tries again"
    expect "the copy is kept" equals "$(copies)" "rsipe-2026-12-08.db"
    expect "no stamp" equals "$(stamps)" ""
    expect "no push" not_contains "$(calls)" "push"

    rm "${server}/photos-refused"
    : > "$log"
    pull "2026-12-08 04:17"
    expect "next hour: exit code 0" equals "$code" 0
    expect "next hour: only the photos are fetched, then a push" equals "$(calls)" "${PHOTOS_CALL}|push ${PUSH_URL}"
    expect "next hour: a stamp" equals "$(stamps)" ".photos-2026-12-08"

    : > "$log"
    pull "2026-12-08 05:17"
    expect "after that: a push and no fetch" equals "$(calls)" "push ${PUSH_URL}"
}

test_pull_names_an_old_send_script() {
    # The server still has the send script from before the photos: it refuses `photos`.
    sed -e 's/^    photos) mode=photos ;;$/    xphotos) mode=photos ;;/' \
        -e "s/only 'send' or 'photos' is allowed/only 'send' is allowed/" "${DEPLOY_DIR}/rsipe-com-backup-send.sh" > "$send_script"
    expect "the old script was made" equals "$(grep -c '^    photos) mode=photos ;;$' "$send_script" || true)" "0"
    expect "the old script refuses as the old one did" equals "$(grep -c "only 'send' is allowed" "$send_script" || true)" "1"
    pull "2026-12-08 03:17"

    expect "exit code 1" equals "$code" 1
    expect "says to install the new send script" contains "$out" "does not know 'photos' yet: install deploy/rsipe-com-backup-send.sh"
    expect "the copy is kept" equals "$(copies)" "rsipe-2026-12-08.db"
    expect "no stamp" equals "$(stamps)" ""
    expect "no push" not_contains "$(calls)" "push"
}

# make_archive <file> <how>: a photo archive the pull script must refuse.
make_archive() {
    local file="$1" kind="$2" dir="${server}/archive-src"
    rm -rf "$dir"
    mkdir -p "$dir"
    printf 'jpeg' > "${dir}/aaaaaaaaaaaaaaaaaaaaaa.jpg"
    case "$kind" in
        wrong-name)
            printf 'x' > "${dir}/passwd"
            tar -cf "$file" -C "$dir" aaaaaaaaaaaaaaaaaaaaaa.jpg passwd ;;
        subfolder)
            mkdir "${dir}/sub"
            printf 'x' > "${dir}/sub/bbbbbbbbbbbbbbbbbbbbbb.jpg"
            tar -cf "$file" -C "$dir" aaaaaaaaaaaaaaaaaaaaaa.jpg sub/bbbbbbbbbbbbbbbbbbbbbb.jpg ;;
        symlink)
            ln -s /etc/passwd "${dir}/bbbbbbbbbbbbbbbbbbbbbb.jpg"
            tar -cf "$file" -C "$dir" aaaaaaaaaaaaaaaaaaaaaa.jpg bbbbbbbbbbbbbbbbbbbbbb.jpg ;;
        traversal) tar -cf "$file" -C "$dir" --transform 's|^|../|' aaaaaaaaaaaaaaaaaaaaaa.jpg ;;
        garbage) head -c 3000 /dev/urandom > "$file" ;;
    esac
}

test_pull_refuses_a_bad_photo_archive() {
    local kind
    for kind in wrong-name subfolder symlink traversal garbage; do
        rm -rf "${lserver_home}/copies"
        : > "$log"
        make_archive "${server}/bad.tar" "$kind"
        echo "${server}/bad.tar" > "${server}/photos-sends"
        pull "2026-12-08 03:17"

        expect "${kind}: exit code 1" equals "$code" 1
        expect "${kind}: says none were kept" contains "$out" "none were kept"
        expect "${kind}: no photo kept" equals "$(photos)" ""
        expect "${kind}: no stamp" equals "$(stamps)" ""
        expect "${kind}: nothing written outside the folder" test ! -e "${lserver_home}/aaaaaaaaaaaaaaaaaaaaaa.jpg"
        expect "${kind}: nothing half-done left" test ! -e "${lserver_home}/copies/.incoming-photos"
        expect "${kind}: no push" not_contains "$(calls)" "push"
    done
}

test_pull_photos_past_the_size_limit_are_not_kept() {
    make_photos "${vps_home}/app/data/photos" aaaaaaaaaaaaaaaaaaaaaa.jpg
    head -c 65536 /dev/zero > "${vps_home}/app/data/photos/bbbbbbbbbbbbbbbbbbbbbb.jpg"
    # The pull script with a limit of 32 KiB, below the size of the photos.
    pull_script="${server}/small-pull.sh"
    sed 's/^readonly MAX_PHOTOS_KIB=.*/readonly MAX_PHOTOS_KIB=32/' "$PULL_SCRIPT" > "$pull_script"
    expect "the limit line was replaced" grep -qx 'readonly MAX_PHOTOS_KIB=32' "$pull_script"
    pull "2026-12-08 03:17"

    expect "exit code 1" equals "$code" 1
    expect "says the limit was reached" contains "$out" "the fetched photos reached the limit of 32 KiB, so none were kept"
    expect "no photo kept" equals "$(photos)" ""
    expect "no stamp" equals "$(stamps)" ""
    expect "no archive left" test ! -e "${lserver_home}/copies/.incoming-photos.tar"
}

test_pull_removes_old_stamps() {
    mkdir -p "${lserver_home}/copies"
    touch -d "10 days ago" "${lserver_home}/copies/.photos-2026-11-28"
    pull "2026-12-08 03:17"

    expect "exit code 0" equals "$code" 0
    expect "only today's stamp is left" equals "$(stamps)" ".photos-2026-12-08"
}

run_test test_one_copy_step
run_test test_send_writes_a_checked_copy
run_test test_send_refuses_other_commands
run_test test_send_without_database_fails
run_test test_send_without_sqlite3_fails
run_test test_send_without_copy_step_fails
run_test test_send_of_a_damaged_database_fails
run_test test_pull_saves_todays_copy
run_test test_pull_starts_at_three
run_test test_pull_catches_up_later_in_the_day
run_test test_pushes_only_while_copies_are_on_time
run_test test_failed_fetch_keeps_every_copy
run_test test_damaged_fetch_is_not_kept
run_test test_fetch_without_migration_history_is_not_kept
run_test test_fetch_past_the_size_limit_is_not_kept
run_test test_keeps_30_days
run_test test_only_today_stays_after_a_long_gap
run_test test_failed_push_keeps_the_copy_and_tries_again
run_test test_push_off
run_test test_pull_refuses_a_bad_push_url
run_test test_pull_names_a_missing_tool
run_test test_pull_runs_one_at_a_time
run_test test_send_photos_archives_only_the_photo_files
run_test test_send_photos_without_photos_sends_an_empty_archive
run_test test_send_photos_works_without_a_database
run_test test_pull_merges_the_photos
run_test test_pull_keeps_a_new_photo_that_is_old_on_the_server
run_test test_pull_without_photos_on_the_server_still_stamps
run_test test_pull_deletes_nothing_when_the_server_sends_no_photos_but_copies_exist
run_test test_pull_keeps_photos_the_server_deleted_for_30_days
run_test test_pull_fetches_photos_once_a_day_and_retries_after_a_failure
run_test test_pull_names_an_old_send_script
run_test test_pull_refuses_a_bad_photo_archive
run_test test_pull_photos_past_the_size_limit_are_not_kept
run_test test_pull_removes_old_stamps

echo "${passed} passed, ${failed} failed"
(( failed == 0 ))
