#!/usr/bin/env bash
#
# Backup tests: only the copy step deploy/rsipe-com-db-copy.sh runs VACUUM INTO. The copy step's own
# cases are in test-deploy-copy.sh. The fake machines are in lib-backup.sh. Needs Linux with sqlite3
# and flock:
#
#   bash deploy/tests/test-backup-copy.sh

set -euo pipefail

# shellcheck source-path=SCRIPTDIR source=lib-backup.sh
source "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lib-backup.sh"

# --- One copy step (R1) ---

test_one_copy_step() {
    expect "only rsipe-com-db-copy.sh runs VACUUM INTO" equals \
        "$(grep -l 'VACUUM INTO' "$DEPLOY_DIR"/*.sh | xargs -n 1 basename | paste -sd ' ' -)" "rsipe-com-db-copy.sh"
}

run_test test_one_copy_step

finish
