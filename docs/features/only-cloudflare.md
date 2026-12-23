# Only Cloudflare

rsipe.com is proxied by Cloudflare, so a visitor never connects to the server itself. The SSL website lets in only Cloudflare's IP ranges and the machine's own `127.0.0.1` and `::1`: any other client gets 403 with the plain text "Forbidden". So nobody can reach the app by calling the server's IP. Apache checks the address of the connection (`CONN_REMOTE_ADDR`), not the visitor's, so the rule keeps working now that Apache takes the visitor's address from `CF-Connecting-IP` ([login](login.md#go-live-steps) step 4).

The rest of the server side is in [Deployment](deployment.md).

- All Cloudflare customers share these ranges. The rule stops a call straight at the server, not a request sent through another Cloudflare account ([Cloudflare](https://developers.cloudflare.com/fundamentals/security/protect-your-origin-server/)).
- The http website only redirects to https and serves `/.well-known/acme-challenge/`, so certificate renewals don't change.
- `deploy/tests/test-apache.sh` checks that a request from `127.0.0.2` gets 403 on six paths, among them the ACME and fallback paths, with the app up.
- `.github/workflows/cloudflare-ips.yml` runs `deploy/tests/check-cloudflare-ips.sh` at 06:17 UTC on the 1st of each month, and by hand. It fails when the ranges in `deploy/rsipe-com-ssl.conf` differ from [Cloudflare's lists](https://www.cloudflare.com/ips/), and says which to add or remove. The same workflow also [looks for security advisories](deployment.md#around-the-app). Cloudflare adds a range to its lists before it uses it, but gives no lead time ([Cloudflare](https://developers.cloudflare.com/fundamentals/concepts/cloudflare-ip-addresses/)), so a new range can give 403 until the check fails and the file is installed again. The check does not read the server-wide `/etc/apache2/conf-available/cloudflare-remoteip.conf` (not in this repo), so each new range also goes there as a `RemoteIPTrustedProxy` line: without it, Apache keeps Cloudflare's address as the client address for visitors who come through the new range, and the per-client limits of the sign-in and the share links count them together.
- After a change to `deploy/rsipe-com-ssl.conf`, a PR updates the file, and after the merge it is installed on the server by hand, as root, from a copy of `deploy/`. A deploy doesn't install it. The block keeps the file that runs now and puts it back when `apache2ctl configtest` fails, because a broken file in `/etc/apache2/` stops Apache at its next start. Run it as root in the folder that holds the copy, with the server's host name in place of `{server}`:

  ```bash
  if [ "$(hostname)" = "{server}" ]; then
    cp -p /etc/apache2/rsipe-com-ssl.conf /root/rsipe-com-ssl.conf.before &&
    install -o root -g root -m 0644 rsipe-com-ssl.conf /etc/apache2/rsipe-com-ssl.conf &&
    if apache2ctl configtest; then systemctl reload apache2 && echo "installed and reloaded" || echo "FAILED: reload, the new file is in place"
    else install -o root -g root -m 0644 /root/rsipe-com-ssl.conf.before /etc/apache2/rsipe-com-ssl.conf && echo "FAILED: configtest, the old file is back" || echo "FAILED: configtest, and the old file could not be put back from /root/rsipe-com-ssl.conf.before"; fi
  else echo "STOP: not the server"; fi; echo "--- end"
  ```

  Expected: `Syntax OK` and `installed and reloaded`. Then through Cloudflare `/`, `/app/` and `/api/v1/health` give 200, and `curl --resolve rsipe.com:443:<server IP> https://rsipe.com/api/v1/health` gives 403 and `Forbidden`.

  The file also holds the fallback page's policy, with the hash of the page's style: when that changed, install the page after it ([Connection](connection.md#on-the-server)).
- Before the rsipe.com record at Cloudflare is set to "DNS only" (not proxied), remove the `<Location "/">` block, or every visitor gets 403, and take the range step out of `cloudflare-ips.yml`, which fails without that block. Don't disable the workflow: it also looks for security advisories.

## Files

- [`.github/workflows/cloudflare-ips.yml`](../../.github/workflows/cloudflare-ips.yml), [`deploy/tests/check-cloudflare-ips.sh`](../../deploy/tests/check-cloudflare-ips.sh), [`deploy/tests/test-check-cloudflare-ips.sh`](../../deploy/tests/test-check-cloudflare-ips.sh)
- [`deploy/rsipe-com-ssl.conf`](../../deploy/rsipe-com-ssl.conf), [`deploy/tests/test-apache.sh`](../../deploy/tests/test-apache.sh)
