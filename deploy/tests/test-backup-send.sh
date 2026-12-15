#!/usr/bin/env bash
#
# Backup tests: the send script deploy/rsipe-com-backup-send.sh (the backup key's forced command on the
# VPS, with the copy step deploy/rsipe-com-db-copy.sh next to it, as on the server), run with the `send`
# command. The photos command is in test-backup-photos.sh. The fake machines are in lib-backup.sh.
# Needs Linux with sqlite3 and flock:
#
#   bash deploy/tests/test-backup-send.sh

set -euo pipefail

# shellcheck source-path=SCRIPTDIR source=lib-backup.sh
source "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lib-backup.sh"

hash_of() {
    sha256sum "$1" | cut -d' ' -f1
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

run_test test_send_writes_a_checked_copy
run_test test_send_refuses_other_commands
run_test test_send_without_database_fails
run_test test_send_without_sqlite3_fails
run_test test_send_without_copy_step_fails
run_test test_send_of_a_damaged_database_fails

finish
