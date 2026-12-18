# Spam and abuse

Source: the feature "Spam and abuse" (2026-12-15). Only Roel's decisions are here.

## 1. What does "Spam and abuse" cover?

**Decision:** a check on save only, without a report button (Roel, 2026-12-15, from a note line).

**Alternatives**
- **Check on save only (chosen):** no queue for anyone to read. Nobody can flag what slips through.
- Check and a report button: a member can flag a recipe, and someone has to handle it.

**Why:** only invited people use the app, and spam is better stopped on save than cleaned up after (Roel, 2026-12-18).

**Undo:** a report button is its own later piece of work.

## 2. What does the check on save look for?

**Decision:** links, email addresses, phone numbers and invisible characters, with a message that names the field (Roel, 2026-12-14, from a note line).

**Alternatives**
- **Plain rules (chosen):** exact, free and the same in both languages. They don't see insults.
- A list of swear words: brittle in two languages, easy to get around and blocks innocent words.

**Why:** without a link or contact detail, an ad or a phishing text has nowhere to send a reader.

**Undo:** cheap: the rules are one class.

## 3. What happens with invisible characters?

**Decision:** they are removed on save, with no message (Roel, 2026-12-15, from the autopilot question).

**Alternatives**
- **Remove on save (chosen):** the text is saved as it looks. The author does not learn they were there.
- Refuse with a message naming the field: the author would have to delete characters they cannot see.

**Why:** members cannot see them, and copied web text carries them.

**Undo:** cheap: one function.

## 4. Who checks for insults?

**Decision:** a paid AI check (Claude Haiku) in the translation sweep, later, as its own piece of work (Roel, 2026-12-15, from the autopilot question).

**Alternatives**
- **AI check later (chosen):** sees context in Dutch and English. Costs money per check.
- Nothing for now: the app is for an invited circle.
- A short swear-word list on save: easy to get around and blocks innocent words.

**Why:** a word list is easy to get around and blocks innocent words (Roel, 2026-12-18).

**Undo:** not built yet.

## 5. Do authors get food-safety hints?

**Decision:** an idea for after the Haiku translation, not part of this feature (Roel, 2026-12-15, from the autopilot question).

**Alternatives**
- **Idea for later (chosen):** this check does not wait for the AI service.
- Drop them: an AI agrees with food experts only 40 to 80% of the time.
- Build them now: this work would wait for the AI translation.

**Why:** an AI agrees with food experts only 40 to 80% of the time, the spam check should not wait for the AI service, and the hints are only nice to have (Roel, 2026-12-18).

**Undo:** not built yet.
