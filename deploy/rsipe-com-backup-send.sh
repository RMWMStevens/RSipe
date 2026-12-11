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
# The key can then do two things, both read only. With no command or `send`, the script makes a checked
# copy of the database with the copy step in a private temporary folder, and writes it to its output.
# It writes nothing to its output when anything fails, and only reads the live database. With
# `photos`, it writes a tar archive of the photo files (~/app/data/photos/*.jpg) to its output; an
# empty photo folder gives an empty archive. Everything else is refused.

set -euo pipefail
umask 077

readonly DATABASE="${HOME}/app/data/rsipe.db"
readonly PHOTOS="${HOME}/app/data/photos"
DB_COPY="$(dirname -- "${BASH_SOURCE[0]}")/rsipe-com-db-copy"
readonly DB_COPY
# The size of the shortest valid tar archive: two zero blocks of 512 bytes, padded to a record of 20 blocks.
readonly EMPTY_TAR_BYTES=10240

fail() {
    echo "rsipe-com-backup-send: $*" >&2
    exit 1
}

# 1. Accept only no command, "send" or "photos".
mode=send
case "${SSH_ORIGINAL_COMMAND:-}" in
    "" | send) ;;
    photos) mode=photos ;;
    *) fail "only 'send' or 'photos' is allowed" ;;
esac

# 2. Work in a folder only this user can read. A dropped connection ends the script with a signal;
#    the traps then remove the folder too.
folder="$(mktemp -d)"
trap 'rm -rf -- "$folder"' EXIT
trap 'exit 1' HUP INT TERM PIPE

if [[ "$mode" == photos ]]; then
    # The photo files only, by name: a file is moved into the folder whole (see PhotoFiles), so a
    # *.jpg is never half written. GNU tar refuses an empty archive, so that case is written by hand.
    if [[ -d "$PHOTOS" ]]; then
        find "$PHOTOS" -maxdepth 1 -type f -name '*.jpg' -printf '%f\0' > "${folder}/names"
    else
        : > "${folder}/names"
    fi
    if [[ -s "${folder}/names" ]]; then
        tar -C "$PHOTOS" --null -T "${folder}/names" -cf - || fail "the photos could not be archived"
    else
        head -c "$EMPTY_TAR_BYTES" /dev/zero
    fi
    exit 0
fi

[[ -f "$DATABASE" ]] || fail "there is no database at ${DATABASE}, so there is nothing to send"
[[ -x "$DB_COPY" ]] || fail "the copy step ${DB_COPY} is missing: install deploy/rsipe-com-db-copy.sh there"

"$DB_COPY" "$DATABASE" "${folder}/rsipe.db" || fail "no copy was sent"

# 3. Send it.
cat -- "${folder}/rsipe.db"
