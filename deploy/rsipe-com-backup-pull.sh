#!/usr/bin/env bash
#
# Fetches a checked copy of rsipe.com's database every night, on the home server ({home-server}). Install
# it as a root-owned file:
#
#   install -o root -g root -m 0755 rsipe-com-backup-pull.sh /usr/local/bin/rsipe-com-backup-pull
#
# and run it every hour as the user rsipe-backup, with this line in /etc/cron.d/rsipe-backup:
#
#   17 * * * * rsipe-backup /usr/local/bin/rsipe-com-backup-pull 2>&1 | logger -t rsipe-backup
#
# From 03:00, when today's copy is missing, it fetches a copy over SSH with the user's key (the VPS
# runs rsipe-com-backup-send for it), checks it, and saves it as ~/copies/rsipe-{yyyy-MM-dd}.db.
# After a good copy it deletes the copies from 30 days ago or before. A failed fetch or check keeps
# no file and deletes nothing; the next hourly run tries again.
#
# Each run that finds the copies on time (today's, or yesterday's before 03:00) calls Uptime Kuma's
# push URL, which ~/kuma-push-url holds ("off" until Kuma has the monitor). Kuma alerts when the
# calls stop for 3 hours. Every hour, not once a day, because Kuma checks a push monitor first one
# interval after it starts, and {home-server} restarts every night.

set -euo pipefail
umask 077

readonly VPS="rsipe@{server}"
readonly COPIES_DIR="${HOME}/copies"
readonly PUSH_URL_FILE="${HOME}/kuma-push-url"
readonly FIRST_HOUR=3
readonly KEEP_DAYS=30
# The largest copy it takes, in KiB: 1 GiB. The server could send without end, and the disk is
# shared with everything else on {home-server}.
readonly MAX_COPY_KIB=1048576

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
    trap 'rm -f -- "${COPIES_DIR}/.incoming.db"' EXIT

    # Past the limit, ssh can't write on: it stops, and the fetch fails.
    ulimit -S -f "$MAX_COPY_KIB"
    if ! error="$(ssh -C -o BatchMode=yes -o StrictHostKeyChecking=yes -o ConnectTimeout=30 \
        -o ServerAliveInterval=15 -o ServerAliveCountMax=4 "$VPS" send 2>&1 > "$incoming")"; then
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

# 1. Check the tools and the push URL on every run, so a broken setup shows in the log at once.
for tool in ssh:openssh-client sqlite3:sqlite3 curl:curl flock:util-linux; do
    command -v "${tool%%:*}" > /dev/null || fail "${tool%%:*} is missing; install it with: sudo apt install ${tool#*:}"
done
[[ -f "$PUSH_URL_FILE" ]] || fail "${PUSH_URL_FILE} is missing; put Kuma's push URL in it, or 'off'"
push_url="$(head -n 1 -- "$PUSH_URL_FILE")"
[[ "$push_url" == "off" || "$push_url" =~ ^https?://[^[:space:]\"\\]+$ ]] \
    || fail "${PUSH_URL_FILE} must hold Kuma's push URL (http://…) or 'off'"

# 2. One run at a time.
mkdir -p -- "$COPIES_DIR"
exec 9> "${COPIES_DIR}/.lock"
flock -n 9 || { say "another run is busy, so this one stops"; exit 0; }

# 3. Today's copy: fetched from 03:00 when it is missing. One call to date, so the date and the
#    hour agree at midnight.
read -r today hour < <(date '+%F %H')
copy="${COPIES_DIR}/rsipe-${today}.db"
if [[ ! -e "$copy" ]] && (( 10#$hour >= FIRST_HOUR )); then
    fetch
    delete_old_copies
    [[ "$push_url" != "off" ]] || say "Kuma is not told, because ${PUSH_URL_FILE} says off"
fi

# 4. Tell Kuma while the copies are on time: today's copy is there, or it is before 03:00 and
#    yesterday's is there. The URL goes in through stdin, so other users can't read it in the
#    process list.
[[ "$push_url" != "off" ]] || exit 0
if [[ ! -e "$copy" ]]; then
    yesterday="${COPIES_DIR}/rsipe-$(date -d "${today} -1 day" +%F).db"
    if (( 10#$hour >= FIRST_HOUR )) || [[ ! -e "$yesterday" ]]; then
        exit 0
    fi
fi
printf 'url = "%s"\n' "$push_url" \
    | curl -fsS -o /dev/null --max-time 10 -K - \
    || fail "telling Kuma failed; the next run tries again. Check that Kuma runs (pm2 list, as" \
        "{home-server}) and the URL in ${PUSH_URL_FILE}"
