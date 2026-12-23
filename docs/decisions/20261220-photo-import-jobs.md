# Photo import in the background

Source: the feature "Photo import in the background with Home cards, up to 3 photos", 2026-12-20, "Maintenance 2026-12-22" (record 12), "Bug list 2026-12-22" (record 13) and "Bug list 2026-12-23" (record 14). Only Roel's decisions are here.

## 1. How does a photo import wait for the AI read?

**Decision:** a background read with a poll (Roel, 2026-12-20, from the ask's question).

**Alternatives**
- **Background read and poll (chosen):** the upload answers at once, the read runs on the server, the app asks for its state.
- Text steps only: the page says what is happening, but the read still fails at 25 s.
- The same plus a longer Apache time-out: a hand step after each deploy, under Cloudflare's 100 s.
- Streaming through Apache: the answer arrives in pieces; more moving parts.

**Why:** a read takes 20 to 70 s and the page failed at 25 s; the background read works past 70 s with no hand step. **Undo:** medium, the job path and the table stay.

## 2. How many photos go in one import?

**Decision:** up to 3 photos of one recipe in one AI call, counted as one import (Roel, 2026-12-20, from the ask's question).

**Alternatives**
- **Up to 3 in one call (chosen):** the pages of one recipe are read together, so page 2 keeps the name and the ingredients of page 1.
- One call per photo plus a merge: more calls, and the merge can still lose the name.
- One photo only: page 2 alone read badly (it lost the name and invented ingredients).

**Why:** a recipe on two pages can only be read one page at a time today. **Undo:** cheap, client and reader.

## 3. Where does the member wait for the read?

**Decision:** after the upload the member goes to Home and sees the recipe as a card being processed, not tappable; when the read is done, a tappable Draft card (Roel, 2026-12-20, his wish).

**Alternatives:** no other options were weighed: Roel's wish. It replaces the page poll of the same day for photo import.

**Why:** the member sees the recipe being processed where their recipes are. **Undo:** medium, the Home cards.

**Extended by** [record 14](#14-does-a-pasted-text-also-wait-on-home) (2026-12-23): a pasted text waits on Home too, always.

## 4. What does the Import page say about several photos?

**Decision:** the page says clearly that one import is ONE recipe; several photos are allowed, all of the same recipe (Roel, 2026-12-20, his wish).

**Alternatives:** no other options were weighed: Roel's wish.

**Why:** the photos are pages of one recipe, not separate recipes. **Undo:** cheap, strings.

## 5. Where does the import job live?

**Decision:** in its own table `ImportJobs`, not as a new recipe state (Roel, 2026-12-20, his go on the 5-PR split).

**Alternatives**
- **Own table (chosen):** additive, and a job is not a recipe yet.
- A recipe row in a new state: needs a name, and touches visibility, lists and translation.

**Why:** the job holds a read that is not a recipe until the member saves it. **Undo:** medium, an additive table.

## 6. Where do the import cards show on Home?

**Decision:** the first cards of the recipe list (Roel, 2026-12-20, from the autopilot question).

**Alternatives**
- **First cards in the list (chosen):** under the Pinned row, above the recipes.
- Under the notices, above search and Pinned (recommended): further from the recipes.
- Between Pinned and the list: the same place, named as its own row.

**Why:** they are the member's own recipes in the making. **Undo:** cheap, the app only.

## 7. Can a read be stopped?

**Decision:** no stop; Done and Failed cards get Remove (Roel, 2026-12-20, from the autopilot question).

**Alternatives**
- **No stop, Remove after (chosen, recommended):** a reading card has no button.
- A Stop button on the reading card: stops the read, but the daily limit is already taken.

**Why:** stopping saves nothing on the daily limit. **Undo:** cheap.

## 8. How long does a finished job and its read stay?

**Decision:** a Done or Failed card, and its read text on the server, is deleted 30 days after the read (Roel, 2026-12-20, from the autopilot question).

**Alternatives**
- **30 days (chosen):** long enough to come back to it.
- 7 days (recommended): shorter storage of the read text.
- Until removed: the read text stays forever.

**Why:** the member may take a few days to check the draft. **Undo:** cheap, one setting.

## 9. Is a push sent when a photo import is ready?

**Decision:** yes, a push when the read is ready (Roel, 2026-12-20, from the autopilot question).

**Alternatives**
- **Yes, a push when ready (chosen):** the member hears it without opening the app.
- No, the Home card only (recommended): less noise.

**Why:** a read takes up to 70 s, long enough to leave the app. **Undo:** cheap, the push call.

## 10. Which devices get the push?

**Decision:** every device of the member with push on, reminder or invitations (Roel, 2026-12-20, from the autopilot question).

**Alternatives**
- **Every device with push on (chosen, recommended):** the phone and the tablet both.
- A new "Recipe ready" box in Settings: one more setting to explain.
- Devices with invitations on: misses a phone with only the reminder.

**Why:** the push only follows his own import. **Undo:** cheap.

## 11. Does a failed read also push?

**Decision:** yes, also when it fails, with "could not be read" (Roel, 2026-12-20, from the autopilot question).

**Alternatives**
- **Yes, also when it fails (chosen, recommended):** the member hears either way.
- Only when ready: a failed read stays silent until Home is opened.

**Why:** the user waits either way. **Undo:** cheap.

**Wording changed** (2026-12-21, [PR 165 (Retitle the failed photo import push)](https://github.com/RMWMStevens/RSipe/pull/165)): the push title is "Photo import failed" ("Foto-import mislukt"), because Chrome showed "Possible spam" in place of "Recipe could not be read". The decision to push also on a failed read stands. Since 2026-12-23 the title is "Import failed" ("Import mislukt"), for photo and text jobs alike ([record 14](#14-does-a-pasted-text-also-wait-on-home)).

## 12. What does the push say when "Pick the photos again" does not help?

**Decision:** design it first; it is on the open bugs (Roel, 2026-12-22, from the autopilot question). The push still always says "Pick the photos again.", also when the monthly AI allowance is used up or the key is refused.

**Alternatives**
- **Design it first (chosen):** new push wording needs a check on a phone, because Chrome once marked an earlier wording as spam.
- Fix it in the maintenance PR: one push body per group of reasons, not checked on a phone before the merge.

**Why:** a marked push reads worse than an unhelpful line. **Undo:** n/a: nothing built yet.

**Replaced by** [record 13](#13-what-does-the-push-of-a-failed-photo-import-say-under-its-title) (2026-12-22): every failed import says "Open RSipe to see why.".

## 13. What does the push of a failed photo import say under its title?

**Decision:** always "Open RSipe to see why." ("Open RSipe om te zien waarom.") (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **This one text (chosen, recommended):** true for every failure and the smallest change, but the reason shows only after the tap.
- An own text for the used-up monthly allowance only: that reason shows without a tap, a bit more code.
- Three texts by reason: the most detail, and the most to keep right.

**Why:** the card on Home gives the exact reason, and Chrome shows its spam warning in place of most texts that name one. **Undo:** cheap, the app's words.

**Replaces** [record 12](#12-what-does-the-push-say-when-pick-the-photos-again-does-not-help).

## 14. Does a pasted text also wait on Home?

**Decision:** yes, always Home: every pasted text becomes a card, exactly like photos (Roel, 2026-12-23, from the autopilot question).

**Alternatives**
- **Always to Home (chosen):** one way for both and less code, but a text that takes 3 seconds needs an extra tap and gives a push each time.
- Wait up to 10 seconds on the page, then Home (recommended): a short text opens at once, as before; two ways to keep right.
- Stay on the page, up to 2 minutes: no jump to Home, but a longer waiting screen, and the page keeps asking the server.

**Why:** the page gave up after 25 s and the simpler parser read the text; his reason for this option was not given. **Undo:** medium, the Import page and the text call. It extends [record 3](#3-where-does-the-member-wait-for-the-read) to text.

**Replaces** [record 4 of Photo import](20261215-photo-import.md#4-does-pasted-text-go-to-the-ai), in part.
