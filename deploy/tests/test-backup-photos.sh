#!/usr/bin/env bash
#
# Backup tests: the photos. The send script's `photos` command (deploy/rsipe-com-backup-send.sh) and
# the photo part of the pull script (deploy/rsipe-com-backup-pull.sh): the archive, the merge, the 30
# days a missing photo is kept, the once-a-day stamp and the checks of a fetched archive. The fake
# machines are in lib-backup.sh. Needs Linux with sqlite3 and flock:
#
#   bash deploy/tests/test-backup-photos.sh

set -euo pipefail

# shellcheck source-path=SCRIPTDIR source=lib-backup.sh
source "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lib-backup.sh"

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

finish
