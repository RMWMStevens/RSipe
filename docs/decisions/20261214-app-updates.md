# App updates

Source: the features "Apply app update automatically", 2026-12-14, "App update: show that the app is updating", 2026-12-19, and "Speed review: fewer round trips and faster queries", 2026-12-22. Only Roel's decisions are here.

## 1. Does a new version apply by itself?

**Decision:** yes: a waiting new version applies without a tap, as soon as possible and without interrupting the user (Roel, 2026-12-14, from a note line; alternatives from Roel, 2026-12-18).

**Alternatives**
- **Apply by itself (chosen):** the "New version, tap to update" button stays only as a fallback.
- **Tap to update only:** the old way: nothing changes without the user, but an open app stays on the old version until someone taps.
- **Apply on next start:** never reload a running app; the new version loads the next time the app opens. Safe, but the update arrives later.
- **Ask first:** a prompt asks whether to update now. Clear, but one more interruption.

**Why:** an open app stayed on the old version until a tap, and a plain reload did not change that. **Undo:** easy: `js/update.js` stops calling the apply; the banner and the tap stay.

## 2. When may a new version not apply by itself?

**Decision:** never while something could be lost or disturbed: an editor draft, cooking mode, a running timer, a write in flight, a form being typed in, a photo upload (Roel, 2026-12-14, from a note line; alternatives from Roel, 2026-12-18). A tap on the banner still applies at once.

**Alternatives**
- **Wait while busy (chosen):** the banner shows instead.
- **Only on the start screen:** apply only when the user is on the start screen. Simple, but an update waits longer.

**Why:** a reload loses what is only in memory. The check covers the pages that block pull-to-refresh, a stored step timer and calls that change data. **Undo:** easy: one function, `isSafeToReload`.

## 3. How long after a start may an update still reload the app?

**Decision:** 10 s, if nothing was touched (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **10 s (chosen, recommended):** a new version is about 2.9 MB (`br`), so 10 s fits most downloads, and a reload rarely hits someone reading.
- 5 s: fewer reloads under a reader, but misses slow downloads.
- 30 s: more updates apply, more risk of a reload under a reader.
- No limit, only the first input ends it.

**Why:** the soonest apply that stays unseen. **Undo:** easy: one constant.

## 4. What happens to a version that arrives after that window?

**Decision:** it applies when the app goes to the background and nothing is busy: an unseen reload on the same page, scrolled to the top (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **On going to the background (chosen, recommended):** the soonest without being seen.
- Only at the next clean start: can take days on a phone.
- A return after 30 min or more away opens a new early window.

**Why:** soonest without being seen. **Undo:** easy: one branch in `js/update.js`.

## 5. What shows when the app updates itself while it is open?

**Decision:** a bar before, "Updating…" on the start screen during, and "Updated" after, also for a tap on the banner (Roel, 2026-12-19, from the autopilot question).

**Alternatives**
- **Bar, start screen and after (chosen):** "Updating to the new version…" under the header, "Updating…" under the start animation, then "Updated to the new version" for 3 s.
- Bar, then start screen, nothing after (recommended by Claude).
- Only the start screen caption: smallest, but it shows for about half a second on a phone.
- The start screen covers the page at once, with no bar.

**Why:** the reload looked like a crash; this is clear before, during and after, also for a user who was away during a background update. **Undo:** easy: client only.

## 6. How long does the bar show before the reload?

**Decision:** 1 second (Roel, 2026-12-19, from the autopilot question).

**Alternatives**
- **1 second (chosen, recommended):** long enough to read four words.
- 2 seconds.
- Half a second.

**Why:** the user rarely starts something in between; if they do, the update waits as before. **Undo:** easy: one constant, `updatingNoticeMs`.

## 7. Does an update copy unchanged files from the old cache?

**Decision:** yes (Roel, 2026-12-22, from a note line).

**Alternatives**
- **Copy them (chosen):** fewer requests at each update; a copy is checked against its hash first.
- Download every file again: a simpler service worker.

**Why:** most files do not change between two versions. **Undo:** easy, one function in the service worker.
