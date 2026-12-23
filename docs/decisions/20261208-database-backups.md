# Database backups

Source: the features "Backup before each migration" and "Nightly backups off the VPS" (2026-12-08) and "Security review fixes" (2026-12-22). Only Roel's decisions are here.

## 1. How does a restore of the pre-migration copy reach Roel?

**Decision:** commands in the docs (Roel, 2026-12-08).

**Alternatives**
- **Commands in the docs (chosen):** a command block with a host name check, in the migrations page and the server plan, with undo steps; proven by one drill on rsipe.com after the merge. No new root file or sudo rule; a typo is possible.
- Restore script: a root-owned script in the deploy folder, tested in CI on a fake server. Fewer typos, but one more file to keep up to date on the server.

**Why:** a restore is rare, so the simpler route wins. **Undo:** cheap; a script can be added later.

## 2. Where do the nightly copies of the database go, off the server?

**Decision:** the home server (Roel, 2026-12-08), as the product plan already said.

**Alternatives** (prices read 2026-12-08)
- **Home server (chosen):** €0. It fetches a checked copy over SSH each night; the server holds no key to it. A power or internet cut at home stops the copies, with no alert while it is down.
- Backblaze B2: $0 up to 10 GB (under 1.5 GB needed), no card, Amsterdam region. Encrypted nightly upload with a key that cannot delete; Object Lock keeps each copy 30 days. Alert only when an upload fails.
- Cloudflare R2: $0 up to 10 GB, EU jurisdiction, bucket lock keeps each copy 30 days. Likely needs a card or PayPal even for the free tier (community reports); no hard spending cap.

All three stop a broken-into server from deleting older copies.

**Why:** €0, already the plan, and the server holds no key to it. **Undo:** cheap; the copies are plain files.

## 3. Is the database treated as real data before go-live?

**Decision:** build as if the database already holds important data (additive migrations, backups, restore steps, no destructive shortcuts); the data in it now does not matter, and Roel empties the database before go-live and starts anew. With that wipe, the migrations may be replaced by one baseline migration of the stable state, as its own piece of work (Roel, 2026-12-08, from a note line; alternatives from Roel, 2026-12-18).

**Alternatives**
- **Treat it as real, wipe it at go-live (chosen).**
- **Keep the data at go-live:** no wipe, and today's recipes carry over, but no baseline migration, and the test rows stay.

**Why:** the work is right after go-live and the habit is there. **Undo:** none: a habit; skip the wipe at go-live to keep the data.

## 4. Are the nightly copies encrypted?

**Decision:** no, they stay plain (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Leave them plain (chosen):** the home server is in Roel's house, and a restore stays simple. Whoever gets root there, or its disk, can read names, email addresses, food rules and the push key.
- Encrypt the database copies: the web server encrypts each copy with a public key, and the private key stays off the home server. That server can no longer check that a copy opens, and losing the key makes every copy useless.

**Why:** a restore that always works counts for more. **Undo:** a change to both backup scripts, a key, and a new restore drill.
