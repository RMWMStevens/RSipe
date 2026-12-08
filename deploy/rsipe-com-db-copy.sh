#!/usr/bin/env bash
#
# Makes a checked copy of a SQLite database while the app keeps running. Install it as a root-owned
# file next to the deploy script, which runs it before each migration, and the backup send script,
# which runs it for the nightly copy:
#
#   install -o root -g root -m 0755 rsipe-com-db-copy.sh /usr/local/bin/rsipe-com-db-copy
#
# Usage: rsipe-com-db-copy <database> <copy>
#
# Writes the copy with VACUUM INTO to a temporary name next to it, checks it with
# PRAGMA quick_check, then renames it. The copy never exists half written, and the temporary file
# is removed in every case. The database itself is only read. Runs only sqlite3, because the
# database comes from the sandboxed app: trusted_schema=OFF and -safe stop a function in its
# schema from running here.

set -euo pipefail
umask 077

fail() {
    echo "db-copy: $*" >&2
    exit 1
}

[[ $# -eq 2 ]] || fail "usage: rsipe-com-db-copy <database> <copy>"
database="$1"
copy="$2"
temporary="${copy}.tmp"

command -v sqlite3 > /dev/null || fail "sqlite3 is missing: install it with 'sudo apt install sqlite3'"
[[ -f "$database" ]] || fail "the database ${database} is missing"
[[ ! -e "$copy" ]] || fail "the copy ${copy} already exists"

trap 'rm -f -- "$temporary"' EXIT
rm -f -- "$temporary"

# VACUUM INTO takes a string: a quote in the path is doubled.
if ! sqlite3 -batch -bail "$database" \
    "PRAGMA trusted_schema=OFF; PRAGMA busy_timeout=10000; VACUUM INTO '${temporary//\'/\'\'}';" > /dev/null; then
    fail "the copy of ${database} to ${temporary} failed (see the error above). Check the free space with" \
        "'df -h $(dirname -- "$copy")'"
fi

check="$(sqlite3 -safe -batch "$temporary" "PRAGMA quick_check;" 2>&1 || true)"
[[ "$check" == "ok" ]] || fail "the copy did not pass PRAGMA quick_check: ${check%%$'\n'*}." \
    "${database} may be damaged: check it with sqlite3 -safe '${database}' 'PRAGMA quick_check;'"

mv -T -- "$temporary" "$copy"
