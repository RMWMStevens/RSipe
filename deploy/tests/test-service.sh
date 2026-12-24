#!/usr/bin/env bash
#
# Installs the units of deploy/ for a user it makes for this run, with the published release in
# out/: runs the migration's unit, starts the app's unit, and checks who can use the socket, the
# limits, and the restart after a crash. Then starts openobserve.service with a stand-in for the
# binary, and checks that it can listen on its ports under 1024 and another user can't. Needs Linux
# with systemd, sqlite3, python3, setfacl and sudo, as on the GitHub runner. It adds users and services to the
# machine, so it runs only in GitHub Actions, after the publish and the migration bundle:
#
#   bash deploy/tests/test-service.sh

set -euo pipefail

[[ "${GITHUB_ACTIONS:-}" == "true" ]] || {
    echo "test-service: runs only in GitHub Actions, because it adds users and services to this machine" >&2
    exit 1
}

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
deploy_dir="$(cd "${script_dir}/.." && pwd)"
release_dir="${deploy_dir}/../out"
[[ -x "${release_dir}/RSipe.App" && -x "${release_dir}/efbundle" ]] || {
    echo "test-service: ${release_dir} has no published release with efbundle: publish first, as ci.yml does" >&2
    exit 1
}
readonly SERVICE=rsipe-com
readonly MIGRATE_SERVICE=rsipe-com-migrate
readonly OO_SERVICE=openobserve
readonly UNITS=/etc/systemd/system
readonly SOCKET_DIR=/run/rsipe-com
readonly SOCKET="${SOCKET_DIR}/app.sock"
readonly APP_USER=rsipe-test
readonly APP=/home/${APP_USER}/app
readonly SETTINGS=/etc/rsipe-com
readonly OO_SETTINGS=/etc/openobserve

cleanup() {
    sudo systemctl stop "$SERVICE" "$OO_SERVICE" 2> /dev/null || true
    for unit in "$SERVICE" "$MIGRATE_SERVICE" "$OO_SERVICE"; do
        sudo rm -rf -- "${UNITS:?}/${unit}.service" "${UNITS:?}/${unit}.service.d"
    done
    sudo systemctl daemon-reload
    sudo rm -rf -- "$SETTINGS" "$OO_SETTINGS"
    # The stand-in and the data folder systemd made for it.
    sudo rm -rf -- /usr/local/bin/openobserve /var/lib/openobserve /var/lib/private/openobserve
    sudo gpasswd -d www-data "$APP_USER" > /dev/null 2>&1 || true
    sudo userdel -r "$APP_USER" > /dev/null 2>&1 || true
}
trap cleanup EXIT

passed=0
failed=0

# check <description> <got> <expected>
check() {
    if [[ "$2" == "$3" ]]; then
        echo "ok - $1"
        passed=$((passed + 1))
    else
        echo "not ok - $1: got '$2', expected '$3'"
        failed=$((failed + 1))
    fi
}

# install_unit <name>: the unit as the server has it. The server has .NET in the standard place,
# a runner may have it somewhere else.
install_unit() {
    sed "s/__USER__/${APP_USER}/g" "${deploy_dir}/$1.service" | sudo tee "${UNITS}/$1.service" > /dev/null
    if [[ -n "${DOTNET_ROOT:-}" ]]; then
        sudo mkdir -p "${UNITS}/$1.service.d"
        printf '[Service]\nEnvironment=DOTNET_ROOT=%s\n' "$DOTNET_ROOT" | sudo tee "${UNITS}/$1.service.d/dotnet.conf" > /dev/null
    fi
}

# start <unit>: starts it, and shows its journal when that fails.
start() {
    sudo systemctl start "$1" || {
        sudo journalctl -u "$1" -n 50 --no-pager
        exit 1
    }
}

# property <unit> <name>
property() {
    systemctl show "$1" -p "$2" --value
}

# The server as the site is set up, with Apache's user in the group of the app. An empty home
# folder: the runner's /etc/skel is large, and copying it takes long.
sudo useradd --no-create-home --home-dir "/home/${APP_USER}" "$APP_USER"
sudo install -d -o "$APP_USER" -g "$APP_USER" -m 750 "/home/${APP_USER}"
# The runner's /home has a default ACL: the new folders would inherit it, and then Linux ignores the
# umask of the units.
sudo setfacl -b -k "/home/${APP_USER}"
sudo usermod -aG "$APP_USER" www-data
sudo -u "$APP_USER" mkdir -m 700 "$APP" "${APP}/current" "${APP}/data" "${APP}/backups" "${APP}/staging"
for dir in current staging; do
    sudo cp -r "${release_dir}/." "${APP}/${dir}/"
done
sudo chown -R "${APP_USER}:${APP_USER}" "${APP}/current" "${APP}/staging"
# The mail settings the app needs to start in Production; nothing is sent. Production also fetches the
# offers at a start; this run must not call the source, so it switches that off.
sudo install -d -m 700 "$SETTINGS"
printf 'Mail__Host=smtp.example.com\nMail__User=rsipe@example.com\nMail__Password=not-a-real-password\nMail__From=rsipe@example.com\nOffers__FetchAtStart=false\n' \
    | sudo tee "${SETTINGS}/app.env" > /dev/null
install_unit "$MIGRATE_SERVICE"
install_unit "$SERVICE"
sudo systemctl daemon-reload

# The migration first: it makes the database, under the same limits.
start "$MIGRATE_SERVICE"
check "the migration unit made the database" \
    "$(sudo sqlite3 "${APP}/data/rsipe.db" "SELECT count(*) > 0 FROM __EFMigrationsHistory;")" 1
check "the migration unit keeps the group out of the database" "$(sudo stat -c %a "${APP}/data/rsipe.db")" 600
check "migration: at most 768 MB" "$(property "$MIGRATE_SERVICE" MemoryMax)" 805306368
check "migration: no swap" "$(property "$MIGRATE_SERVICE" MemorySwapMax)" 0
check "migration: at most 2 cores" "$(property "$MIGRATE_SERVICE" CPUQuotaPerSecUSec)" 2s
check "migration: at most 256 tasks" "$(property "$MIGRATE_SERVICE" TasksMax)" 256

start "$SERVICE"

# health_as <user>: the status of the health check through the socket, 000 when the user cannot connect.
health_as() {
    sudo -u "$1" curl -s -o /dev/null -w '%{http_code}' --max-time 5 --unix-socket "$SOCKET" \
        http://127.0.0.1/api/v1/health || true
}

check "the app's user can use the socket" "$(health_as "$APP_USER")" 200
check "Apache's user can use the socket" "$(health_as www-data)" 200
check "another user cannot use the socket" "$(health_as nobody)" 000
check "rights of the socket folder" "$(sudo stat -c '%a %U %G' "$SOCKET_DIR")" "750 ${APP_USER} ${APP_USER}"
check "rights of the socket" "$(sudo stat -c '%a %U %G' "$SOCKET")" "770 ${APP_USER} ${APP_USER}"
# A socket has no address: the app still takes https from the header Apache sends.
check "over the socket, the app takes https from X-Forwarded-Proto" \
    "$(sudo -u www-data curl -s -D - -o /dev/null --max-time 5 --unix-socket "$SOCKET" \
        -H 'X-Forwarded-Proto: https' http://127.0.0.1/api/v1/health | grep -ci '^Strict-Transport-Security:' || true)" 1

pid="$(property "$SERVICE" MainPID)"
check "the app listens on no port" "$(sudo ss -tlnp | grep -c "pid=${pid}," || true)" 0

check "at most 768 MB" "$(property "$SERVICE" MemoryMax)" 805306368
check "no swap" "$(property "$SERVICE" MemorySwapMax)" 0
check "at most 2 cores" "$(property "$SERVICE" CPUQuotaPerSecUSec)" 2s
check "at most 256 tasks" "$(property "$SERVICE" TasksMax)" 256
echo "memory in use: $(property "$SERVICE" MemoryCurrent) bytes, tasks: $(property "$SERVICE" TasksCurrent)"

# A crash: systemd starts the app again after RestartSec.
sudo kill -KILL "$pid"
new_pid=0
for _ in {1..150}; do
    new_pid="$(property "$SERVICE" MainPID)"
    [[ "$new_pid" != 0 && "$new_pid" != "$pid" && "$(property "$SERVICE" ActiveState)" == active ]] && break
    sleep 0.2
done
check "after a crash the app runs again" "$(property "$SERVICE" ActiveState)" active
check "it is a new process" "$([[ "$new_pid" != 0 && "$new_pid" != "$pid" ]] && echo yes || echo no)" yes
check "Apache's user can use the new socket" "$(health_as www-data)" 200

# OpenObserve: the real unit, with a stand-in that only listens on the two ports of the unit.
sudo install -d -m 700 "$OO_SETTINGS"
sudo touch "${OO_SETTINGS}/root.env"
sudo tee /usr/local/bin/openobserve > /dev/null << 'EOF'
#!/usr/bin/env python3
import os
import socket
import time

sockets = [socket.create_server((os.environ[name + "_ADDR"], int(os.environ[name + "_PORT"]))) for name in ("ZO_HTTP", "ZO_GRPC")]
time.sleep(600)
EOF
sudo chmod 755 /usr/local/bin/openobserve
sudo cp "${deploy_dir}/${OO_SERVICE}.service" "${UNITS}/${OO_SERVICE}.service"
sudo systemctl daemon-reload
start "$OO_SERVICE"

# listeners <port>: the listening sockets on 127.0.0.1:<port>.
listeners() {
    sudo ss -tlnH "sport = :$1" | grep -c '127\.0\.0\.1' || true
}

for _ in {1..50}; do
    [[ "$(listeners 590)" == 1 && "$(listeners 591)" == 1 ]] && break
    sleep 0.2
done
check "OpenObserve's unit can listen on 590" "$(listeners 590)" 1
check "OpenObserve's unit can listen on 591" "$(listeners 591)" 1
check "OpenObserve's unit runs without root" \
    "$([[ "$(ps -o uid= -p "$(property "$OO_SERVICE" MainPID)" | tr -d ' ')" != 0 ]] && echo yes || echo no)" yes
sudo systemctl stop "$OO_SERVICE"
# With the ports free, a user without the right cannot take them.
for port in 590 591; do
    check "another user cannot listen on ${port}" \
        "$(sudo -u nobody python3 -c "import socket; socket.create_server(('127.0.0.1', ${port}))" 2>&1 | grep -c PermissionError || true)" 1
done

if (( failed > 0 )); then
    sudo journalctl -u "$SERVICE" -u "$MIGRATE_SERVICE" -u "$OO_SERVICE" -n 80 --no-pager
fi
echo "test-service: ${passed} passed, ${failed} failed"
(( failed == 0 ))
