# Backups

Every night a checked copy of RSipe's database leaves the server for the home server, {home-server}, which keeps 30 days of copies. When copies stop, a push on the phone says so. A copy from {home-server} goes back on the server with the restore steps of [Migrations](../migrations.md#put-a-copy-back).

## What is copied, when and where

- **What:** `~/app/data/rsipe.db` on the server, the only data RSipe has. Photos are not in it; when RSipe gets a photo folder, the backup must take that folder too.
- **How:** with the [copy step](../migrations.md#a-copy-before-each-migration) that the deploy also uses: `VACUUM INTO` a temporary file, `PRAGMA quick_check`, then a rename. It reads one consistent state while the app keeps working, and only reads the live database.
- **When:** cron on {home-server} runs the pull script every hour at {minute} past. From 03:00, when today's copy is missing, it fetches one. So a night when {home-server} or the server was off is caught up later that day, and the copy goes back to {time} by itself.
- **Where:** `/var/lib/rsipe-backup/copies/rsipe-{yyyy-MM-dd}.db` on {home-server}, owned by the user `rsipe-backup`, mode 600, in a folder with mode 700. The date is {home-server}'s own, in local time.
- **How long:** after each good copy, the pull script deletes the copies from 30 days ago or before, so 30 stay. It never deletes today's. The 30 days also bound how long the name and address of a deleted account stay in a copy.

The server holds no key to {home-server}: {home-server} fetches. So a break-in on the server can't reach, change or delete the copies.

## How a copy is fetched

```mermaid
sequenceDiagram
    participant Cron as cron on {home-server}
    participant Pull as rsipe-com-backup-pull
    participant Send as rsipe-com-backup-send on the server
    participant Copy as rsipe-com-db-copy
    participant Kuma as Uptime Kuma on {home-server}
    participant Phone as ntfy on the phone

    Cron->>Pull: Every hour at {minute} past, as rsipe-backup
    alt From 03:00, and no copy for today yet
        Pull->>Send: ssh rsipe@{server} send, with the backup key
        Send->>Copy: rsipe.db into a private temporary folder
        Copy-->>Send: The checked copy
        Send-->>Pull: The copy on its output, then the folder is removed
        Pull->>Pull: quick_check gives ok, and the migration history has rows
        Pull->>Pull: Save as rsipe-{date}.db, delete the copies of 30 days ago or before
    end
    opt Today's copy is there, or before 03:00 yesterday's
        Pull->>Kuma: GET the push URL
    end
    Kuma->>Phone: No push for 3 hours gives "down", the next push "up"
```

1. **The backup key.** {home-server}'s user `rsipe-backup` has an SSH key that the server's user `rsipe` accepts only as `restrict,command="/usr/local/bin/rsipe-com-backup-send"`. It can't open a shell, forward a port or run anything else. The send script accepts no command or `send`, and refuses everything else.
2. **The send script** (`deploy/rsipe-com-backup-send.sh`) makes the copy with the copy step in a folder from `mktemp -d`, writes it to its output, and removes the folder when it ends, also when the connection drops. When the database, `sqlite3` or the copy step is missing, or the copy or its check fails, it exits with 1 and a message that says how to fix it, and writes nothing to its output.
3. **The pull script** (`deploy/rsipe-com-backup-pull.sh`) checks its tools and settings on every run, then takes a lock, so two runs never overlap. It fetches into `copies/.incoming.db` with `BatchMode` and `StrictHostKeyChecking`, so it never waits for a prompt or trusts a changed host key. A fetch stops at 1 GiB (`MAX_COPY_KIB`, a file size limit on the `ssh` it runs), so a server that sends without end can't fill {home-server}'s disk. It keeps the file only when `PRAGMA quick_check` gives `ok` and `__EFMigrationsHistory` has at least one row; only then does it rename it and delete old copies. It reads the file with `sqlite3 -safe` and `trusted_schema=OFF`, as the copy step reads the live database, because the file comes from another machine. A failed fetch or check keeps no file and deletes nothing, and the next hourly run tries again.
4. **The log** goes to syslog with the tag `rsipe-backup` (`/var/log/syslog` on {home-server}, rotated with it; `grep 'rsipe-backup:'` finds its lines, without cron's own `(rsipe-backup) CMD` lines). A run that has nothing to do writes nothing. A line looks like `rsipe-com-backup-pull: saved rsipe-2026-12-09.db: 114688 bytes, 2 migrations`.

## The alert

An Uptime Kuma push monitor on {home-server}, `RSipe backups`, with a heartbeat interval of 3 hours and 0 retries, sends its "down" and "up" as ntfy pushes, through the same notification as Kuma's uptime check of rsipe.com. The pull script calls its push URL on every run while the copies are on time: when today's copy is there, or before 03:00 when yesterday's is. So when fetches fail from {time} on, the last push was at {time} and the alert comes at about {time}. The same goes for every other way copies stop: a broken key, a missing tool, a stopped cron.

The pull script calls Kuma every hour rather than once a day, because Kuma checks a push monitor for the first time one full interval after it starts (`server/model/monitor.js`, "Delay Push Type", Uptime Kuma 2.5.13), and {home-server} restarts every night at {restart-time}. With a daily push and an interval over 24 hours, the check would never run.

The push names no data: Kuma's own URL with `status=up&msg=OK`. The URL goes to `curl` through its standard input, so other users on {home-server} can't read it in the process list.

When {home-server} itself is down, there are no copies and no alert either, because Kuma runs on the same machine.

## Settings

| Where | What |
|---|---|
| `/var/lib/rsipe-backup/kuma-push-url` on {home-server} | Kuma's push URL on one line, or `off` while Kuma has no monitor yet. The pull script stops with a message when the file is missing or holds anything else. Mode 600 |
| `/var/lib/rsipe-backup/.ssh/` on {home-server} | The backup key (`id_ed25519`) and the server's host key in `known_hosts` |
| `~/.ssh/authorized_keys` of `rsipe` on the server | The backup key's line, with `restrict,command=` |
| `/etc/cron.d/rsipe-backup` on {home-server} | `{minute} * * * * rsipe-backup /usr/local/bin/rsipe-com-backup-pull 2>&1 \| logger -t rsipe-backup` |

The scripts are installed by hand, as their first lines say: the send script and the copy step in `/usr/local/bin` on the server, the pull script in `/usr/local/bin` on {home-server}. A deploy changes neither.

## Put a nightly copy back on the server

A nightly copy goes back with the same steps as a copy from before a migration. First bring it to `~/app/backups/` on the server; the name `nightly-…` keeps the deploy from counting it as one of its own copies.

**1. {home-server}, as `{home-server}`:** put the date of the copy after `d=`. The block copies it to the home folder, readable by `{home-server}`.

```bash
if [ "$(hostname)" = "{home-server}" ]; then
  d=YYYY-MM-DD; f=/var/lib/rsipe-backup/copies/rsipe-$d.db
  sudo test -f "$f" && sudo install -o {home-server} -g {home-server} -m 600 "$f" ~/rsipe-$d.db && ls -l ~/rsipe-$d.db || echo "STOP: no copy for $d"
else echo "STOP: not {home-server}"; fi; echo "--- end"
```

**2. PowerShell on the PC:** with the same date. It carries the file from {home-server} to the server and removes the carried files.

```powershell
$d = "YYYY-MM-DD"; scp "{home-server}:rsipe-$d.db" "$env:TEMP\rsipe-$d.db"; if ($?) { scp "$env:TEMP\rsipe-$d.db" "web:/root/rsipe-$d.db" }; Remove-Item "$env:TEMP\rsipe-$d.db" -ErrorAction SilentlyContinue; ssh {home-server} "rm -f rsipe-$d.db"; "--- end"
```

**3. The server, as root ({admin-panel} terminal):** with the same date. It puts the copy in `~/app/backups/` as `nightly-rsipe-{date}.db`, owned by `rsipe`, and checks it.

```bash
if [ "$(hostname)" = "{server}" ]; then
  d=YYYY-MM-DD; h=$(getent passwd rsipe | cut -d: -f6); b="$h/app/backups"
  install -d -o rsipe -g rsipe -m 700 "$b" && install -o rsipe -g rsipe -m 600 "/root/rsipe-$d.db" "$b/nightly-rsipe-$d.db" && rm "/root/rsipe-$d.db" &&
  echo "check: $(sudo -u rsipe sqlite3 -safe -batch "$b/nightly-rsipe-$d.db" 'PRAGMA quick_check;')" && echo "copy: nightly-rsipe-$d.db"
else echo "STOP: not {server}"; fi; echo "--- end"
```

**Expected:** `check: ok` and `copy: nightly-rsipe-{date}.db`. Then follow [Put a copy back](../migrations.md#put-a-copy-back) with that name. Once the site works on it, remove the file from `~/app/backups/` with `rm`: the deploy leaves `nightly-` files alone.

## Tests

`deploy/tests/test-backup.sh` runs in CI's build job with the runner's own `sqlite3`. It runs the send script and the copy step as they are installed on the server, against a database in WAL mode with two migrations, and the pull script against a fake home server. A fake `ssh` plays the connection by running the send script, a fake `curl` records the push, and a fake `date` sets the time. All tests stop before the pull script runs when the fake `ssh` or `curl` is not the one it would find. It covers: the copy has the live data and the live file doesn't change; other commands are refused; a missing database, `sqlite3` or copy step; the hour of 03:00; a catch-up later in the day; a refused key, a half copy, a database without migration history and a copy past the size limit (on a copy of the pull script with a 64 KiB limit), which keep no file and delete nothing; 30 days of copies; the push only while copies are on time, and again after a failed push; `off`; a bad push URL; a missing tool; and the lock. It also checks that only `rsipe-com-db-copy.sh` holds `VACUUM INTO` in `deploy/`.

## Files

- [`deploy/rsipe-com-backup-send.sh`](../../deploy/rsipe-com-backup-send.sh), [`deploy/rsipe-com-db-copy.sh`](../../deploy/rsipe-com-db-copy.sh)
- [`deploy/rsipe-com-backup-pull.sh`](../../deploy/rsipe-com-backup-pull.sh)
- [`deploy/tests/test-backup.sh`](../../deploy/tests/test-backup.sh), [`.github/workflows/ci.yml`](../../.github/workflows/ci.yml)
