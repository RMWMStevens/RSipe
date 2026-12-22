#!/usr/bin/env bash
#
# Backup tests: the database copy of the pull script deploy/rsipe-com-backup-pull.sh (cron on the
# home server): the copy, the hour, the push to Uptime Kuma, the checks of a fetched copy and the 30
# days kept. The photos of the pull script are in test-backup-photos.sh. The fake machines are in
# lib-backup.sh. Needs Linux with sqlite3 and flock:
#
#   bash deploy/tests/test-backup-pull.sh

set -euo pipefail

# shellcheck source-path=SCRIPTDIR source=lib-backup.sh
source "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lib-backup.sh"

# make_old_copies <first day> <days>: copies dated <days> days from <first day> on.
make_old_copies() {
    local day
    mkdir -p "${lserver_home}/copies"
    for (( day = 0; day < $2; day++ )); do
        echo "copy" > "${lserver_home}/copies/rsipe-$(date -d "$1 +${day} days" +%F).db"
    done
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

test_pull_refuses_a_bad_server_login() {
    local value
    for value in "" "server.example" "-oProxyCommand=x@server.example" "rsipe@server.example extra"; do
        printf '%s\n' "$value" > "${lserver_home}/server-login"
        pull "2026-12-08 03:17"
        expect "'${value}': exit code 1" equals "$code" 1
        expect "'${value}': says what it needs" contains "$out" "server-login must hold the server's SSH login, such as user@host"
    done
    rm "${lserver_home}/server-login"
    pull "2026-12-08 03:17"
    expect "missing: says what to do" contains "$out" "server-login is missing; put the server's SSH login in it"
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
run_test test_pull_refuses_a_bad_server_login
run_test test_pull_names_a_missing_tool
run_test test_pull_runs_one_at_a_time

finish
