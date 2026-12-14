# Recipe data

Source: the recipe-data features, "Small whole-app fixes", "Editor top row: Import beside the title", "Editor: step spacing, Delete in the top row, ingredient synonyms", "Allergen and diet icons" and "My recipes and Find recipes", 2026-12-07 to 2026-12-14. Only decisions Roel made are here.

## Recipes

### 1. Do recipes wait for login?

**Decision:** build recipes now, closed until login exists (Roel, 2026-12-07). Login went live on 2026-12-10.

**Alternatives**
- **Go on, closed until login (chosen):** recipes get authors from a minimal user list; on rsipe.com every recipe call says "not allowed" and the app says sign-in is coming. Family cannot use recipes until login ships.
- Wait for login: this feature stops until login is built. Slower.
- Go on, no users yet: no authors or drafts, everyone edits everything. Login would later add authors, drafts and edit rights: more rework.

**Why:** the biggest feature can start while login is designed. **Undo:** not applicable, login is live.

### 2. What does the first recipe release cover?

**Decision:** recipe types, sources and scaling too (Roel, 2026-12-07).

**Alternatives**
- **Types, sources and scaling (chosen):** also a servings stepper that scales amounts, except lines marked "don't scale". The biggest first release.
- Recipe types only (the recommended option): nine types (breakfast, lunch, dinner, side, dessert, baking, snack, drink, basics) as checkboxes. Sources and scaling come later.
- None, only this row: types come in their own small release right after.
- Types and sources: also the source (own, copied, website or product, with name, brand and link) as a badge. Box photos stay out; scaling comes later.

**Why:** Roel chose the widest option. **Undo:** each part is separate on screen; removing stored data later needs a migration.

### 3. How much of the ingredient catalogue is filled in from day one?

**Decision:** all columns plus a starting list of about 200 ingredients (Roel, 2026-12-07). Roel checks the allergen labels after the merge; they do not hold the release.

**Alternatives**
- **All columns plus a starting list (chosen):** about 200 common ingredients with names, diet, allergens, section and staple, drafted from public sources (ah.nl, plus.nl, EU allergen law). 25 doubtful rows are listed for Roel, who must check the food-safety labels.
- All columns, names only (the recommended option): only the name is filled; the rest stays "unknown" until later. Small release, but no labels for a long time.
- Labels asked when adding: a new ingredient asks for diet and allergens at once. Complete data, but entering a recipe takes longer.

**Why:** the labels (names in Dutch and English, diet, the 14 EU allergens, days fresh, supermarket section, staple) are the costly part to add later. The plan calls allergen warnings "an aid, not a guarantee". **Undo:** cheap; a later list change never overwrites a label someone changed.

### 4. What is the start screen, and does the design fit?

**Decision:** the mockup looks fine (Roel, 2026-12-07). The recipe list is the start screen, newest first, and "About this version" moves behind a link at the bottom. Record 70 changes which recipes the list holds.

**Alternatives**
- **Looks fine (chosen):** the build follows the mockup.
- Change it first: Roel says what should change (for example A to Z) and the design waits for a second mockup. Slower.

**Why:** Roel judged the mockup fine as drawn. **Undo:** screen layout only.

### 29. Where does "About this version" go?

**Decision:** off the start screen, to the very bottom of the account page, under "Delete my account" (Roel, 2026-12-11, place picked 2026-12-12, from the autopilot question). It replaces the link at the bottom of the start screen of record 4. Source: the feature "Small whole-app fixes".

**Alternatives**
- **Very bottom of the account page (chosen):** the same small centred link as before. Matches "bottom of the profile section" and stays out of the way.
- A card with an arrow after "Food rules" and "People and invites": easier to find, but above signing out and "Your variations".
- A link under the name, email and role: part of the top of the page.
- Stay on the start screen, as built: takes space on the busiest screen.

**Why:** Roel wants it off the start screen. **Undo:** easy.

### 30. Does a signed-out person still see a link to "About this version"?

**Decision:** no link; the page still opens at its address, `/app/about` (Roel, 2026-12-12, from the autopilot question). Source: the feature "Small whole-app fixes".

**Alternatives**
- **No link (chosen):** signed out, the start screen is the sign-in form and shows only the form. The address still works, for example to check the version after a deploy.
- Keep the link under the sign-in form while signed out: easy to find before signing in, but the sign-in form is then no longer the only thing on the start screen.

**Why:** Roel wants "About this version" off the start screen. **Undo:** easy.

### 70. What does the start screen list, and where are the recipes of other members? (a later decision on 4)

**Decision:** the start screen shows only the member's own recipes, and other members' recipes are on a separate Find page, opened by a button under the list (Roel, 2026-12-14, from the plan row and the hand-over). Source: the feature "My recipes and Find recipes". It changes record 4, where the start screen is the list of all recipes.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** the start screen is for the member's own cooking. **Undo:** easy: the app and one API value (`by=home`).

### 5. How are recipe types shown on the editor page?

**Decision:** toggle buttons by how common they are (Roel's wish, 2026-12-07): Dinner, Lunch, Breakfast first, then a "..." button that shows the rest on a second line (shown by itself when the recipe already has one). The list and recipe page use the same order.

**Alternatives:** not recorded, to fill in with Roel.

**Update, 2026-12-12:** the editor no longer shows a fixed three types. It shows as many as fit on one line, then "…" (see [record 31 in cooking and using recipes](20261208-cooking-and-using-recipes.md#31-does-the-type-row-also-fill-one-line-in-the-recipe-editor)).

**Why:** Roel wanted the common types first. The order of the rest (Dessert, Baking, Side, Snack, Basics, Drink) is open for Roel. **Undo:** screen layout only.

### 6. How does an author move a step?

**Decision:** an up button above each step number and a down button below it (Roel, 2026-12-07). Moving the last prep step down makes it the first cook step, and back. Roel accepted this option; the note names one other accepted option without describing it.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** Roel wanted an easy step order without dragging. **Undo:** screen only.

### 42. Does page 1 still explain that Next saves a draft?

**Decision:** Next still saves a new recipe as a draft; the note under the button, "Next saves the recipe as a draft. Only you see a draft.", goes (Roel, 2026-12-11, from his bug row; the options are the wish and the app as built). Source: the feature "Navigation: back button everywhere".

**Alternatives**
- **Remove the note (chosen):** less text on the page. The draft is still saved and still seen only by its author.
- Keep the note (as built): it tells a new cook what Next does.

**Why:** Roel's choice; less text on the page. **Undo:** cheap, the app only.

## Units

### 7. What happens to the plan row "Metric only, US units converted on import"?

**Decision:** close the row and move "convert US units" to whichever import is built first (Roel, 2026-12-08).

**Alternatives**
- **Close, move to import (chosen, recommended):** no code now; the conversion becomes a requirement of the first import.
- Convert while typing: the amount field reads "2 cups", "8 oz" or "1 lb" and stores ml or g; "350°F" in a step gets a button to "175°C". No plan row asks for it.
- Converter only, no caller: nothing uses it until an import exists.
- Wait for the first import: the row stays "Not started" and is handed over again later.

**Why:** recipes are already metric only (grams, kilograms, millilitres, litres, spoons, pieces, pinch, no unit) and every import row in the plan is Should or Could, so a converter now has no caller. **Undo:** nothing was built.

### 8. What does a cup of a dry ingredient become?

**Decision:** grams where the catalogue knows the weight, else millilitres (Roel, 2026-12-08). No converter is built now; this moved to the first import (record 18).

**Alternatives**
- **Grams where known (chosen):** a catalogue column "grams per cup" for about 20 dry ingredients, checked by Roel like the allergens; others fall back to ml. More data to keep right.
- Millilitres (the recommended option): 1 cup = 240 ml, half a cup = 120 ml, for every ingredient. "240 ml flour" reads odd to a Dutch cook.
- Decide with the import: nothing settled now.

**Why:** Dutch recipes weigh flour and sugar, so grams are better for baking. **Undo:** cheap; one column and one import rule.

## Ingredient coverage check

### 9. Does the coverage check cover variations now?

**Decision:** build the check for the base recipe now; the per-variation rules become requirements of the variations feature (Roel, 2026-12-08). Variations were built later (records 19 to 22).

**Alternatives**
- **Base check now (chosen, recommended):** the variations feature adds a tab per variation, replacements covered where the original is named, a step for each added ingredient, removed ones hidden.
- Wait for variations: build both together. Slower.
- Variation logic now, unused: code with no user until variations exist.

**Why:** no variation code existed yet. **Undo:** cheap.

### 10. How does a tapped ingredient sit in a step?

**Decision:** as its plain name, found again by matching names (Roel, 2026-12-08). The tap itself is gone since [record 44](#44-what-happens-to-the-pinned-ingredient-bar-a-later-decision-on-10); the matching stays.

**Alternatives**
- **Plain name, matched (chosen, recommended):** tapping "ui" types "ui". A step uses every ingredient whose name (singular or plural, Dutch or English) appears as a whole word. Nothing extra is stored. "de kip" does not count for "kippendijen": that one stays red until the step names it. Short words count since [record 53](#53-which-shorter-words-count-as-naming-an-ingredient-in-a-step-a-later-decision-on-10): "de kip" now counts for "kippendijen".
- Bracketed link, stored: types "[ui]", a stored link that follows a rename. Authors see brackets; needs a stable id per line and a change to saves.
- Chip inside the text: needs a custom text editor, which often misbehaves with Android keyboards, and adds to the download.

**Why:** simplest, and amounts in steps, swaps and warnings later find the same words. **Undo:** mostly cheap; a stored link could be added with a migration.

### 44. What happens to the pinned ingredient bar? (a later decision on 10)

**Decision:** the bar goes. A plain list of the missing ingredients sits above the buttons, with no tap to put a name in a step (Roel, 2026-12-12, from the autopilot question). This replaces the tap of record 10. Source: the feature "Editor: missing ingredients list before Save".

**Alternatives**
- **Remove the bar; plain list, no tap (chosen):** the list only names what is missing, so authors type each name themselves.
- Remove the bar; the list has chips, and a tap types the name into a step (recommended): faster to fix, but the list stays a row of buttons.
- Keep a slim bar at the top with only the missing chips, as well as the list at the bottom: two places that say the same.

**Why:** one calm place at the bottom. Roel's partner asked what she was doing wrong when she saw the red count (plan, bugs list, 10 Dec). **Undo:** medium; the bar and the tap script are in git history ([#30 (Ingredient coverage check in the recipe editor)](https://github.com/RMWMStevens/RSipe/pull/30)) and could come back.

### 45. Can a draft still be saved with ingredients missing?

**Decision:** yes. Publish on a draft and Save on a published recipe stay refused, and "Save as draft" and "Next" still save (Roel, 2026-12-12, from the autopilot question). The line under the list names the refused button. Source: the feature "Editor: missing ingredients list before Save".

**Alternatives**
- **Drafts save; the line names the refused button (chosen, recommended):** a half-written recipe is never lost.
- Block "Save as draft" on the Steps page too: only in the app, because the server cannot tell "Save as draft" from "Next".

**Why:** a recipe in progress should never be lost. **Undo:** cheap.

### 46. What does the list show when a recipe has variations? (a later decision on 9)

**Decision:** the missing ingredients of the open tab, and one button for each other tab that still misses some; the button opens that tab (Roel, 2026-12-12, from the autopilot question). Source: the feature "Editor: missing ingredients list before Save".

**Alternatives**
- **The open tab's list plus a button per other tab that misses (chosen, recommended):** the area always says what holds back Publish or Save, because there is one button for all tabs.
- Only the open tab's list: a complete tab shows nothing while the button is still refused.

**Why:** Publish and Save are one button under all tabs. **Undo:** cheap.

### 53. Which shorter words count as naming an ingredient in a step? (a later decision on 10)

**Decision:** a list of short words for each catalogue ingredient, written by Claude and checked by Roel after the merge (Roel, 2026-12-13, from the autopilot question). Source: the feature "Editor: step spacing, Delete in the top row, ingredient synonyms", from Roel's bug row of 10 Dec ("boter" for roomboter, "kaas" for geraspte kaas). It changes the end of record 10: "de kip" now counts for "kippendijen".

**Alternatives**
- **A list of short words per ingredient (chosen, recommended):** exact, so "kaas" counts for geraspte kaas but not for pindakaas. It needs a new column and a migration.
- The last word of a name of several words, plus a list for Dutch compounds: less to check, but wrong words count ("clove" for garlic clove, "leaf" for bay leaf, "butter" for peanut butter).
- The last word only: no list, but "boter" still does not count for roomboter.

**Why:** the catalogue's names follow no single pattern: compounds such as pindakaas are not kaas, and English "garlic clove" needs its first word. **Undo:** cheap for the matching; the column stays (additive).

## Ingredient amounts in steps

### 11. Where do steps show their amounts?

**Decision:** recipe page, print and cooking mode (Roel, 2026-12-09). The editor and the "All steps" rows stay plain.

**Alternatives**
- **Recipe page, print and cooking mode (chosen, recommended):** print comes free, as the page and print share one list.
- Cooking mode only: less on the page, but amounts show only at the stove.
- Recipe page and cooking mode, not print: one more rule to keep.

**Why:** a cook reads steps in all three places. **Undo:** cheap; nothing is stored.

### 12. Which steps show an ingredient's amount when several name it?

**Decision:** only the first step that names it (Roel, 2026-12-09). This was not the recommended option.

**Alternatives**
- **Only the first step (chosen):** no repeated amounts. A later step shows none, even when it uses the ingredient.
- Every step that names it (the recommended option): "half the butter (100 g)" shows the whole amount, so a partial use can be misread.

**Why:** a partial use later in the recipe is never misread. **Undo:** cheap.

### 13. What do two lines of one ingredient show?

**Decision:** each line's amount, joined by a plus sign (Roel, 2026-12-09).

**Alternatives**
- **Each amount, joined by + (chosen, recommended):** "knoflook (2 + 1 tenen)". A little longer.
- The total when the units match: "knoflook (3 tenen)"; wrong when a step uses one portion.
- No amount for such an ingredient: less help for the cook.

**Why:** matching by name cannot tell which line a step means (2 cloves for the marinade, 1 for the sauce). **Undo:** cheap.

## Recipe import

### 14. How is recipe import split into releases?

**Decision:** two releases (Roel, 2026-12-10). Release 1: Import screen, link import, text import with headings, line parser, US units and grams per cup, no AI. Release 2: the Mistral AI provider for photos and text the parser cannot split. The app's git log holds no commit for release 2 yet.

**Alternatives**
- **Two releases (chosen, recommended):** release 1 is useful alone and smaller to review.
- One release: one review, but large, and it waits on the Mistral account.
- Three releases (link, text, AI): the Import screen and line parser land in the first and get changed twice.

**Why:** 5 of 5 recipe sites that could be fetched carry structured data (Albert Heijn blocks every fetch), so link and text import work without AI. **Undo:** cheap.

### 15. How does photo import read the picture?

**Decision:** Mistral on the EU endpoint (Roel, 2026-12-10). Settings: Mistral Small 4, training off, zero data retention requested, about EUR 10 of credits with auto recharge off, EUR 5 monthly limit on the key. If Small 4 is not on the EU endpoint, the build asks again.

**Alternatives**
- **Mistral, EU endpoint (chosen, recommended):** processed in the EU and EFTA only; 10% dearer. Roel must set up the account.
- Mistral, global endpoint: 10% cheaper, no promise where the photo is processed.
- No AI, Lens then paste: the app explains Google Lens "copy text" in Google Photos, then text import. No cost, no photo leaves the phone, but more taps for Roel's partner, and handwriting works only as well as Lens reads it.

**Why:** Mistral has no free API tier any more and keeps inputs 30 days unless zero data retention is granted. A photo costs about $0.0005 (estimate, not measured). The photo is shrunk in the browser, sent once, never stored or logged. **Undo:** cheap; the AI part can be removed alone.

### 16. Does the app make imported steps the author's own words?

**Decision:** a notice, and the AI rewrites where it already runs (Roel, 2026-12-10).

**Alternatives**
- **Notice, AI rewrites (chosen, recommended):** for photos and messy text the AI rewrites the steps. Link and pasted text keep the text; editor page 3 shows "Imported steps: put them in your own words before you publish" (since 2026-12-11 the note is in the page 1 banner, record 27). Nothing is blocked.
- Block until edited: publishing waits until every imported step is changed. Safest on copyright, annoying for Roel's own notes.
- Notice only: weakest protection.

**Why:** the plan says imported text is rewritten (ingredients are free facts; step text and photos can be protected). **Undo:** cheap.

### 17. Under which name does the app fetch a recipe link?

**Decision:** its own honest name, "RSipe/1.0 (+https://rsipe.com)" (Roel, 2026-12-10).

**Alternatives**
- **Honest name (chosen, recommended):** a refusing site gets "This site doesn't allow it: copy the recipe text and paste it". Jumbo and Albert Heijn links need the paste route.
- Claim to be Chrome: Jumbo and allrecipes work, but it goes around a bot check the site did not allow; Albert Heijn still fails.

**Why:** measured 2026-12-09 from Roel's PC: Jumbo and allrecipes refuse a fetch that says it is a server; Albert Heijn refuses both. **Undo:** cheap; one setting.

### 18. How are US units converted on import?

**Decision:** the first import converts them (Roel, 2026-12-08, record 8). Cups and fluid ounces become ml; ounces and pounds become grams; US tablespoons and teaspoons become the Dutch ones. A liquid cup is 235 ml; a stick of butter is 115 g (113 exactly). Temperatures change from °F to °C, rounded to the nearest 5 (350 °F becomes 175 °C). The allowed units stay metric: a save with a cup unit is refused.

**Alternatives:** not recorded, to fill in with Roel. Record 8 showed 240 ml for a cup; the build uses 235 ml for a liquid cup (the note gives no reason).

**Why:** a dry cup follows record 8. **Undo:** cheap; one conversion function.

### 26. What form does the import summary take?

**Decision:** a banner that stays until it is closed (Roel, 2026-12-11, from the autopilot question). Source: the feature "Import changes".

**Alternatives**
- **Banner that stays (chosen, recommended):** a bar at the top of editor page 1, in the update banner's colours, with a close button. The count of lines to check stays in view and falls as lines are checked.
- Toast that fades after about 6 seconds: the count and the note that text was cut are lost.
- Banner on all three editor pages until closed: more room taken on pages that do not need it.

**Why:** the old summary had the same border as the fields under it, so it looked like a disabled field; a banner is clearly a message, and nothing is lost when the author looks away. **Undo:** cheap, the app only.

### 27. What happens to the "own words" note on page 3?

**Decision:** it moves into the banner (Roel, 2026-12-11, from the autopilot question). Source: the feature "Import changes".

**Alternatives**
- **Merge into the banner (chosen):** page 3's note goes; its sentence ends the banner on page 1. One import message.
- Same banner style on page 3 as well (the recommended option): the note stays where the steps are.
- Leave it as it is: the same field-like box stays on page 3.

**Why:** one message about the import instead of two. **Undo:** cheap, the app only.

### 28. Where does Import go?

**Decision:** an outline "Import" button by the "New recipe" title, on new recipes only (Roel, 2026-12-11, from the autopilot question). The home page keeps only "+ New recipe", on the same line as "Recipes". Source: the feature "Import changes".

**Update, 2026-12-12:** the home page button reads "New" (accessible name "New recipe"), next to the search and filter buttons (see [record 30 in cooking and using recipes](20261208-cooking-and-using-recipes.md#30-where-do-the-search-and-filter-buttons-go)).

**Alternatives**
- **Button by the title (chosen, recommended):** it opens the existing import page, whose back link returns to New recipe. An import replaces what was typed, as before.
- Link and Text tabs on page 1, in a folded section: no import page, but a longer first page.
- A choice screen first ("type it yourself" or "import"): one more tap for every new recipe.

**Why:** Import is another way to start a new recipe, so it belongs where a new recipe starts. **Undo:** cheap, the app only.

### 41. Where does Import go now that the title sits in the top row? (a later decision on 28)

**Decision:** the small "Import" button on its own line under the top row, at the right (Roel, 2026-12-12, from the autopilot question). It replaces the place by the title in record 28. Source: the feature "Navigation: back button everywhere".

**Alternatives**
- **Small button on its own line (chosen):** the same button as before, with its short label. It takes one line under the top row.
- A wide "Import a recipe" button above the form (recommended): the clearest label, easy to tap; it takes one line too.
- A round icon at the end of the top row: saves the line, but an icon alone is harder to understand, and the row wraps on a 320 px phone in Dutch.

**Update, 2026-12-12:** the button is at the end of the top row (see record 49).

**Why:** Roel's choice; it keeps the short label and the button he knows. **Undo:** cheap, the app only.

### 49. Where does Import go on New recipe, now that the page count leaves the top row? (a later decision on 41)

**Decision:** at the end of the top row, where "Page 1 of 3" was (Roel, 2026-12-12, from a note line; the options come from the design). Source: the feature "Editor top row: Import beside the title".

**Alternatives**
- **At the end of the top row (chosen):** the same small outline button, in the row of the back button and the title; it saves a line.
- On its own line under the top row (as built): it takes a line of its own.

**Why:** it saves a line and puts Import where the eye goes. **Undo:** cheap, the app only.

### 50. Which Dutch word goes on the Import button?

**Decision:** "Import." with the dot, to show it is a short form (Roel, 2026-12-12, from the autopilot question; the wording is his own). Source: the feature "Editor top row: Import beside the title".

**Alternatives**
- **"Import." (chosen, Roel's own):** short enough for "Nieuw recept" to stay on one line from 375 px (measured on the design mockup); the dot shows it is short for "Importeren".
- "Import" (recommended): about the same width, no dot; "Nieuw recept" is on one line at 390 px and on two lines at 360 px.
- "Importeren" (as built): the full word, but the title wraps to two lines up to 390 px.
- A round icon button: the narrowest, but an icon alone is harder to understand.

**Why:** short enough for the title to stay on one line on most phones. **Undo:** cheap, the app only.

## Recipe variations

### 19. What do the author's own variations cover?

**Decision:** as drawn: the author's own variations (Roel, 2026-12-09). Contributed ones came next (records 23 to 25).

**Alternatives**
- **As drawn (chosen, recommended):** replace, leave out and add ingredients, plus own or replacing steps; editor tabs with the coverage check per variation; the recipe page's pick, which cooking mode, print and timers follow.
- Ingredients first: smaller, but an added ingredient cannot pass the publish check until variation steps exist.
- Also contributed ones: any member adds a variation to someone else's recipe. Bigger: rights, credit, a notice when the author changes a line.

**Why:** the plan has separate rows for other members' variations and "make it vegan" swaps. **Undo:** variations are stored, so removal needs a migration.

### 20. How does a step read in a variation?

**Decision:** swap and drop; the swapped-in word gets its own colour (Roel, 2026-12-09, his own answer). The colour must meet WCAG 2.2 AA contrast and meaning must not rest on colour alone.

**Alternatives**
- **Swap and drop, with a colour (chosen, Roel's wording):** the new name goes in, a left-out name's words are removed. Sentences can break; the author fixes that by replacing the step.
- Swap and strike (the recommended option): the left-out name is struck through, with hidden text "left out".
- Text as written, plus a line: "In Vegan: tofu instead of chicken thigh, without fish sauce". The reader translates while cooking.

**Why:** Roel's own answer; the colour must meet WCAG 2.2 AA contrast and meaning must not rest on colour alone. **Undo:** cheap; display rules only.

### 21. Does the recipe page remember the picked variation?

**Decision:** approve as drawn: the pick starts at Original each time (Roel, 2026-12-09).

**Alternatives**
- **Approve as drawn (chosen, recommended):** like the servings, the pick is not remembered.
- Remember the pick per recipe on the device: fewer taps for a vegan household; one more stored value.
- I'll look first: hold the design until Roel has looked on his phone. Slower.

**Why:** simplest. **Undo:** cheap.

### 22. Which codes and icons do variations have?

**Decision:** Roel's four points (2026-12-09). (1) A code from a fixed list, with an icon (a leaf for vegan and vegetarian, a pepper for spicy). (2) Each code has a colour, never the colour alone, with contrast calculated in both themes. (3) A vegan or vegetarian original shows that icon on "Original". (4) A recipe with no variations shows no variation button.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** Roel's four points, as listed. **Undo:** mostly cheap; a new code goes at the end of the list.

## Contributed variations

### 23. What do contributed variations build now?

**Decision:** contribute now, auto-apply later (Roel, 2026-12-10).

**Alternatives**
- **Contribute now, auto-apply later (chosen, recommended):** any member adds a variation to another member's published recipe: live at once, credited "by {name}", managed by its creator and the admin. Auto-apply, best-rated order and swaps move to the Food rules and Swaps rows. Readers pick by hand for now.
- Also a small diet setting on the Account page (vegan, vegetarian, none): the Food rules row would build on a setting designed here.
- Wait for Food rules: later, but the whole row lands at once.

**Why:** the plan says "auto-applied for matching rules", but there is no base yet: no diet setting or food rules, no meal ratings, no catalogue swaps. **Undo:** stored variations need a migration to remove.

### 24. What happens when the author changes a recipe under a contributed variation?

**Decision:** hide it until fixed (Roel, 2026-12-10).

**Alternatives**
- **Hide it until fixed (chosen, recommended):** readers no longer see it. Its creator and the admin see "Needs an update"; the creator also sees a "Your variations" list on the Account page. A fixing save makes it live again. No mail. It can vanish from readers without notice.
- Keep it, with a warning: stays in the pick as "May be out of date"; readers may follow an outdated variation.
- Hide it and mail the creator: uses the Migadu budget of 20 mails a day for all domains, and login mail was not live then.

**Why:** the author may remove or change a line or step the variation uses; swaps and in-app notifications do not exist yet. **Undo:** cheap.

### 25. Is a variation's code checked?

**Decision:** warn, do not block (Roel, 2026-12-10).

**Alternatives**
- **Warn, don't block (chosen, recommended):** the editor names each ingredient that does not fit the code by the catalogue, or has no label yet; the save goes through. Spicy and Other are not checked. A wrong code can still be saved.
- Block the save: a new ingredient without labels blocks it until labelled.
- No check: nothing helps the creator.

**Why:** the code (Vegan, Vegetarian, Gluten free, Dairy free) is the creator's free choice, and auto-apply later trusts it; this covers the author's variations too. The check reads the catalogue's diet and, for Gluten free and Dairy free, the gluten and milk allergen tags. **Undo:** cheap.

## Diet and allergen icons

### 65. Besides the recipe page and cooking mode's ingredients screen, where do the diet and allergen icons show?

**Decision:** print and the shared page (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **Print (chosen, recommended):** the printed recipe gets the same row in black. No extra data.
- **Share page (chosen):** the public `/r/{code}` page shows the row for the recipe as written. Server-built HTML with its own words and colours.
- Recipe cards: a diet icon and allergen chips on each home-page card. It needs new list fields and a new version of the list copy on the device, which clashes with the "My recipes" work.

**Why:** the cards cost list fields and a device copy bump; the other two reuse the data the page already has. **Undo:** cheap; the cards can be added later.

### 66. Which diets get an icon?

**Decision:** all four: vegan, vegetarian, pescatarian and meat (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **All four (chosen):** every recipe with known labels shows one diet icon with its word, so a meat recipe shows "Meat".
- Add pescatarian (recommended): vegan, vegetarian and a fish icon; a meat recipe shows no diet icon, since meat is the usual case.
- Vegan and vegetarian only: the leaf icons the Original button has today; fish and meat recipes show none.

**Why:** Roel picked the fullest option, so meat recipes also show an icon; the word says what kind of eater the recipe suits. **Undo:** cheap; an icon less.

### 67. How do the allergens show?

**Decision:** one chip per allergen, with its icon and name (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **A chip per allergen (chosen, recommended):** 14 line icons in one neutral colour, each next to its name.
- A text line "Contains: milk, gluten" with one warning icon: least to build, but no icon per allergen.
- Chips only for the allergens in the member's food rules: ties the row to the food rules and their open "Rules fail" item.

**Why:** the icon helps a quick look, and the word keeps it readable for everyone. **Undo:** cheap; display only.

### 68. Does an allergen chip that matches the member's food rules look different?

**Decision:** no, the icons and the food rules stay apart (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **No, keep them apart (chosen, recommended):** the row shows recipe facts, the same for every reader; the warning block already covers the member's rules.
- Yes, mark the avoided ones: a red edge and the word "avoid". It needs the rules on the page and waits for the "Rules fail" design.

**Why:** the icons are recipe facts, and the warning block covers the member's rules. **Undo:** cheap.
