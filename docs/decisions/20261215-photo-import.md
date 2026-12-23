# Photo import

Source: the features "Recipe import", "Photo gaps as three dots, pasted text read by Flash first", "Import page: short title, photo picker, info icon, language pill", "Seen nearby 2026-12-21", 2026-12-15 to 2026-12-21, and "Landing page wording, join check, import order", on 2026-12-23. Only Roel's decisions are here.

## 1. What must photo import pass before it ships?

**Decision:** the PR stays a draft until a run against the real model passes (Roel, 2026-12-15, from a note line). The bar is the design's R18: at least 8 of 10 synthetic cards and 2 of 3 handwritten pages with every ingredient's amount, unit and name and the step count right. The 3 pages are Roel's own Dutch recipe pages (given 2026-12-20).

**Alternatives**
- **Test first, with Roel's real pages (chosen, recommended):** real handwriting is what no benchmark covers.
- Test first, with handwriting made by a font: too neat to tell anything.
- Ship and watch real imports: the first bad import would be a member's.

**Why:** the model's quality on Dutch handwriting can only be found by trying it. **Undo:** n/a, it is a test.

## 2. Does text without headings go to the AI?

**Decision:** yes, in the same PR as photo import (Roel, 2026-12-15, from a note line). Text with headings is still read in the browser and stays on the device.

**Alternatives**
- **Same PR (chosen, recommended):** same provider, limits and setting; one review.
- Photos only, messy text later: a smaller PR, but the same code is reviewed twice.

**Why:** the parser only guesses at text with no headings. **Undo:** cheap, the switch (`RecipeTextParser.HasHeadings`) can be removed.

**Replaced by** [record 4](#4-does-pasted-text-go-to-the-ai) (2026-12-20): all pasted text goes to the AI first.

## 3. What does the app do with a spot the AI could not read?

**Decision:** the reader writes `...` there (or `…`), a draft may keep the gap, and a recipe with one cannot be published; a gap never becomes a catalogue ingredient, so a new ingredient's name with one is refused on every save (Roel, 2026-12-20, from a note line and the autopilot questions).

**Alternatives**
- **Block at publishing, refuse the name at every save (chosen):** drafts are private and reach nobody; a line's name cannot be stored without a catalogue row.
- Block on every save: page 1's Next would stop for a gap on page 3.
- Keep a gap as a text-only line: a nullable ingredient and a text column, and every reader of a line needs a case for it.

**Why:** with the `...` rule, facts dropped without a word fell from 10 to 2 in 9 runs; a visible gap is better than a silent drop or a guessed word. **Undo:** cheap, remove the rule.

## 4. Does pasted text go to the AI?

**Decision:** yes, all of it, with or without headings (Roel, 2026-12-20, from a note line). When the AI is not available (paused, over the daily limit, busy, a failed read), the browser parser reads the text and the draft's banner says to check it well; with no key set up the parser reads it with no message. `NoRecipe` stays an error.

**Alternatives**
- **AI first, parser with a notice (chosen):** text import always works.
- Parser only with no key, an error otherwise: the member waits or types the recipe.
- The split by headings of [record 2](#2-does-text-without-headings-go-to-the-ai).

**Why:** Flash beat the parser on 6 of 8 samples and tied on 2, at 2 to 5 s and $0.0004 a read. **Undo:** cheap, one branch in the import page.

**Replaces** [record 2](#2-does-text-without-headings-go-to-the-ai).

**Changed by** [record 14 of Photo import in the background](20261220-photo-import-jobs.md#14-does-a-pasted-text-also-wait-on-home) (2026-12-23): the text now goes as a background job and waits on Home. When no job is made (no key, the daily limit, no connection, no answer) the browser parser still reads it; when a job's read fails, the server's parser recipe opens as the draft, with the banner.

## 5. Which language choice does the Import page get?

**Decision:** the same three-part switch as editor page 1, Dutch | Auto | English, under the title row and above the tabs, Auto the default; one switch and one Import button serve all three tabs (Roel, 2026-12-20, his note and the autopilot question; the position from his note line of 22:55).

**Alternatives**
- **The three-part switch at the top (chosen):** one look with the editor; the hint moves behind the tab's (i).
- The radio list with its hint, as [record 14 of Language](20261207-language.md#14-which-pages-get-the-language-switch) had: more text in plain sight, and three copies of the choice.
- The switch below the panels, above Import (the first mockup): not the editor's place.

**Why:** Roel asked for the editor's pill-like button and less text in plain sight. **Undo:** easy, one component.

**Replaces** [record 14 of Language](20261207-language.md#14-which-pages-get-the-language-switch).

## 6. What does the Import page look like?

**Decision:** the title is "Import" ("Importeren"), each tab keeps one short label with an (i) that opens its detail, and the browser's file input is replaced by a photo picker of its own (Roel, 2026-12-20, his note of 21:28).

**Alternatives**
- **Short title, (i) details, own picker (chosen):** the detail is one tap away where it applies.
- Today's page: a long title, three hint lines and the browser's "Browse…" input.

**Why:** "The text is also once again too long. I do not want as much info in plain sight, but a little (i) icon is fine." **Undo:** easy, client only.

## 7. How are the up to 3 photos added?

**Decision:** one at a time, each removable, shown as thumbnails in page order (Roel, 2026-12-20, from the autopilot question).

**Alternatives**
- **One at a time, remove each (chosen):** each shot is one page; the member sees the pages and their order.
- All at once, a new pick replaces them: fewer taps, but the camera then gives one page per import.

**Why:** the camera gives one photo per pick. **Undo:** easy, client.

## 8. Where does the "AI service (Mistral, in the EU)" line sit?

**Decision:** only behind the tab's (i), not in plain sight (Roel, 2026-12-20, from the autopilot question).

**Alternatives**
- **Only behind the (i) (chosen):** the notice is one tap away where it applies.
- Also a short line in plain sight: visible without a tap, but the page grows again.

**Why:** the page stays short. **Undo:** easy, strings.

## 9. When Mistral refuses the app's key, does the member see a notice?

**Decision:** no: a refused key counts as not set up, so pasted text opens as a draft the browser parser read, with no message; only the docs change (Roel, 2026-12-21, from the autopilot question).

**Alternatives**
- **No notice, correct the docs (chosen):** a refused key is a setup fault, like a missing key; the member gets the draft either way.
- A reason of its own, with the notice that the text went to the AI: the member knows it was sent, but the import interface and its tests change.

**Why:** only the admin can fix a key, and the server logs an error that says how. **Undo:** easy, one more reason in the import answer.

**Unchanged** (2026-12-23): a refused key still gives no notice. The parser's recipe now comes from the job row when a job was made, and from the browser when no job was made.

## 10. In which order are the import choices, and which tab is open?

**Decision:** Photo, Text, Link, and the page opens on Photo (Roel, 2026-12-23, his words for the order, from the autopilot question for the open tab).

**Alternatives**
- **Photo, Text, Link, opening on Photo (chosen):** the order Roel asked for, with the photo tab first.
- Keep Link open: only the order changes.

**Why:** not given. **Undo:** easy.
