#!/usr/bin/env bash
#
# Runs Apache with deploy/rsipe-com-ssl.conf in a test website on port 8099, first with
# no app on port 5082, then with a fake app, and checks the fallback page, the proxy headers, and
# that a client other than Cloudflare or the machine itself gets 403.
# Needs Linux with apache2, python3 and sudo, as on the GitHub runner. It changes the machine's
# Apache setup and restarts Apache, so it runs only in GitHub Actions:
#
#   bash deploy/tests/test-apache.sh

set -euo pipefail

[[ "${GITHUB_ACTIONS:-}" == "true" ]] || {
    echo "test-apache: runs only in GitHub Actions, because it changes this machine's Apache setup" >&2
    exit 1
}

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
deploy_dir="$(cd "${script_dir}/.." && pwd)"
readonly SITE_ROOT=/var/www/rsipe-test
readonly BASE=http://127.0.0.1:8099
readonly FALLBACK_CSP="default-src 'none'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'"

work="$(mktemp -d)"
app_pid=""
# Also stops Apache, so the later steps of the CI job run without it.
cleanup() {
    if [[ -n "$app_pid" ]]; then kill "$app_pid" 2> /dev/null || true; fi
    sudo systemctl stop apache2 2> /dev/null || true
    rm -rf -- "$work"
}
trap cleanup EXIT

# The website as {admin-panel} makes it: a document root with the fallback page and an ACME file.
sudo mkdir -p "${SITE_ROOT}/.well-known/acme-challenge"
sudo install -m 0644 "${deploy_dir}/rsipe-fallback.html" "${SITE_ROOT}/rsipe-fallback.html"
echo rsipe-acme-test | sudo tee "${SITE_ROOT}/.well-known/acme-challenge/rsipe-test" > /dev/null
sudo tee /etc/apache2/sites-available/rsipe-test.conf > /dev/null << EOF
Listen 127.0.0.1:8099
<VirtualHost 127.0.0.1:8099>
    ServerName rsipe.com
    DocumentRoot ${SITE_ROOT}
    Include ${deploy_dir}/rsipe-com-ssl.conf
</VirtualHost>
EOF
sudo a2enmod -q proxy proxy_http headers
sudo a2ensite -q rsipe-test
sudo apache2ctl configtest
sudo systemctl restart apache2

passed=0
failed=0
status=""

# request <path>: GET with Host rsipe.com. Sets $status; the headers and body land in $work.
request() {
    status="$(curl -sS -o "${work}/body" -D "${work}/headers" -w '%{http_code}' -H 'Host: rsipe.com' "${BASE}$1")"
    sed -i 's/\r$//' "${work}/headers"
}

# request_from <source address> <path>: as request, but from another address. Linux answers every
# 127.x address on its loopback, and the directives let in only 127.0.0.1 of those.
request_from() {
    status="$(curl -sS -o "${work}/body" -D "${work}/headers" -w '%{http_code}' --interface "$1" -H 'Host: rsipe.com' "${BASE}$2")"
    sed -i 's/\r$//' "${work}/headers"
}

# check <description> <command...>
check() {
    local description="$1"
    shift
    if "$@"; then
        echo "ok - ${description}"
        passed=$((passed + 1))
    else
        echo "not ok - ${description}"
        sed 's/^/    | /' "${work}/headers" "${work}/body"
        failed=$((failed + 1))
    fi
}

equals() { [[ "$1" == "$2" ]] || { echo "    got: '$1', expected: '$2'" >&2; return 1; }; }
body_is_fallback() { cmp -s "${work}/body" "${deploy_dir}/rsipe-fallback.html"; }
body_equals() { equals "$(cat "${work}/body")" "$1"; }

# The same headers the app sets on its own pages, plus noindex and no caching.
has_fallback_headers() {
    local expected
    for expected in \
        "Content-Security-Policy: ${FALLBACK_CSP}" \
        "X-Content-Type-Options: nosniff" \
        "X-Frame-Options: DENY" \
        "Referrer-Policy: no-referrer" \
        "Cross-Origin-Opener-Policy: same-origin" \
        "Cross-Origin-Resource-Policy: same-origin" \
        "Strict-Transport-Security: max-age=31536000" \
        "X-Robots-Tag: noindex" \
        "Cache-Control: no-store"; do
        grep -qixF "$expected" "${work}/headers" || { echo "    missing header: ${expected}" >&2; return 1; }
    done
    grep -qi '^Permissions-Policy: accelerometer=()' "${work}/headers" || { echo "    missing header: Permissions-Policy" >&2; return 1; }
}

# 1. No app on port 5082: the app is stopped or restarting.
for path in / /app/ /app/start-times /api/v1/health; do
    request "$path"
    check "no app: ${path} gives 503" equals "$status" 503
    check "no app: ${path} shows the fallback page" body_is_fallback
    check "no app: ${path} has the fallback headers" has_fallback_headers
done

request /rsipe-fallback.html
check "the fallback page on its own gives 200" equals "$status" 200
check "the fallback page on its own has the fallback headers" has_fallback_headers

request /.well-known/acme-challenge/rsipe-test
check "an ACME file is served by Apache" equals "$status" 200
check "an ACME file has its own content" body_equals rsipe-acme-test

# 2. A fake app on port 5082: echoes the Host and X-Forwarded-Proto it gets, and answers 503
#    with JSON on the health path, as the app does when its database is down.
python3 - << 'EOF' &
import http.server

class Handler(http.server.BaseHTTPRequestHandler):
    def do_GET(self):
        if self.path == "/api/v1/health":
            status, body = 503, b'{"status":"unavailable"}'
        else:
            status = 200
            body = f"host={self.headers['Host']} proto={self.headers['X-Forwarded-Proto']}".encode()
        self.send_response(status)
        self.send_header("Content-Type", "text/plain")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def log_message(self, *args):
        pass

http.server.HTTPServer(("127.0.0.1", 5082), Handler).serve_forever()
EOF
app_pid=$!
for _ in {1..50}; do
    curl -s -o /dev/null http://127.0.0.1:5082/ && break
    sleep 0.1
done

request /echo
check "with the app: Apache passes Host and X-Forwarded-Proto" body_equals "host=rsipe.com proto=https"

request /api/v1/health
check "with the app: the app's own 503 passes through" equals "$status" 503
check "with the app: the app's own body passes through" body_equals '{"status":"unavailable"}'

# 3. With the app up, a client that is not Cloudflare or the machine itself gets 403 on every path,
#    with a plain text that names no server.
for path in / /app/ /api/v1/health /echo /rsipe-fallback.html /.well-known/acme-challenge/rsipe-test; do
    request_from 127.0.0.2 "$path"
    check "from another address: ${path} gives 403" equals "$status" 403
    check "from another address: ${path} gives a plain Forbidden" body_equals Forbidden
done

echo "${passed} passed, ${failed} failed"
(( failed == 0 ))
