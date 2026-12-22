#!/usr/bin/env bash
#
# Fetches a checked copy of rsipe.com's database and its photos every night, on the home server.
# Install it as a root-owned file:
#
#   install -o root -g root -m 0755 rsipe-com-backup-pull.sh /usr/local/bin/rsipe-com-backup-pull
#
# and run it every hour as the user rsipe-backup, with this line in /etc/cron.d/rsipe-backup
# ({minute} is the minute of each hour that it runs):
#
#   {minute} * * * * rsipe-backup /usr/local/bin/rsipe-com-backup-pull 2>&1 | logger -t rsipe-backup
#
# The server it fetches from is in ~/server-login, one line such as user@host, so the repository
# does not name it. Create that file before the first run.
#
# From FIRST_HOUR, when today's copy is missing, it fetches a copy over SSH with the user's key (the VPS
# runs rsipe-com-backup-send for it), checks it, and saves it as ~/copies/rsipe-{yyyy-MM-dd}.db.
# After a good copy it deletes the copies from 30 days ago or before. A failed fetch or check keeps
# no file and deletes nothing; the next hourly run tries again.
#
# The photos follow, once a day, with the same key (the send script's `photos` command: a tar archive
# of the photo files). They are merged into ~/copies/photos, which holds every photo the server has
# had in the last 30 days: a photo the server deleted stays until its file has not been seen on the
# server for 30 days, so a copy of the database from 30 days ago finds its photos. A good fetch writes
# ~/copies/.photos-{yyyy-MM-dd}; a failed one writes nothing, so the next run tries it again.
#
# Each run that finds the copies on time (today's copy and today's photos, or yesterday's before
# FIRST_HOUR) calls Uptime Kuma's push URL, which ~/kuma-push-url holds ("off" until Kuma has the monitor).
# Kuma alerts when the calls stop for 3 hours. Every hour, not once a day, because Kuma checks a push
# monitor first one interval after it starts, and the home server restarts every night.

set -euo pipefail
umask 077

readonly LOGIN_FILE="${HOME}/server-login"
readonly COPIES_DIR="${HOME}/copies"
readonly PHOTOS_DIR="${COPIES_DIR}/photos"
readonly PUSH_URL_FILE="${HOME}/kuma-push-url"
readonly FIRST_HOUR=3
readonly KEEP_DAYS=30
# Every kept database copy must find its photos, so the photos are kept as long as the copies.
readonly KEEP_PHOTO_DAYS=$KEEP_DAYS
# The largest copy it takes, in KiB: 1 GiB. The server could send without end, and the disk is
# shared with everything else on the home server.
readonly MAX_COPY_KIB=1048576
# The largest photo archive it takes, in KiB: 2 GiB.
readonly MAX_PHOTOS_KIB=2097152
# The name of a photo file: PhotoFiles on the server writes {name}.jpg and {name}-small.jpg.
readonly PHOTO_FILE='^[A-Za-z0-9_-]+(-small)?\.jpg$'

fail() {
    echo "rsipe-com-backup-pull: $*" >&2
    exit 1
}

say() {
    echo "rsipe-com-backup-pull: $*"
}

# Fetches today's copy, checks it and saves it as $copy. Exits on any failure.
fetch() {
    local incoming="${COPIES_DIR}/.incoming.db"
    local error check migrations
    rm -f -- "$incoming"

    # The size limit is for this ssh only. Past it, ssh can't write on, and the fetch fails.
    if ! error="$( (ulimit -S -f "$MAX_COPY_KIB"; exec ssh -C -o BatchMode=yes -o StrictHostKeyChecking=yes -o ConnectTimeout=30 \
        -o ServerAliveInterval=15 -o ServerAliveCountMax=4 "$server_login" send 2>&1 > "$incoming") )"; then
        if (( $(stat -c %s -- "$incoming") >= MAX_COPY_KIB * 1024 )); then
            fail "the fetched copy reached the limit of ${MAX_COPY_KIB} KiB, so it was not kept. When the" \
                "database really is that large, raise MAX_COPY_KIB in /usr/local/bin/rsipe-com-backup-pull"
        fi
        fail "the fetch failed, so there is no copy for ${today} yet; the next run tries again." \
            "ssh said: ${error:-nothing}"
    fi

    # Kept only when SQLite finds no damage and it holds RSipe's migration history. The file comes
    # from another machine, so a function in its schema must not run here: -safe and
    # trusted_schema=OFF, as the copy step reads the live database.
    check="$(sqlite3 -safe -readonly -bail "$incoming" 'PRAGMA trusted_schema=OFF; PRAGMA quick_check;' 2>&1 || true)"
    [[ "$check" == "ok" ]] || fail "the fetched copy failed its check (quick_check: ${check:-no answer})," \
        "so it was not kept; the next run tries again"
    migrations="$(sqlite3 -safe -readonly -bail "$incoming" \
        'PRAGMA trusted_schema=OFF; SELECT COUNT(*) FROM "__EFMigrationsHistory";' 2>&1 || true)"
    if [[ ! "$migrations" =~ ^[0-9]+$ ]] || (( migrations == 0 )); then
        fail "the fetched copy has no migration history (${migrations:-no answer}), so it was not kept"
    fi

    mv -- "$incoming" "$copy"
    say "saved $(basename -- "$copy"): $(stat -c %s -- "$copy") bytes, ${migrations} migrations"
}

# Deletes the copies from 30 days ago or before. Never today's, the newest.
delete_old_copies() {
    local cutoff file day removed=0
    cutoff="$(date -d "${today} -${KEEP_DAYS} days" +%F)"
    for file in "${COPIES_DIR}"/rsipe-[0-9][0-9][0-9][0-9]-[0-9][0-9]-[0-9][0-9].db; do
        [[ -f "$file" && "$file" != "$copy" ]] || continue
        day="$(basename -- "$file" .db)"
        day="${day#rsipe-}"
        if [[ ! "$day" > "$cutoff" ]]; then
            rm -f -- "$file"
            removed=$((removed + 1))
        fi
    done
    (( removed == 0 )) || say "deleted ${removed} copies from ${cutoff} or before"
}

# Fetches the photos, checks the archive, and merges it into ~/copies/photos. Exits on any failure,
# keeping no photo of the archive. Writes $stamp when it is done.
fetch_photos() {
    local incoming="${COPIES_DIR}/.incoming-photos.tar" staging="${COPIES_DIR}/.incoming-photos"
    local error listing file name seen=0 added=0 deleted
    rm -rf -- "$incoming" "$staging"

    # The size limit is for this ssh only. Past it, ssh can't write on, and the fetch fails.
    if ! error="$( (ulimit -S -f "$MAX_PHOTOS_KIB"; exec ssh -o BatchMode=yes -o StrictHostKeyChecking=yes \
        -o ConnectTimeout=30 -o ServerAliveInterval=15 -o ServerAliveCountMax=4 "$server_login" photos 2>&1 > "$incoming") )"; then
        if (( $(stat -c %s -- "$incoming") >= MAX_PHOTOS_KIB * 1024 )); then
            fail "the fetched photos reached the limit of ${MAX_PHOTOS_KIB} KiB, so none were kept. When the" \
                "photos really are that large, raise MAX_PHOTOS_KIB in /usr/local/bin/rsipe-com-backup-pull"
        fi
        # The refusal of a send script that has no 'photos' command yet.
        if [[ "$error" == *"only 'send' is allowed"* ]]; then
            fail "the server's rsipe-com-backup-send does not know 'photos' yet: install deploy/rsipe-com-backup-send.sh" \
                "there as /usr/local/bin/rsipe-com-backup-send (docs/features/backups.md)"
        fi
        fail "the photo fetch failed; the next run tries again. ssh said: ${error:-nothing}"
    fi

    # The archive comes from another machine: plain files only, since a link could make tar write
    # outside the staging folder, and only files with a photo's name.
    listing="$(tar -tvf "$incoming" 2>&1)" \
        || fail "the fetched photos are not a tar archive (${listing:-no answer}), so none were kept; the next run tries again"
    if [[ -n "$listing" ]] && grep -q -v '^-' <<< "$listing"; then
        fail "the fetched photos hold an entry that is not a plain file, so none were kept"
    fi
    mkdir -p -- "$staging"
    tar -xf "$incoming" -C "$staging" --no-same-owner --no-same-permissions \
        || fail "the fetched photos could not be unpacked, so none were kept; the next run tries again"
    while IFS= read -r -d '' file; do
        name="$(basename -- "$file")"
        [[ -f "$file" && ! -L "$file" && "$file" == "${staging}/${name}" && "$name" =~ $PHOTO_FILE ]] \
            || fail "the fetched photos hold a file that is not a photo (${name}), so none were kept"
        seen=$((seen + 1))
    done < <(find "$staging" -mindepth 1 -print0)

    # Merge. A name is random and its content never changes, so a file that is there stays. Every
    # fetched photo gets the time of this fetch: it says when the server last had the file, and a new
    # file would otherwise keep the date in the archive, so the deletion below could take it at once.
    mkdir -p -- "$PHOTOS_DIR"
    for file in "$staging"/*.jpg; do
        [[ -e "$file" ]] || continue
        name="$(basename -- "$file")"
        if [[ ! -e "${PHOTOS_DIR}/${name}" ]]; then
            mv -- "$file" "${PHOTOS_DIR}/${name}"
            added=$((added + 1))
        fi
        touch -- "${PHOTOS_DIR}/${name}"
    done
    # An empty archive while photos are kept here may mean a lost photo folder on the server: keep
    # every photo then, so the copy that could put them back stays.
    deleted=0
    if (( seen > 0 )) || [[ -z "$(find "$PHOTOS_DIR" -maxdepth 1 -type f -name '*.jpg' -print -quit)" ]]; then
        deleted="$(find "$PHOTOS_DIR" -maxdepth 1 -type f -name '*.jpg' -mtime +"$KEEP_PHOTO_DAYS" -print -delete | wc -l)"
    else
        say "warning: the server holds no photos but ${PHOTOS_DIR} does, so none were deleted"
    fi
    rm -rf -- "$incoming" "$staging"

    touch -- "$stamp"
    find "$COPIES_DIR" -maxdepth 1 -type f -name '.photos-????-??-??' -mtime +3 -delete
    say "photos: ${seen} on the server, ${added} new, ${deleted} deleted (not seen for more than ${KEEP_PHOTO_DAYS} days)"
}

# 1. Check the tools, the server's login and the push URL on every run, so a broken setup shows in
#    the log at once.
for tool in ssh:openssh-client sqlite3:sqlite3 curl:curl flock:util-linux tar:tar; do
    command -v "${tool%%:*}" > /dev/null || fail "${tool%%:*} is missing; install it with: sudo apt install ${tool#*:}"
done
[[ -f "$LOGIN_FILE" ]] || fail "${LOGIN_FILE} is missing; put the server's SSH login in it, such as user@host"
server_login="$(head -n 1 -- "$LOGIN_FILE")"
# The first character is a letter or digit, so ssh can't read the line as an option.
[[ "$server_login" =~ ^[A-Za-z0-9_][A-Za-z0-9._-]*@[A-Za-z0-9][A-Za-z0-9.-]*$ ]] \
    || fail "${LOGIN_FILE} must hold the server's SSH login, such as user@host"
readonly server_login
[[ -f "$PUSH_URL_FILE" ]] || fail "${PUSH_URL_FILE} is missing; put Kuma's push URL in it, or 'off'"
push_url="$(head -n 1 -- "$PUSH_URL_FILE")"
[[ "$push_url" == "off" || "$push_url" =~ ^https?://[^[:space:]\"\\]+$ ]] \
    || fail "${PUSH_URL_FILE} must hold Kuma's push URL (http://…) or 'off'"

# 2. One run at a time.
mkdir -p -- "$COPIES_DIR"
exec 9> "${COPIES_DIR}/.lock"
flock -n 9 || { say "another run is busy, so this one stops"; exit 0; }
trap 'rm -rf -- "${COPIES_DIR}/.incoming.db" "${COPIES_DIR}/.incoming-photos.tar" "${COPIES_DIR}/.incoming-photos"' EXIT

# 3. Today's copy and photos: fetched from FIRST_HOUR when they are missing. One call to date, so the
#    date and the hour agree at midnight.
read -r today hour < <(date '+%F %H')
copy="${COPIES_DIR}/rsipe-${today}.db"
stamp="${COPIES_DIR}/.photos-${today}"
if (( 10#$hour >= FIRST_HOUR )); then
    if [[ ! -e "$copy" ]]; then
        fetch
        delete_old_copies
        [[ "$push_url" != "off" ]] || say "Kuma is not told, because ${PUSH_URL_FILE} says off"
    fi
    [[ -e "$stamp" ]] || fetch_photos
fi

# 4. Tell Kuma while the copies are on time: today's copy and today's photos are there, or it is
#    before FIRST_HOUR and yesterday's are. The URL goes in through stdin, so other users can't read it in
#    the process list.
[[ "$push_url" != "off" ]] || exit 0
yesterday="$(date -d "${today} -1 day" +%F)"
# on_time <name before the date> <name after the date>: today's file is there, or it is before FIRST_HOUR
# and yesterday's is.
on_time() {
    [[ -e "${COPIES_DIR}/${1}${today}${2}" ]] && return 0
    (( 10#$hour < FIRST_HOUR )) && [[ -e "${COPIES_DIR}/${1}${yesterday}${2}" ]]
}
on_time rsipe- .db && on_time .photos- "" || exit 0
printf 'url = "%s"\n' "$push_url" \
    | curl -fsS -o /dev/null --max-time 10 -K - \
    || fail "telling Kuma failed; the next run tries again. Check that Kuma runs and the URL in" \
        "${PUSH_URL_FILE}"
