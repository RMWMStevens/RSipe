# App updates

Source: the feature "Apply app update automatically", 2026-12-14. Only Roel's decisions are here.

## 1. Does a new version apply by itself?

**Decision:** yes: a waiting new version applies without a tap, as soon as possible and without interrupting the user (Roel, 2026-12-14, from a note line).

**Alternatives**
- **Apply by itself (chosen):** the "New version, tap to update" button stays only as a fallback.
- Not recorded, to fill in with Roel.

**Why:** an open app stayed on the old version until a tap, and a plain reload did not change that. **Undo:** easy: `js/update.js` stops calling the apply; the banner and the tap stay.

## 2. When may a new version not apply by itself?

**Decision:** never while something could be lost or disturbed: an editor draft, cooking mode, a running timer, a write in flight, a form being typed in, a photo upload (Roel, 2026-12-14, from a note line). A tap on the banner still applies at once.

**Alternatives**
- **Wait while busy (chosen):** the banner shows instead.
- Not recorded, to fill in with Roel.

**Why:** a reload loses what is only in memory. The check covers the pages that block pull-to-refresh, a stored step timer and calls that change data. **Undo:** easy: one function, `isSafeToReload`.

## 3. How long after a start may an update still reload the app?

**Decision:** 10 s, if nothing was touched (Roel, 2026-12-14 21:41, from the autopilot question).

**Alternatives**
- **10 s (chosen, recommended):** a new version is about 2.9 MB (`br`), so 10 s fits most downloads, and a reload rarely hits someone reading.
- 5 s: fewer reloads under a reader, but misses slow downloads.
- 30 s: more updates apply, more risk of a reload under a reader.
- No limit, only the first input ends it.

**Why:** the soonest apply that stays unseen. **Undo:** easy: one constant.

## 4. What happens to a version that arrives after that window?

**Decision:** it applies when the app goes to the background and nothing is busy: an unseen reload on the same page, scrolled to the top (Roel, 2026-12-14 21:41, from the autopilot question).

**Alternatives**
- **On going to the background (chosen, recommended):** the soonest without being seen.
- Only at the next clean start: can take days on a phone.
- A return after 30 min or more away opens a new early window.

**Why:** soonest without being seen. **Undo:** easy: one branch in `js/update.js`.
