# Database backups

Source: the features "Backup before each migration" and "Nightly backups off the VPS", 2026-12-08 (autopilot questions, options complete).

## 1. How does a restore of the pre-migration copy reach Roel?

**Decision:** commands in the docs (Roel, 2026-12-08).

**Alternatives**
- **Commands in the docs (chosen):** a command block with a host name check, in the migrations page and the server plan, with undo steps; proven by one drill on rsipe.com after the merge. No new root file or sudo rule; a typo is possible.
- Restore script: a root-owned script in the deploy folder, tested in CI on a fake server. Fewer typos, but one more file to keep up to date on the server.

**Why:** a restore is rare, so the simpler route wins. **Undo:** cheap; a script can be added later.

## 2. Where do the nightly copies of the database go, off the server?

**Decision:** the home server {home-server} (Roel, 2026-12-08). The product plan already said so.

**Alternatives** (prices read 2026-12-08)
- **Home server {home-server} (chosen):** €0. {home-server} fetches a checked copy over SSH each night; the server holds no key to it. Alerts reuse the monitoring and phone push of the logging feature. A power or internet cut at home stops the copies, with no alert while {home-server} itself is down. Roel does a few steps on {home-server}: a script, cron, a key.
- Backblaze B2: $0 up to 10 GB (under 1.5 GB needed), no card, Amsterdam region. The server uploads an encrypted copy each night with a key that cannot delete; Object Lock keeps each copy 30 days and can never be turned off. New account; the decryption key goes in the password manager. Alert only when an upload fails.
- Cloudflare R2: $0 up to 10 GB, EU jurisdiction, bucket lock keeps each copy 30 days. Likely needs a card or PayPal even for the free tier (community reports; Cloudflare's docs do not say); no hard spending cap.

All three stop a broken-into server from deleting older copies.

**Why:** €0, already the plan, and the server holds no key to it. **Undo:** cheap; the copies are plain files.
