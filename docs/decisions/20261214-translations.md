# Decisions: recipe translations

Source: the features "Recipe translations" and "Seen nearby: UI and accessibility" (the design questions of 2026-12-14). How it works: [Translations](../features/translations.md).

## 1. Which service translates recipes?

**Decision:** Mistral Small 4 on the EU endpoint (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **Mistral Small 4 (chosen):** about $0.0008 a recipe (not measured), prepaid credit, no free tier. It takes the catalogue's ingredient words, so steps match the list.
- Azure Translator: free up to 2M characters a month, then $10 per 1M. It cannot take the catalogue's words, so a step may say "scallion" where the list says "spring onion".
- Compare both on 10 recipes first: needs both accounts and an hour of checking.

**Why:** matching words, and the account AI import needs too. **Undo:** medium: one project behind `ITranslator`.

## 2. When does a reader see the translation?

**Decision:** at once, translated in the background when the author publishes or edits (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **At once (chosen):** every recipe is translated, read or not. Nobody waits, and offline copies have it.
- A "Translate" button: fewer translations, but one more tap, and no translation offline before someone tapped.
- On first open: the first reader in the other language waits a few seconds.

**Why:** nobody waits and it works offline. **Undo:** cheap.

## 3. Who can correct a translation?

**Decision:** any member; it shows to everyone at once, credited "Translation improved by Sam", and the author can change it back (Roel, 2026-12-14, from the autopilot question). Built in a later pull request.

**Alternatives**
- **Any member, at once (chosen):** the same trust as the rest of the invite-only app.
- The author approves a reader's fix first: safer, but needs a review screen and a way to tell the author.
- Only the author corrects: the smallest build, but the plan said "or a reader".

**Why:** same trust as the rest of the app. **Undo:** medium.

## 4. What is translated?

**Decision:** all text members write in or for a recipe: the name, description, steps, headings, line notes, the author's variations, contributed variations and member-added ingredient names. Not the app's texts or the ingredient catalogue (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **All member-written text (chosen):** no recipe reads half in one language.
- The recipe's main texts only (his first pick, replaced): variations and ingredient names stay in the original language.

**Why:** a variation would switch the steps back to the original language. **Undo:** cheap per kind of text.

## 5. Where is recipe text marked with its language?

**Decision:** on the share page and in the app, one `lang` per recipe or name, when the text is in another language than the page's (WCAG 3.1.2). Roel chose this (2026-12-14, from the autopilot question).

**Alternatives**
- **Share page and app (chosen):** the app has the same gap (Show original, no translation yet, a variation in the other language).
- Only the share page: the app stays unmarked.
- Exact per text, from the server: the server would send each text's language (own design).

**Why:** a screen reader reads English text with Dutch sounds otherwise. A translated copy that keeps a few original texts is marked as translated until the next translation try. **Undo:** cheap: markup only.
