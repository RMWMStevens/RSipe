# Offline use

Source: the feature "Offline use: design and build", on 2026-12-20 and 2026-12-21, and "Maintenance 2026-12-22" (records 11 to 14) and "Maintenance pass 2026-12-22 evening" (record 17), from the autopilot's questions. Only Roel's decisions are here.

## 1. Does the app work offline also for adding recipes?

**Decision:** yes: the app works offline also for adding recipes, and the server features are disabled, with a reason shown (Roel, 2026-12-20, from the autopilot question).

**Alternatives**
- No other options were weighed: Roel's wish.

**Why:** Roel's wish of 2026-12-20 08:16. **Undo:** hard once drafts live on devices.

## 2. How does "Not connected" show?

**Decision:** a notice, then an icon next to the logo and the name in the top bar (WCAG 2.2 AA: a text alternative, not colour alone), instead of a banner that stays (Roel, 2026-12-20, from the autopilot question).

**Alternatives**
- No other options were weighed: Roel's wish.

**Why:** Roel's wish of 2026-12-20 08:19. **Undo:** easy.

**Replaces** [record 3 of Hosting](20261206-hosting.md#3-what-does-a-visitor-see-when-the-app-is-stopped-or-restarting) and [record 8 of Hosting](20261206-hosting.md#8-what-does-a-visitor-see-when-the-app-hangs-or-crashes), in part: the banner.

**Replaced by** [record 2 of Main navigation](20261222-main-navigation.md#2-what-is-at-the-top-with-the-bottom-bar) (2026-12-22), in part: the place of the icon with the bottom bar.

## 3. New recipes only offline, or edits of existing recipes too?

**Decision:** edits too: editing existing recipes offline is in the first version, and the design handles conflicts (Roel, 2026-12-21, from the design question).

**Alternatives**
- **Edits too (chosen):** the member's own recipes, drafts and published, can be edited offline from the device copy.
- New recipes only: simpler, but an offline edit would be impossible.

**Why:** Roel's pick of 2026-12-21 12:34. **Undo:** medium, the outbox stays.

## 4. Can a recipe be published offline?

**Decision:** no: publishing offline is drafts only. A recipe made offline stays a draft on the device and syncs as a draft; publishing needs a connection (Roel, 2026-12-21, from the design question).

**Alternatives**
- **Drafts only (chosen).**
- A publish queue: publish offline and send it later.

**Why:** Roel's pick of 2026-12-21 12:34. **Undo:** easy to add a queue later.

## 5. How is an offline edit of a published recipe kept and sent?

**Decision:** it waits on the device and is saved onto the published recipe by itself once online, like an online Save; a publish-rule refusal stays on the device with its reason (Roel, 2026-12-21, from the design question).

**Alternatives**
- **Send by itself (chosen):** the same path as an online save, no server change.
- Send after a tap ("Send 1 change").
- A hidden server-side draft version, published by hand online: a new server concept, the most work.
- Drafts only offline.

**Why:** Roel's pick of 2026-12-21 12:46. **Undo:** medium, a tap step can be added later.

## 6. What happens on a conflict (409: the recipe was saved from another device meanwhile)?

**Decision:** the app asks "Keep mine" or "Keep the other"; the device version stays until the member picks (Roel, 2026-12-21, from the design question).

**Alternatives**
- **Ask mine or the other (chosen):** simple, nothing lost silently.
- Save mine as a new draft "{name} (offline copy)".
- Merge per field: much more code.
- Last save wins: silent loss.

**Why:** Roel's pick of 2026-12-21 12:46; edits are author only, so a conflict needs the same member's second device. **Undo:** easy.

## 7. Is the editor device-first for every save, or only offline?

**Decision:** always on the device first, every save through the outbox; online, Save waits for the send, so it feels as today (Roel, 2026-12-21, from the design question).

**Alternatives**
- **Always device first (chosen):** one path, and typed text survives a reload online too.
- Only when offline: online as today, two paths, and a reload online still loses text.

**Why:** Roel's pick of 2026-12-21 12:46: one path to test. **Undo:** hard once built.

## 8. What happens to a dish photo picked offline?

**Decision:** it is kept on the device and uploaded once the recipe has its server id, with its own retry (Roel, 2026-12-21, from the design question).

**Alternatives**
- **Keep and upload later (chosen):** more work and storage.
- The photo field off offline, with a reason: the least work.

**Why:** Roel's pick of 2026-12-21 12:46. **Undo:** easy, turn the field off offline.

## 9. When does "Not connected" show again?

**Decision:** each time the connection drops; the notice closes by itself after a few seconds or with Close, and the icon stays (Roel, 2026-12-21, from the design question).

**Alternatives**
- **Each time it drops (chosen):** a new drop is news.
- Once per app start.
- Once per day.

**Why:** Roel's pick of 2026-12-21 12:46. **Undo:** easy.

## 10. How long does a call wait for an answer?

**Decision:** every call gives up after 30 seconds; a call with its own limit (the health check, the recipe lists, the Me call) keeps that limit (Roel, 2026-12-21, from the review question).

**Alternatives**
- **30 seconds on every call (chosen):** under Apache's own cut of 30 s, so the app gives up first and says why.
- The old default of 100 seconds: the wait runs far past Apache's cut, with no answer to show.
- 10 seconds, the health check's limit, on every call: could cut off a slow call that would have worked, not measured.

**Why:** a save that hung waited 100 s with nothing on screen. **Undo:** easy: one line in `ApiClient.cs`.

**Replaces** [record 13 of Search and filters](20261208-search-and-filters.md#13-how-should-a-recipe-list-call-that-gets-no-answer-end), in part: the other calls.

**Replaced by** [record 14](#14-does-sending-photos-get-a-time-limit) (2026-12-22), in part: photo sends have no limit.

## 11. Does one failed call mark the whole app "Not connected"?

**Decision:** no: a failed call starts the health check, and the app counts as offline only when that check fails too (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Check first (chosen):** when a network hangs, the notice can come up to 10 s later. The browser's offline event still marks at once.
- Design it first.

**Why:** one slow or refused call marked the whole app offline, even when the server answered. **Undo:** easy.

## 12. Do 502, 504 and Cloudflare's errors count as not connected, like 503?

**Decision:** yes: 502, 504 and Cloudflare's 520 to 527 and 530 count like 503 (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Yes (chosen):** the server or Cloudflare answers these when the app can't be reached. The health check of [record 11](#11-does-one-failed-call-mark-the-whole-app-not-connected) then decides.
- Leave it: only a network error, a time-out and 503 count.
- Design it first.

**Why:** Roel's pick: they mean the same as a 503. **Undo:** easy: `ApiStatus.IsDown`.

## 13. What happens to a server-only page's content when the connection drops?

**Decision:** it stays in the page, hidden, and shows again on return, and a page that failed loads then; the scanner still leaves the page, as it holds the camera (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Keep it hidden (chosen):** what was typed is there again.
- Design it first.

**Why:** a drop removed the page's content and what was typed. **Undo:** easy: `OfflineGate`.

## 14. Does sending photos get a time limit?

**Decision:** no: the recipe photo and the photo import are sent without a limit, the one exception to [record 10](#10-how-long-does-a-call-wait-for-an-answer) (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **No limit (chosen):** a slow upload on mobile is not cut off.
- A limit of 2 minutes.

**Why:** Roel's pick: a slow upload on mobile is not cut off. **Undo:** easy.

**Replaces** [record 10](#10-how-long-does-a-call-wait-for-an-answer), in part.

## 15. What happens to unsent work when a session ends by itself?

**Decision:** it stays on the device, shown to nobody, and is sent after the same member signs in again (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Keep it for them (chosen):** your own "Sign out" still warns and deletes, and another member's sign-in deletes it. On a lost phone it stays in the browser's storage.
- Delete it: nothing is left on a lost phone, but offline work can vanish without a warning.
- Keep it per member, also past another member's sign-in: the most work, and more recipes on a shared device.

**Why:** with offline edits and photos more work is at stake. **Undo:** easy.

## 16. Which version do pages show while an offline edit waits?

**Decision:** your edit, marked "Not sent yet": on the recipe page, in cooking mode and on the shopping list (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Your edit (chosen):** you cook what you typed; more code.
- The server's version with "Not sent yet": less code, but the save seems to have done nothing.

**Why:** Roel's pick. **Undo:** easy.

## 17. What does "Try again" show when the app is still offline?

**Decision:** the button looks disabled while it checks, then a line says "Still no connection." (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Busy button and a line (chosen, recommended):** a little more code; the Dutch line is "Nog geen verbinding.".
- Design it first: a tracker row, nothing changes now.
- Keep it as it is: no code, but the button looks broken for up to 10 seconds.

**Why:** a failed check showed nothing. **Undo:** easy.
