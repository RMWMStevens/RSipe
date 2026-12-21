# Recipe import and units

Source: the features "Recipe import", "Import changes", "Navigation: back button everywhere", "Import and British units", "Photo gaps as three dots, pasted text read by Flash first", "Import page: short title, photo picker, info icon, language pill" and "Seen nearby 2026-12-21", 2026-12-08 to 2026-12-21. Only Roel's decisions are here.

## 1. What happens to the plan row "Metric only, US units converted on import"?

**Decision:** close the row and move "convert US units" to whichever import is built first (Roel, 2026-12-08).

**Alternatives**
- **Close, move to import (chosen, recommended):** no code now; the conversion becomes a requirement of the first import.
- Convert while typing: the amount field reads "2 cups", "8 oz" or "1 lb" and stores ml or g; "350°F" in a step gets a button to "175°C". No plan row asks for it.
- Converter only, no caller: nothing uses it until an import exists.
- Wait for the first import: the row stays "Not started" and is handed over again later.

**Why:** recipes are already metric only and every import row in the plan is Should or Could, so a converter now has no caller. **Undo:** nothing was built.

## 2. What does a cup of a dry ingredient become?

**Decision:** grams where the catalogue knows the weight, else millilitres (Roel, 2026-12-08). No converter is built now; this moved to the first import ([record 3](#3-how-are-us-units-converted-on-import)).

**Alternatives**
- **Grams where known (chosen):** a catalogue column "grams per cup" for about 20 dry ingredients, checked by Roel like the allergens; others fall back to ml. More data to keep right.
- Millilitres (the recommended option): 1 cup = 240 ml, half a cup = 120 ml, for every ingredient. "240 ml flour" reads odd to a Dutch cook.
- Decide with the import: nothing settled now.

**Why:** Dutch recipes weigh flour and sugar, so grams are better for baking. **Undo:** cheap; one column and one import rule.

## 3. How are US units converted on import?

**Decision:** the first import converts them (Roel, 2026-12-08, [record 2](#2-what-does-a-cup-of-a-dry-ingredient-become)). Cups and fluid ounces become ml; ounces and pounds become grams; US tablespoons and teaspoons become the Dutch ones. A liquid cup is 235 ml; a stick of butter is 115 g (113 exactly). Temperatures change from °F to °C, rounded to the nearest 5 (350 °F becomes 175 °C). The allowed units stay metric: a save with a cup unit is refused.

**Alternatives**
- **The first import converts them (chosen).**
- No options were offered for the conversion itself. When to build it: [record 1](#1-what-happens-to-the-plan-row-metric-only-us-units-converted-on-import).

**Why:** a dry cup follows [record 2](#2-what-does-a-cup-of-a-dry-ingredient-become), which showed 240 ml for a cup; the build uses 235 ml (no reason given). **Undo:** cheap; one conversion function.

## 4. How is recipe import split into releases?

**Decision:** two releases (Roel, 2026-12-10). Release 1: Import screen, link import, text import with headings, line parser, US units and grams per cup, no AI. Release 2: the Mistral AI provider for photos and text the parser cannot split. Release 2 is [photo import and messy text](../features/photo-import.md), with [record 19](#19-what-must-photo-import-pass-before-it-ships) and [record 20](#20-does-text-without-headings-go-to-the-ai).

**Alternatives**
- **Two releases (chosen, recommended):** release 1 is useful alone and smaller to review.
- One release: one review, but large, and it waits on the Mistral account.
- Three releases (link, text, AI): the Import screen and line parser land in the first and get changed twice.

**Why:** 5 of 5 recipe sites that could be fetched carry structured data (Albert Heijn blocks every fetch), so link and text import work without AI. **Undo:** cheap.

## 5. How does photo import read the picture?

**Decision:** Mistral on the EU endpoint (Roel, 2026-12-10). Mistral Small 4, training off, zero data retention requested, EUR 10 of credits with auto recharge off, EUR 5 monthly limit on the key. If Small 4 is not on it, the build asks again.

**Alternatives**
- **Mistral, EU endpoint (chosen):** EU and EFTA only; 10% dearer.
- Mistral, global endpoint: 10% cheaper, no processing promise.
- No AI, Lens then paste: Google Lens "copy text", then text import. No cost, no photo leaves the phone, more taps, weaker on handwriting.

**Why:** Mistral has no free API tier and keeps inputs 30 days unless zero data retention is granted. A photo costs about $0.0005 (estimate). Shrunk in the browser, sent once, never stored or logged. **Undo:** cheap; the AI part can be removed alone.

**Replaced by** [record 6 of Recipe translations](20261214-translations.md#6-which-provider-and-model-translate-recipes-now) (2026-12-20): Mistral 5 Flash.

## 6. Does the app make imported steps the author's own words?

**Decision:** a notice, and the AI rewrites where it already runs (Roel, 2026-12-10).

**Alternatives**
- **Notice, AI rewrites (chosen, recommended):** for photos and messy text the AI rewrites the steps. Link and pasted text keep the text; editor page 3 shows "Imported steps: put them in your own words before you publish" (since 2026-12-11 the note is in the page 1 banner, [record 9](#9-what-happens-to-the-own-words-note-on-page-3)). Nothing is blocked.
- Block until edited: publishing waits until every imported step is changed. Safest on copyright, annoying for Roel's own notes.
- Notice only: weakest protection.

**Why:** the plan says imported text is rewritten (ingredients are free facts; step text and photos can be protected). **Undo:** cheap.

## 7. Under which name does the app fetch a recipe link?

**Decision:** its own honest name, "RSipe/1.0 (+https://rsipe.com)" (Roel, 2026-12-10).

**Alternatives**
- **Honest name (chosen, recommended):** a refusing site gets "This site doesn't allow it: copy the recipe text and paste it".- Claim to be Chrome: Jumbo and allrecipes work, but it goes around a bot check the site did not allow; Albert Heijn still fails.

**Why:** measured 2026-12-09 from Roel's PC: Jumbo and allrecipes refuse a fetch that says it is a server; Albert Heijn refuses both. **Undo:** cheap; one setting.

## 8. What form does the import summary take?

**Decision:** a banner that stays until it is closed (Roel, 2026-12-11, from the autopilot question).

**Alternatives**
- **Banner that stays (chosen, recommended):** a bar at the top of editor page 1, in the update banner's colours, with a close button. The count of lines to check stays in view and falls as lines are checked.
- Toast that fades after about 6 seconds: the count and the note that text was cut are lost.
- Banner on all three editor pages until closed: more room taken on pages that do not need it.

**Why:** the old summary had the same border as the fields under it, so it looked like a disabled field; a banner is clearly a message, and nothing is lost when the author looks away. **Undo:** cheap, the app only.

## 9. What happens to the "own words" note on page 3?

**Decision:** it moves into the banner (Roel, 2026-12-11, from the autopilot question).

**Alternatives**
- **Merge into the banner (chosen):** page 3's note goes; its sentence ends the banner on page 1.- Same banner style on page 3 as well (the recommended option): the note stays where the steps are.
- Leave it as it is: the same field-like box stays on page 3.

**Why:** one message about the import instead of two. **Undo:** cheap, the app only.

## 10. Where does Import go?

**Decision:** an outline "Import" button by the "New recipe" title, on new recipes only (Roel, 2026-12-11, from the autopilot question).

**Alternatives**
- **Button by the title (chosen, recommended):** it opens the existing import page, whose back link returns to New recipe.
- Link and Text tabs on page 1, in a folded section: no import page, but a longer first page.
- A choice screen first ("type it yourself" or "import"): one more tap for every new recipe.

**Why:** Import is another way to start a new recipe, so it belongs where a new recipe starts. **Undo:** cheap, the app only.

**Replaced by** [record 11](#11-where-does-import-go-now-that-the-title-sits-in-the-top-row) (2026-12-12): Import moves to its own line under the top row.

**Replaced by** [record 7 of Search and filters](20261208-search-and-filters.md#7-where-do-the-search-and-filter-buttons-go) (2026-12-12): the home page button reads "New", next to the search and filter buttons.

## 11. Where does Import go now that the title sits in the top row?

**Decision:** the small "Import" button on its own line under the top row, at the right (Roel, 2026-12-12, from the autopilot question).

**Alternatives**
- **Small button on its own line (chosen):** it takes one line under the top row.
- A wide "Import a recipe" button above the form (recommended): the clearest label, easy to tap; it takes one line too.
- A round icon at the end of the top row: saves the line, but an icon alone is harder to understand, and the row wraps on a 320 px phone in Dutch.

**Why:** Roel's choice; it keeps the short label and the button he knows. **Undo:** cheap, the app only.

**Replaces** [record 10](#10-where-does-import-go).

**Replaced by** [record 12](#12-where-does-import-go-on-new-recipe-now-that-the-page-count-leaves-the-top-row) (2026-12-12): Import sits at the end of the top row.

## 12. Where does Import go on New recipe, now that the page count leaves the top row?

**Decision:** at the end of the top row, where "Page 1 of 3" was (Roel, 2026-12-12, from a note line; the options come from the design).

**Alternatives**
- **At the end of the top row (chosen):** the same small outline button.
- On its own line under the top row (as built): it takes a line of its own.

**Why:** it saves a line and puts Import where the eye goes. **Undo:** cheap, the app only.

**Replaces** [record 11](#11-where-does-import-go-now-that-the-title-sits-in-the-top-row).

## 13. Which Dutch word goes on the Import button?

**Decision:** "Import." with the dot, to show it is a short form (Roel, 2026-12-12, from the autopilot question; the wording is his own).

**Alternatives**
- **"Import." (chosen, Roel's own):** short enough for "Nieuw recept" to stay on one line from 375 px (measured on the design mockup).
- "Import" (recommended): about the same width, no dot; "Nieuw recept" is on one line at 390 px and on two lines at 360 px.
- "Importeren" (as built): the full word, but the title wraps to two lines up to 390 px.
- A round icon button: the narrowest, but an icon alone is harder to understand.

**Why:** short enough for the title to stay on one line on most phones. **Undo:** cheap, the app only.

## 14. Does the ingredient reader use the catalogue's short names?

**Decision:** yes, the names that belong to exactly one ingredient; a catalogue name always wins (Roel, 2026-12-18, from the autopilot question).

**Alternatives**
- **Use them (chosen):** "2 cups flour" finds plain flour and becomes grams. The reader's own list keeps only what the catalogue lacks.
- Own list only (as built): about 20 US names; "2 cups flour" becomes a new ingredient in ml.
- Design it first: a row in Bugs and changes.

**Why:** one list to keep, and the units rule of [record 2](#2-what-does-a-cup-of-a-dry-ingredient-become) works for flour. **Undo:** cheap: a change in the reader; what an import matches changes.

## 15. What does the import do with a bare pint or quart?

**Decision:** keep the US value and mark the line to check, with the UK value (Roel, 2026-12-18, from the autopilot question).

**Alternatives**
- **US value, marked to check (chosen):** no silent wrong value, the same for a link and for pasted text.
- Guess UK from cues (en-GB tag, .uk site, UK words), no mark.
- Guess, and mark.
- Leave it as it was: pint and quart read as US, no mark.

**Why:** a region tag is rare and sometimes wrong (the Recipe tag had a region on 1 of 16 sites, and 2 sites showed a wrong en-US). **Undo:** cheap: the import only.

## 16. Where does the hint with the other value go?

**Decision:** under the "Check this line" mark (Roel, 2026-12-18, from the autopilot question).

**Alternatives**
- **Under the mark (chosen):** it goes when the mark goes.
- In the line's note: no editor change, but it is saved with the recipe unless the author deletes it.

**Why:** nothing stays in the recipe. **Undo:** cheap: the app only.

## 17. Which more units get the rule?

**Decision:** gallon and fl oz, as well as pint and quart (Roel, 2026-12-18, from the autopilot question).

**Alternatives**
- **Gallon too (chosen):** "1 gallon milk" stops becoming a new ingredient "gallon milk".
- **fl oz too (chosen):** UK 28.4 ml against US 29.6 ml; many US lines get a mark.
- Neither: only pint and quart.

**Why:** one rule for every unit where UK and US differ. **Undo:** cheap: the import only.

## 18. Where does the other-value hint show while the line is edited?

**Decision:** in the line's form, right under Amount and Unit, with no "Check this line" mark (Roel, 2026-12-19, from the autopilot question). The line keeps the mark and the hint until Save.

**Alternatives**
- **The hint only (chosen):** the form replaces the marked line, and the author is already checking it.
- The hint with the mark: the mark says nothing more there.
- Leave it: the hint goes while the form is open.

**Why:** the other value is what helps while the amount is fixed. Builds on [record 16](#16-where-does-the-hint-with-the-other-value-go). **Undo:** cheap: the app only.

## 19. What must photo import pass before it ships?

**Decision:** the PR stays a draft until a run against the real model passes (Roel, 2026-12-15, from a note line). The bar is the design's R18: at least 8 of 10 synthetic cards and 2 of 3 handwritten pages with every ingredient's amount, unit and name and the step count right. The 3 pages are Roel's own Dutch recipe pages (given 2026-12-20).

**Alternatives**
- **Test first, with Roel's real pages (chosen, recommended):** real handwriting is what no benchmark covers.
- Test first, with handwriting made by a font: too neat to tell anything.
- Ship and watch real imports: the first bad import would be a member's.

**Why:** the model's quality on Dutch handwriting can only be found by trying it. **Undo:** n/a, it is a test.

## 20. Does text without headings go to the AI?

**Decision:** yes, in the same PR as photo import (Roel, 2026-12-15, from a note line). Text with headings is still read in the browser and stays on the device.

**Alternatives**
- **Same PR (chosen, recommended):** same provider, limits and setting; one review.
- Photos only, messy text later: a smaller PR, but the same code is reviewed twice.

**Why:** the parser only guesses at text with no headings. **Undo:** cheap, the switch (`RecipeTextParser.HasHeadings`) can be removed.

**Replaced by** [record 22](#22-does-pasted-text-go-to-the-ai) (2026-12-20): all pasted text goes to the AI first.

## 21. What does the app do with a spot the AI could not read?

**Decision:** the reader writes `...` there (or `…`), a draft may keep the gap, and a recipe with one cannot be published; a gap never becomes a catalogue ingredient, so a new ingredient's name with one is refused on every save (Roel, 2026-12-20, from a note line and the autopilot questions).

**Alternatives**
- **Block at publishing, refuse the name at every save (chosen):** drafts are private and reach nobody; a line's name cannot be stored without a catalogue row.
- Block on every save: page 1's Next would stop for a gap on page 3.
- Keep a gap as a text-only line: a nullable ingredient and a text column, and every reader of a line needs a case for it.

**Why:** with the `...` rule, facts dropped without a word fell from 10 to 2 in 9 runs; a visible gap is better than a silent drop or a guessed word. **Undo:** cheap, remove the rule.

## 22. Does pasted text go to the AI?

**Decision:** yes, all of it, with or without headings (Roel, 2026-12-20, from a note line). When the AI is not available (paused, over the daily limit, busy, a failed read), the browser parser reads the text and the draft's banner says to check it well; with no key set up the parser reads it with no message. `NoRecipe` stays an error.

**Alternatives**
- **AI first, parser with a notice (chosen):** text import always works.
- Parser only with no key, an error otherwise: the member waits or types the recipe.
- The split by headings of [record 20](#20-does-text-without-headings-go-to-the-ai).

**Why:** Flash beat the parser on 6 of 8 samples and tied on 2, at 2 to 5 s and $0.0004 a read. **Undo:** cheap, one branch in the import page.

**Replaces** [record 20](#20-does-text-without-headings-go-to-the-ai).

## 23. Which language choice does the Import page get?

**Decision:** the same three-part switch as editor page 1, Dutch | Auto | English, under the title row and above the tabs, Auto the default; one switch and one Import button serve all three tabs (Roel, 2026-12-20, his note and the autopilot question; the position from his note line of 22:55).

**Alternatives**
- **The three-part switch at the top (chosen):** one look with the editor; the hint moves behind the tab's (i).
- The radio list with its hint, as [record 19 of Recipes](20261207-recipes.md#19-which-pages-get-the-language-switch) had: more text in plain sight, and three copies of the choice.
- The switch below the panels, above Import (the first mockup): not the editor's place.

**Why:** Roel asked for the editor's pill-like button and less text in plain sight. **Undo:** easy, one component.

**Replaces** [record 19 of Recipes](20261207-recipes.md#19-which-pages-get-the-language-switch).

## 24. What does the Import page look like?

**Decision:** the title is "Import" ("Importeren"), each tab keeps one short label with an (i) that opens its detail, and the browser's file input is replaced by a photo picker of its own (Roel, 2026-12-20, his note of 21:28).

**Alternatives**
- **Short title, (i) details, own picker (chosen):** the detail is one tap away where it applies.
- Today's page: a long title, three hint lines and the browser's "Browse…" input.

**Why:** "The text is also once again too long. I do not want as much info in plain sight, but a little (i) icon is fine." **Undo:** easy, client only.

## 25. How are the up to 3 photos added?

**Decision:** one at a time, each removable, shown as thumbnails in page order (Roel, 2026-12-20, from the autopilot question).

**Alternatives**
- **One at a time, remove each (chosen):** each shot is one page; the member sees the pages and their order.
- All at once, a new pick replaces them: fewer taps, but the camera then gives one page per import.

**Why:** the camera gives one photo per pick. **Undo:** easy, client.

## 26. Where does the "AI service (Mistral, in the EU)" line sit?

**Decision:** only behind the tab's (i), not in plain sight (Roel, 2026-12-20, from the autopilot question).

**Alternatives**
- **Only behind the (i) (chosen):** the notice is one tap away where it applies.
- Also a short line in plain sight: visible without a tap, but the page grows again.

**Why:** the page stays short. **Undo:** easy, strings.

## 27. When Mistral refuses the app's key, does the member see a notice?

**Decision:** no: a refused key counts as not set up, so pasted text opens as a draft the browser parser read, with no message; only the docs change (Roel, 2026-12-21, from the autopilot question).

**Alternatives**
- **No notice, correct the docs (chosen):** a refused key is a setup fault, like a missing key; the member gets the draft either way.
- A reason of its own, with the notice that the text went to the AI: the member knows it was sent, but the import interface and its tests change.

**Why:** only the admin can fix a key, and the server logs an error that says how. **Undo:** easy, one more reason in the import answer.
