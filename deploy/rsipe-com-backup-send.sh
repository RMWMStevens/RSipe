#!/usr/bin/env bash
#
# Forced command for the backup key of rsipe.com: the home server's nightly fetch. Install it as a
# root-owned file next to the copy step, rsipe-com-db-copy:
#
#   install -o root -g root -m 0755 rsipe-com-backup-send.sh /usr/local/bin/rsipe-com-backup-send
#
# and add the backup key to ~/.ssh/authorized_keys of the domain user as:
#
#   restrict,command="/usr/local/bin/rsipe-com-backup-send" ssh-ed25519 AAAA... rsipe-com-backup
#
# The key can then do one thing: get a checked copy of the database. The script accepts no command
# or `send`, makes the copy with the copy step in a private temporary folder, and writes it to its
# output. It writes nothing to its output when anything fails, and only reads the live database.

set -euo pipefail
umask 077

readonly DATABASE="${HOME}/app/data/rsipe.db"
DB_COPY="$(dirname -- "${BASH_SOURCE[0]}")/rsipe-com-db-copy"
readonly DB_COPY

fail() {
    echo "rsipe-com-backup-send: $*" >&2
    exit 1
}

# 1. Accept only no command or "send".
case "${SSH_ORIGINAL_COMMAND:-}" in
    "" | send) ;;
    *) fail "only 'send' is allowed" ;;
esac
[[ -f "$DATABASE" ]] || fail "there is no database at ${DATABASE}, so there is nothing to send"
[[ -x "$DB_COPY" ]] || fail "the copy step ${DB_COPY} is missing: install deploy/rsipe-com-db-copy.sh there"

# 2. Copy into a folder only this user can read. A dropped connection ends the script with a
#    signal; the traps then remove the folder too.
folder="$(mktemp -d)"
trap 'rm -rf -- "$folder"' EXIT
trap 'exit 1' HUP INT TERM PIPE

"$DB_COPY" "$DATABASE" "${folder}/rsipe.db" || fail "no copy was sent"

# 3. Send it.
cat -- "${folder}/rsipe.db"
