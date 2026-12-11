# Database backups

Source: the design questions of the features "Backup before each migration" and "Nightly backups off the VPS", 2026-12-08 (from the autopilot question, options complete).

## 1. How does a restore of the pre-migration copy reach Roel?

**Decision:** commands in the docs. Roel, 2026-12-08.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Commands in the docs (chosen)** | A block of commands with a host name check, in the migrations page and the server plan, with undo steps. Proven once by a drill on rsipe.com after the merge, while the data does not matter. | No new root file or sudo rule on the server. A typo is possible. |
| Restore script | A root-owned restore script in the deploy folder, tested in CI on a fake server. | Fewer typos, but one more file to install and keep up to date on the server. |

**Why:** the restore is rare, so the simpler route wins and adds nothing to the server. Source: the backup-before-migration note, Decisions.

**Reversible?** Yes, cheaply: a script can be added later without changing the copies.

**Review:** open.

## 2. Where do the nightly copies of the database go, off the server?

**Decision:** the home server ({home-server}). Roel, 2026-12-08 11:48. The product plan already said this.

**Alternatives** (prices read on 2026-12-08)

| Option | What it is | Trade-off |
|---|---|---|
| **Home server {home-server} (chosen)** | €0. {home-server} fetches a checked copy over SSH each night; the server holds no key to it. An alert goes through the monitoring and phone push the logging feature sets up. | A power or internet cut at home stops the copies, and gives no alert while {home-server} itself is down. Roel does a few steps on {home-server}: a script, cron, a key. |
| Backblaze B2 | $0 up to 10 GB (under 1.5 GB is needed), no card, region Amsterdam. The server uploads an encrypted copy each night with a key that cannot delete; Object Lock keeps each copy 30 days. | A new account; the decryption key goes in Roel's password manager; the lock can never be turned off. Alert only when an upload fails. |
| Cloudflare R2 | $0 up to 10 GB in Roel's Cloudflare account, EU jurisdiction. A bucket lock keeps each copy 30 days. | Likely needs a card or PayPal even for the free tier (community reports; Cloudflare's docs do not say). No hard spending cap. |

Each option stops a broken-into server from deleting older copies.

**Why:** it costs nothing, it was already the plan, and the server holds no key to it. Source: the nightly-backups note, Decisions.

**Reversible?** Yes: the copies are plain files, so they can move to another place later.

**Review:** open.
