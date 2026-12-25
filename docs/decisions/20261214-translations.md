# Decisions: recipe translations

Source: the features "Recipe translations" and "Seen nearby: UI and accessibility" (the design questions of 2026-12-14), "Maintenance 2026-12-22" (records 13 and 14), "Accessibility fixes" (record 15), "Translation corrections by members" (records 16 to 20) and "Bug list 2026-12-25" (records 21 to 23). How it works: [Translations](../features/translations.md).

## 1. Which service translates recipes?

**Decision:** Mistral Small 4 on the EU endpoint (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **Mistral Small 4 (chosen):** about $0.0008 a recipe (not measured), prepaid credit, no free tier. It takes the catalogue's ingredient words, so steps match the list.
- Azure Translator: free up to 2M characters a month, then $10 per 1M. It cannot take the catalogue's words, so a step may say "scallion" where the list says "spring onion".
- Compare both on 10 recipes first: needs both accounts and an hour of checking.

**Why:** matching words, and the account AI import needs too. **Undo:** medium: one project behind `ITranslator`.

**Replaced by** [record 6](#6-which-provider-and-model-translate-recipes-now) (2026-12-20): Mistral 5 Flash, not Small 4.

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

## 6. Which provider and model translate recipes now?

**Decision:** Mistral 5 Flash (`mistral-5-flash`), EU endpoint, Roel's Pro plan key, for translations and photo import (Roel, 2026-12-20, after the Flash test). Only it is built, with no switch.

**Alternatives**
- **Mistral 5 Flash (chosen):** on 10 test recipes, 0.9 errors per recipe and no major error. Haiku 5.5: 2.3 (0.7 major). Small 4: 3.8 (1.3 major). A preview model.
- Claude Haiku 5.5, Claude's own API (no EU option): the fallback, not built.
- Both behind a setting: about double the provider code.
- Mistral Small 4 ([record 1](#1-which-service-translates-recipes)): worse in the test.

**Why:** best test result, one provider for both tasks. **Undo:** cheap: `Mistral:Model` is a setting; another provider is one small project behind `ITranslator`.

**Replaces** [record 1](#1-which-service-translates-recipes) and [record 5 of Import and units](20261208-import-and-units.md#5-how-does-photo-import-read-the-picture).

## 7. May Flash see real recipes while it is a preview model?

**Decision:** yes, for now (Roel, 2026-12-20). Mistral's terms (section 4.3, 2026-09-25) say the training opt-out and zero data retention do not apply to preview models. Only Roel and his partner use the app. Check again before real users join.

**Alternatives**
- **Yes while only the two of them use it (chosen):** he expects Flash to leave preview before there are real users.
- Wait for general availability: no translations until then.

**Why:** nobody else's text is sent yet. **Undo:** cheap: remove the key, and the app shows the originals.

## 8. How is the Mistral work split?

**Decision:** two pull requests (Roel, 2026-12-20): translations and the shared Mistral project first, photo import and messy text after.

**Alternatives**
- **Two pull requests (chosen):** translations go live without waiting for the photo answer key.
- One pull request.

**Why:** the first one is small and turns translations on. **Undo:** n/a: the order only.

## 9. What does a translation do with a unit word in a step?

**Decision:** translate the word and keep the number and measure: tbsp = el, tsp = tl, cup = kop, and back; 2 inch stays 2 inch (Roel, 2026-12-21, from the autopilot question).

**Alternatives**
- **Translate the word, keep the measure (chosen):** the same words as the ingredient list, and the number check stays exact.
- Keep the unit as written: today's prompt does that, and a Dutch reader sees "tbsp" mixed in.
- Convert to metric (1 cup = 250 ml): both models got conversions wrong in the test.

**Why:** one word per measure in both languages, so a program check can compare them exactly. **Undo:** cheap: a prompt line and a check rule.

**Replaced by** [record 13](#13-how-do-pound-pond-ons-oz-and-lb-translate) (2026-12-22), in part: a Dutch pond and ons become grams.

## 10. Which direction gets the word-list check?

**Decision:** both directions, English to Dutch and Dutch to English, with the English list decided from the kit test first (Roel, 2026-12-21, from the autopilot question).

**Alternatives**
- **Both, the English list tested first (chosen):** the Dutch-to-English test showed 1.5% false flags per text with an allow list, precise enough.
- Dutch list only: English later, unmeasured.
- Both now, unmeasured: the English check might flag too much.

**Why:** only English to Dutch was measured at first; the test settled the English side. **Undo:** cheap: one direction's rules.

## 11. Does a word that is also in the source pass the check?

**Decision:** no: a source word is flagged too, with a short allow list in the code for loanwords cooks use as they are (Roel, 2026-12-21, from the autopilot question).

**Alternatives**
- **Source words flagged, with an allow list (chosen):** catches English left in, such as "hot sauce"; 17 of 18 hard recipes need a fix call against 10 of 18 when source words pass.
- Source words pass: fewer fix calls, but misses English left in.

**Why:** the visible defect is a word left in the wrong language. **Undo:** cheap: one rule.

## 12. What happens to a text still flagged after the fix call?

**Decision:** store the version with fewer flags; readers see it with "Machine translated · Show original" as today; the log counts it without words; no new call until the text changes (Roel, 2026-12-21, from the autopilot question).

**Alternatives**
- **Store the better version, no new call (chosen):** no repeat cost, and the reader already has a way to the original.
- Show the original and try again hourly: a call an hour, forever.
- Store it and mark it for a later corrections screen: a new column.

**Why:** no repeat cost and no new screen. **Undo:** cheap.

## 13. How do pound, pond, ons, oz and lb translate?

**Decision:** fix it in the maintenance PR: Dutch pond and ons become grams in English (500 g and 100 g); English pound, lb and oz stay lb and oz in Dutch, with no flag (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Fix it in this PR (chosen):** pond and ons are exact in grams, and a Dutch cook reads lb and oz.
- Design it first: decide the unit words later; until then a correct "1 pound" stays flagged and "2 ons" passes as English.

**Why:** the check had no correct outcome for these words and preferred the untranslated one. **Undo:** cheap: a prompt line and a check rule.

**Replaces** [record 9](#9-what-does-a-translation-do-with-a-unit-word-in-a-step), in part.

## 14. Does the check read "1,000" as one thousand?

**Decision:** keep the fix: 1,000 and 1.000 are one thousand (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Keep the fix (chosen):** a correct "1000 g" is no longer flagged, and Dutch "1,250 l" is read as 1250. Thousands are common in recipes, three decimals are rare.
- Take it out: 1,000 is read as 1.0 again, as the measuring kit the check was copied from does.

**Why:** the check flagged correct translations. **Undo:** cheap: one rule.

## 15. Do the amounts and the app's own words in a recipe in the other language get the app's language?

**Decision:** yes (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Three language marks in one file (chosen, recommended):** the amounts and hidden words in a step carry the app's `lang`.
- Leave it: the effect is a few words per step.

**Why:** the screen reader's voice then fits the words. **Undo:** easy: markup only.

**Replaced by** [record 21](#21-do-the-units-go-back-to-the-original-language-too) (2026-12-25), in part: the amounts in a step follow the step's text. The hidden words keep the app's language.

## 16. How does a member correct a translation?

**Decision:** one page with all texts, the original above each field, one Save (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **One page, one Save (chosen):** the recipe page stays clean and it works like the editor.
- A pencil per text with a small panel: quicker for one word, but a button on every line and a save per text.

**Why:** the recipe page stays clean, and the page works like the editor. **Undo:** medium: the page is replaced; the data stays.

## 17. Who can change a corrected text again?

**Decision:** any member; the machine's text is kept and anyone can put it back (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Any member (chosen):** one rule for every text.
- Only the corrector, the author and the admin: safer for the corrector's work, but some fields are then closed to some members.

**Why:** one rule for every text. **Undo:** cheap: one check on the server.

## 18. How does the author find a correction?

**Decision:** a row "Translation" in the author's More menu, no alert (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **A menu row, no alert (chosen):** an author who reads in the recipe's own language never sees the translation, so the row is their way in.
- Also a line on the recipe page while a correction is there: noticed, but one more line.
- No way in: nobody finds it.

**Why:** an author who reads in the recipe's own language never sees the translation. **Undo:** cheap.

## 19. What does the shared page say about a correction?

**Decision:** "Improved by a member", no name (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **No name (chosen):** no member's name goes outside the app without their choice.
- The name, as in the app: credit, but public on a link someone else shared.
- Only "Machine translated": nothing says a person improved it.

**Why:** no member's name goes outside the app without their choice. **Undo:** cheap: one text.

## 20. Can members correct a machine-made ingredient name there?

**Decision:** no, the admin does (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **No (chosen):** a name is shared by all recipes; the admin's Ingredients page corrects it.
- Yes: fixed at once, but it changes every recipe with that ingredient and needs rules for names that exist or are checked.

**Why:** a name is shared by all recipes. **Undo:** cheap to add later.

## 21. Do the units go back to the original language too?

**Decision:** yes, names and units (Roel, 2026-12-25, from the autopilot question).

**Alternatives**
- **Names and units (chosen, recommended):** "2 el olijfolie", also in brackets in the steps, and 1,5 with a comma.
- Names only: slightly less work, but a line then mixes two languages.

**Why:** nothing in a line stays half translated. **Undo:** easy, display only.

**Replaces** [record 15](#15-do-the-amounts-and-the-apps-own-words-in-a-recipe-in-the-other-language-get-the-apps-language), in part.

## 22. In which language are the ingredients of a recipe that is not translated yet?

**Decision:** the language of the text on the screen (Roel, 2026-12-25, from the autopilot question).

**Alternatives**
- **The same as the text (chosen, recommended):** one rule everywhere, also for an older version in History. Until the translation is there, the reader sees the ingredients in the other language too.
- Always the app's language: only "Show original" changes the names. The ingredients can be read before the translation is ready, next to steps in the other language.

**Why:** a recipe never reads half in one language. **Undo:** easy, display only.

## 23. Which other lines that name an ingredient go back?

**Decision:** the list with its "instead of" marks and the line under the variation picker (Roel, 2026-12-25, from the autopilot question).

**Alternatives**
- **The list and its marks (chosen, recommended):** warnings and tips stay in the app's language.
- Every name on the page: the same word everywhere, but a warning may name something the reader does not know in that language.
- Only the list lines: the smallest change, with the marks still in the app's language.

**Why:** an allergy warning is always in the language the reader picked. **Undo:** easy, display only.
