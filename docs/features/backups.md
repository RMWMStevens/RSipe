# Backups

Every night a checked copy of RSipe's database, and the recipe photos, leave the server for a home server, which keeps 30 days of copies. When copies stop, a push on the phone says so. A copy from the home server goes back on the server with the restore steps of [Migrations](../migrations.md#put-a-copy-back).

The repository names neither machine. In the steps below, `{server}` is the server's host name and SSH alias, `{home}` the home server's, and `{user}` your account on the home server.

## What is copied, when and where

- **What:** `~/app/data/rsipe.db` on the server, and the recipe photos in `~/app/data/photos`: together all the data RSipe has, except the offers folder, which is left out on purpose ([Offers](offers.md#data)). The photos are not in the database, so they have their own fetch: [The photos](#the-photos).
- **How:** with the [copy step](../migrations.md#a-copy-before-each-migration) that the deploy also uses: `VACUUM INTO` a temporary file, `PRAGMA quick_check`, then a rename. It reads one consistent state while the app keeps working, and only reads the live database.
- **When:** cron on the home server runs the pull script every hour. From the script's start hour (`FIRST_HOUR`), when today's copy is missing, it fetches one, and then, once a day, the [photos](#the-photos). So a night when the home server or the server was off is caught up later that day, and the copy goes back to its usual hour by itself.
- **Where:** `/var/lib/rsipe-backup/copies/rsipe-{yyyy-MM-dd}.db` on the home server, owned by the user `rsipe-backup`, mode 600, in a folder with mode 700. The date is the home server's own, in local time.
- **How long:** after each good copy, the pull script deletes the copies from 30 days ago or before, so 30 stay. It never deletes today's. The 30 days also bound how long the name and address of a deleted account stay in a copy.

The server holds no key to the home server: the home server fetches. So a break-in on the server can't reach, change or delete the copies.

## How a copy is fetched

```mermaid
sequenceDiagram
    participant Cron as cron on the home server
    participant Pull as rsipe-com-backup-pull
    participant Send as rsipe-com-backup-send on the server
    participant Copy as rsipe-com-db-copy
    participant Kuma as Uptime Kuma on the home server
    participant Phone as ntfy on the phone

    Cron->>Pull: Every hour, as rsipe-backup
    alt From the start hour, and no copy for today yet
        Pull->>Send: ssh to the server: send, with the backup key
        Send->>Copy: rsipe.db into a private temporary folder
        Copy-->>Send: The checked copy
        Send-->>Pull: The copy on its output, then the folder is removed
        Pull->>Pull: quick_check gives ok, and the migration history has rows
        Pull->>Pull: Save as rsipe-{date}.db, delete the copies of 30 days ago or before
    end
    opt From the start hour, and no photos for today yet
        Pull->>Send: ssh to the server: photos, with the backup key
        Send-->>Pull: A tar archive of the photo files
        Pull->>Pull: Check the archive, merge it into copies/photos, write the stamp for today
    end
    opt Today's copy and photos are there, or before the start hour yesterday's
        Pull->>Kuma: GET the push URL
    end
    Kuma->>Phone: No push for 3 hours gives "down", the next push "up"
```

1. **The backup key.** The home server's user `rsipe-backup` has an SSH key that the server's user `rsipe` accepts only as `restrict,command="/usr/local/bin/rsipe-com-backup-send"`. It can't open a shell, forward a port or run anything else. The send script accepts no command, `send` or `photos`, and refuses everything else.
2. **The send script** (`deploy/rsipe-com-backup-send.sh`) makes the copy with the copy step in a folder from `mktemp -d`, writes it to its output, and removes the folder when it ends, also when the connection drops. When the database, `sqlite3` or the copy step is missing, or the copy or its check fails, it exits with 1 and a message that says how to fix it, and writes nothing to its output.
3. **The pull script** (`deploy/rsipe-com-backup-pull.sh`) checks its tools and settings on every run, then takes a lock, so two runs never overlap. It reads the server's SSH login from `~/server-login`, and refuses anything but one `user@host`. It fetches into `copies/.incoming.db` with `BatchMode` and `StrictHostKeyChecking`, so it never waits for a prompt or trusts a changed host key. A fetch stops at 1 GiB (`MAX_COPY_KIB`, a file size limit on the `ssh` it runs), so a server that sends without end can't fill the home server's disk. It keeps the file only when `PRAGMA quick_check` gives `ok` and `__EFMigrationsHistory` has at least one row; only then does it rename it and delete old copies. It reads the file with `sqlite3 -safe` and `trusted_schema=OFF`, as the copy step reads the live database, because the file comes from another machine. A failed fetch or check keeps no file and deletes nothing, and the next hourly run tries again.
4. **The log** goes to syslog with the tag `rsipe-backup` (`/var/log/syslog` on the home server, rotated with it; `grep 'rsipe-backup:'` finds its lines, without cron's own `(rsipe-backup) CMD` lines). A run that has nothing to do writes nothing. A line looks like `rsipe-com-backup-pull: saved rsipe-2026-12-09.db: 114688 bytes, 2 migrations`.

## The photos

The recipe photos are plain files in `~/app/data/photos` on the server ([Photos](photos-server.md#storage-and-the-sweep)). The same hourly run fetches them once a day, after the database copy, with the same key:

1. **The send script's `photos` command** writes a tar archive of the `*.jpg` files in the photo folder to its output, and nothing else: not the `.orphan` markers, not temporary files. A photo file is moved into the folder whole, so a `.jpg` is never half written. With no photos it writes an empty archive (GNU tar refuses to make one, so the script writes its 10,240 bytes itself). It only reads.
2. **The pull script** (`fetch_photos`) fetches the archive into `copies/.incoming-photos.tar` with the same ssh options as the database fetch, without compression (JPEGs don't compress). The fetch stops at 2 GiB (`MAX_PHOTOS_KIB`). It keeps nothing of an archive that is not a tar archive, holds an entry that is not a plain file (a link could make tar write outside the folder), holds a file whose name is not `{name}.jpg` or `{name}-small.jpg`, or holds a folder. Then it merges the files into `~/copies/photos`.
3. **The merge** keeps a photo that is already there as it is, because a photo's name is random and its content never changes. Every photo in the archive, new or already there, gets the time of the fetch as its modification time, so the time says when the server last had the file (and a photo that is old on the server is not deleted at once). A photo that has not been seen on the server for more than 30 days is deleted, unless the archive held no photo at all while `~/copies/photos` has some: a lost photo folder on the server must not wipe the copy, so the run logs a warning and deletes nothing. The warning also shows when every photo was removed on purpose (and its files are gone from the server): it is not data loss then, and it stops when a new photo arrives. The server keeps a replaced photo for 30 days before its sweep deletes it, so `~/copies/photos` holds every photo that a database copy of the last 30 days names, and some more.
4. **The stamp** `~/copies/.photos-{yyyy-MM-dd}` says today's photos are done. A failed photo fetch writes none, so the next hourly run tries again, without fetching the database copy again. Stamps older than 3 days are deleted.
5. **The alert** needs both: Kuma gets its push only when today's database copy and today's photos are there (or, before the start hour, yesterday's). A failed photo fetch stops the push, so the alert comes as for a failed database copy.

When the server still has an older send script without the `photos` command, the photo fetch fails with a message that says to install the new `rsipe-com-backup-send` there. Install the send script first, then the pull script: the new send script serves `send` (the database) as well as `photos`.

## The alert

An Uptime Kuma push monitor on the home server, `RSipe backups`, with a heartbeat interval of 3 hours and 0 retries, sends its "down" and "up" as ntfy pushes, through the same notification as Kuma's uptime check of rsipe.com. The pull script calls its push URL on every run while the copies are on time: when today's copy and today's photos are there, or before the start hour when yesterday's are. So when fetches fail from the first try of a day, the alert comes about 3 hours after the last push. The same goes for every other way copies stop: a broken key, a missing tool, a stopped cron.

The pull script calls Kuma every hour rather than once a day, because Kuma checks a push monitor for the first time one full interval after it starts (`server/model/monitor.js`, "Delay Push Type", Uptime Kuma 2.5.13), and the home server restarts every night. With a daily push and an interval over 24 hours, the check would never run.

The push names no data: Kuma's own URL with `status=up&msg=OK`. The URL goes to `curl` through its standard input, so other users on the home server can't read it in the process list.

When the home server itself is down, there are no copies and no alert either, because Kuma runs on the same machine.

## Settings

| Where | What |
|---|---|
| `/var/lib/rsipe-backup/server-login` on the home server | The server's SSH login on one line, as `user@host`. The pull script stops with a message when the file is missing or holds anything else |
| `/var/lib/rsipe-backup/kuma-push-url` on the home server | Kuma's push URL on one line, or `off` while Kuma has no monitor yet. The pull script stops with a message when the file is missing or holds anything else. Mode 600 |
| `/var/lib/rsipe-backup/.ssh/` on the home server | The backup key (`id_ed25519`) and the server's host key in `known_hosts` |
| `~/.ssh/authorized_keys` of `rsipe` on the server | The backup key's line, with `restrict,command=` |
| `/var/lib/rsipe-backup/copies/photos/` on the home server | The photo files, owner `rsipe-backup`, mode 700 for the folder and 600 for a file. `.photos-{date}` next to it marks a day whose photos were fetched |
| `/etc/cron.d/rsipe-backup` on the home server | `{minute} * * * * rsipe-backup /usr/local/bin/rsipe-com-backup-pull 2>&1 \| logger -t rsipe-backup` |

The scripts are installed by hand, as their first lines say: the send script and the copy step in `/usr/local/bin` on the server, the pull script in `/usr/local/bin` on the home server. A deploy changes neither. Create `server-login` before you install a pull script that reads it.

## Put a nightly copy back on the server

A nightly copy goes back with the same steps as a copy from before a migration. First bring it to `~/app/backups/` on the server; the name `nightly-…` keeps the deploy from counting it as one of its own copies.

**1. The home server, as `{user}`:** put the date of the copy after `d=`. The block copies it to the home folder, readable by `{user}`.

```bash
if [ "$(hostname)" = "{home}" ]; then
  d=YYYY-MM-DD; f=/var/lib/rsipe-backup/copies/rsipe-$d.db
  sudo test -f "$f" && sudo install -o "$USER" -g "$USER" -m 600 "$f" ~/rsipe-$d.db && ls -l ~/rsipe-$d.db || echo "STOP: no copy for $d"
else echo "STOP: not the home server"; fi; echo "--- end"
```

**2. PowerShell on the PC:** with the same date. It carries the file from the home server to the server and removes the carried files.

```powershell
$d = "YYYY-MM-DD"; scp "{home}:rsipe-$d.db" "$env:TEMP\rsipe-$d.db"; if ($?) { scp "$env:TEMP\rsipe-$d.db" "{server}:/root/rsipe-$d.db" }; Remove-Item "$env:TEMP\rsipe-$d.db" -ErrorAction SilentlyContinue; ssh {home} "rm -f rsipe-$d.db"; "--- end"
```

**3. The server, as root:** with the same date. It puts the copy in `~/app/backups/` as `nightly-rsipe-{date}.db`, owned by `rsipe`, and checks it.

```bash
if [ "$(hostname)" = "{server}" ]; then
  d=YYYY-MM-DD; h=$(getent passwd rsipe | cut -d: -f6); b="$h/app/backups"
  install -d -o rsipe -g rsipe -m 700 "$b" && install -o rsipe -g rsipe -m 600 "/root/rsipe-$d.db" "$b/nightly-rsipe-$d.db" && rm "/root/rsipe-$d.db" &&
  echo "check: $(sudo -u rsipe sqlite3 -safe -batch "$b/nightly-rsipe-$d.db" 'PRAGMA quick_check;')" && echo "copy: nightly-rsipe-$d.db"
else echo "STOP: not the server"; fi; echo "--- end"
```

**Expected:** `check: ok` and `copy: nightly-rsipe-{date}.db`. Then follow [Put a copy back](../migrations.md#put-a-copy-back) with that name. Once the site works on it, remove the file from `~/app/backups/` with `rm`: the deploy leaves `nightly-` files alone.

## Put the photos back on the server

A database copy that is put back names photos, and the server must have their files. They are there unless the photo folder was lost (a rebuilt server) or the copy is older than the server's own files. The steps are the same three as for a copy, with a tar archive of the whole `copies/photos` folder; files that the server has stay as they are.

**1. The home server, as `{user}`:** the block makes `~/photos.tar`, readable by `{user}`.

```bash
if [ "$(hostname)" = "{home}" ]; then
  sudo tar -C /var/lib/rsipe-backup/copies/photos -cf ~/photos.tar . && sudo chown "$USER:$USER" ~/photos.tar && ls -l ~/photos.tar || echo "STOP: no photo archive"
else echo "STOP: not the home server"; fi; echo "--- end"
```

**2. PowerShell on the PC:** it carries the archive from the home server to the server and removes the carried files.

```powershell
scp "{home}:photos.tar" "$env:TEMP\photos.tar"; if ($?) { scp "$env:TEMP\photos.tar" "{server}:/root/photos.tar" }; Remove-Item "$env:TEMP\photos.tar" -ErrorAction SilentlyContinue; ssh {home} "rm -f photos.tar"; "--- end"
```

**3. The server, as root:** it unpacks the archive into `~/app/data/photos/`, owned by `rsipe`, skips files that are there, and prints the number of photo files.

```bash
if [ "$(hostname)" = "{server}" ]; then
  h=$(getent passwd rsipe | cut -d: -f6); d="$h/app/data/photos"
  install -d -o rsipe -g rsipe -m 700 "$d" && tar -xf /root/photos.tar -C "$d" --skip-old-files --no-same-owner && chown -R rsipe:rsipe "$d" && find "$d" -type f -exec chmod 600 {} + && rm /root/photos.tar && echo "photos: $(find "$d" -name '*.jpg' | wc -l)"
else echo "STOP: not the server"; fi; echo "--- end"
```

**Expected:** `photos: {count}`, the number of `.jpg` files (two for each photo). The app serves them at once; it needs no restart.

## Tests

The backup tests are four files, one per group of cases: `test-backup-copy.sh` (the copy step), `test-backup-send.sh` (the send script), `test-backup-pull.sh` (the pull script) and `test-backup-photos.sh` (the photos, in both scripts). `lib-backup.sh` holds the fake machines they share and `lib-assert.sh` the checks. CI's build job runs every `deploy/tests/test-backup-*.sh` with the runner's own `sqlite3`, so a new case file needs no change in `ci.yml`. The tests run the send script and the copy step as they are installed on the server, against a database in WAL mode with two migrations, and the pull script against a fake home server. A fake `ssh` plays the connection by running the send script, a fake `curl` records the push, and a fake `date` sets the time. All tests stop before the pull script runs when the fake `ssh` or `curl` is not the one it would find. It covers: the copy has the live data and the live file doesn't change; other commands are refused; a missing database, `sqlite3` or copy step; the start hour; a catch-up later in the day; a refused key, a half copy, a database without migration history and a copy past the size limit (on a copy of the pull script with a 64 KiB limit), which keep no file and delete nothing; 30 days of copies; the push only while copies are on time, and again after a failed push; `off`; a bad push URL or server login; a missing tool; and the lock. It also checks that only `rsipe-com-db-copy.sh` holds `VACUUM INTO` in `deploy/`. For the photos it covers: the `photos` command sends the `.jpg` files and nothing else, an empty archive when there are none, and works without a database; the merge, the 30 days a missing photo is kept, the once-a-day stamp and the retry after a failed fetch; an old send script; archives with a wrong name, a folder, a link, a `..` path or no tar format, which keep nothing; the size limit; and the push waiting for the photos.

## Files

- [`deploy/rsipe-com-backup-send.sh`](../../deploy/rsipe-com-backup-send.sh), [`deploy/rsipe-com-db-copy.sh`](../../deploy/rsipe-com-db-copy.sh)
- [`deploy/rsipe-com-backup-pull.sh`](../../deploy/rsipe-com-backup-pull.sh)
- [`deploy/tests/test-backup-copy.sh`](../../deploy/tests/test-backup-copy.sh), [`test-backup-send.sh`](../../deploy/tests/test-backup-send.sh), [`test-backup-pull.sh`](../../deploy/tests/test-backup-pull.sh), [`test-backup-photos.sh`](../../deploy/tests/test-backup-photos.sh), [`lib-backup.sh`](../../deploy/tests/lib-backup.sh), [`lib-assert.sh`](../../deploy/tests/lib-assert.sh), [`.github/workflows/ci.yml`](../../.github/workflows/ci.yml)
