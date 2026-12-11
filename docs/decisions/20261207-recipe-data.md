# Recipe data

Source: the features "Recipes with structured ingredients and steps" (2026-12-07), "Metric only, US units converted on import" (2026-12-08), "Ingredient coverage check in the editor" (2026-12-08), "Ingredient amounts in steps" (2026-12-09), "Recipe variations" (2026-12-09), "Recipe import" (2026-12-10) and "Contributed variations" (2026-12-10). Each record says whether it is "from the autopilot question" (options complete) or "from a note line" (alternatives missing). Decisions marked Claude were made by Claude, not by Roel.

## Recipes

### 1. Do recipes wait for login?

Source: from the autopilot question, 2026-12-07.

**Question:** Recipes need an author (only the author edits, drafts stay private), but login did not exist yet. An open recipe service on rsipe.com would let anyone write. How should the recipe feature deal with that?

**Decision:** build recipes now, but closed until login exists. Roel, 2026-12-07 23:07. Later, login was built and went live on 2026-12-10 (project README).

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Go on, closed until login (chosen)** | Recipes are built now with a minimal list of users as authors. Every recipe call needs a signed-in user, so on rsipe.com it answers "not allowed" and the app says sign-in is coming. Locally and in tests, a sign-in that exists only in development acts as a test user. | Family cannot use recipes until login ships. Login later adds only the real sign-in. |
| Wait for login | This feature stops; login is designed and built first, then recipes start again. | Slower, and no development-only sign-in. |
| Go on, no users yet | Recipes without authors or drafts; everyone edits everything; a setting switches the recipe service off on rsipe.com. | Login would have to add authors, drafts and edit rights later: more rework. |

**Why:** it lets the biggest feature start while login is designed. Source: the recipes note, Decisions.

**Reversible?** Not applicable any more: login is live.

**Review:** open.

### 2. What does the first recipe release cover?

Source: from the autopilot question, 2026-12-07.

**Question:** The plan splits "recipe" over several rows. Which neighbouring rows should the first recipe release also cover? (Name, description, yield, ingredient lines, steps, durations and ready-in time are in it either way.)

**Decision:** recipe types, sources and scaling too. Roel, 2026-12-07 23:07.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| Recipe types only (the recommended option) | Types (breakfast, lunch, dinner, side, dessert, baking, snack, drink, basics; one or more) as checkboxes and a label. | Sources and scaling come later. |
| None, only this row | Types come in their own small release right after. | Smallest first release. |
| Types and sources | Also the source (own, copied, website or product, with name, brand and link) as a text badge. Box photos stay out. | Scaling comes later. |
| **Types, sources and scaling (chosen)** | Also a servings stepper on the recipe page that scales the amounts, except lines marked "don't scale". | The biggest first release. |

**Why:** Roel chose the widest option. After his answer, Claude added the source fields on editor page 1 and the servings stepper and source badge on the recipe page, because the plan's text on sources and scaling asks for them (note, Decisions).

**Reversible?** Yes: each part is separate on screen. Removing stored data later needs a migration.

**Review:** open.

### 3. How much of the ingredient catalogue is filled in from day one?

Source: from the autopilot question, 2026-12-07.

**Question:** Each ingredient line points to a shared ingredient catalogue. The plan wants its label columns (names in Dutch and English, diet, the 14 EU allergens, days fresh, supermarket section, staple) from day one, because filling them in later is the costly part. How far should the first release go?

**Decision:** all columns plus a starting list of about 200 ingredients. Roel, 2026-12-07 23:07. Roel checks the allergen labels after the merge, so the labels do not hold the release.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| All columns, names only (the recommended option) | The editor fills only the name (plus an optional plural). Diet, allergens and the rest stay "unknown" until later features ask for them. The picker starts empty and learns as people type. | Small release, but no labels for a long time. |
| **All columns plus a starting list (chosen)** | About 200 common ingredients with names, diet, allergens, section and staple, drafted by Claude from public sources. | The picker knows most ingredients on day one. A bigger release, and Roel must check food-safety labels that Claude drafted. |
| Labels asked when adding | A new ingredient asks for its diet and allergens in the editor straight away. | Complete data from the start, but entering a recipe takes longer. |

**Why:** the labels are the costly part to add later. Claude drafted the list through a helper from Dutch shop pages (ah.nl, plus.nl) and the EU allergen law; 25 doubtful rows with their sources are listed for Roel's check. The plan calls allergen warnings "an aid, not a guarantee". Source: the recipes note, Decisions and Risks.

**Reversible?** Yes: a later change to the list comes as a new migration that never overwrites a label someone changed.

**Review:** open.

### 4. What is the start screen, and does the design fit?

Source: from the autopilot question, 2026-12-07 (the mockup), plus note lines.

**Question:** Does the mockup fit as the design for the recipe list, a recipe and the editor's three pages? The recipe list becomes the start screen, newest first, and "About this version" moves behind a link at the bottom.

**Decision:** the mockup looks fine. Roel, 2026-12-07 23:07.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Looks fine (chosen)** | The build follows the mockup; small layout choices stay with the build. | Fast. |
| Change it first | Roel says what should change (for example A to Z instead of newest first); the design waits for a second mockup. | Slower. |

**Why:** Claude's later choices inside this decision: the mockup uses the new blue palette, because the plan says the whole product moves to it (Claude). "Newest first" means by publish time, and by creation time for a draft (Claude). A draft shows "You, only you see it" in the list (Claude, as in the mockup). The list shows the first 10 cards at once and the rest right after: drawing all 30 made a cached start 31 ms slower on the test phone, with 10 it was 4.5 ms slower (Claude, measured on the Zenfone, note Verification).

**Reversible?** Yes: it is screen layout only.

**Review:** open.

### 5. How are scaled amounts rounded?

Source: from a note line. Alternatives: not recorded, to fill in with Roel.

**Question:** When the servings stepper changes the amounts (for example 150 g for 4 people shown for 6), how are the results rounded?

**Decision:** Claude's choice, 2026-12-07 23:15, "logged for Roel". Grams and millilitres: below 10 to the nearest 0.5, from 10 to 100 to the nearest 1, above 100 to the nearest 5 (150 g times 1.5 is 225 g). Kilograms and litres: nearest 0.05. Spoons, pinches and pieces: nearest quarter, shown as ¼, ½, ¾ (3 tablespoons times 1.5 is 4½). A non-zero amount never rounds to zero. Lines marked "don't scale" and lines without an amount stay as written. The stepper counts in the recipe's own unit (people, pieces or tins), from 1 to 1000. The chosen serving size is not remembered: it starts at the recipe's yield each time the page opens, because meals will set servings later. Ready-in time does not change when scaled.

**Alternatives:** not recorded, to fill in with Roel. The note names no rejected rounding rule.

**Why:** the plan says scaling follows the yield: "cookies scale by pieces (24 to 36) and cakes by tins". The rounding steps are Claude's; the note gives no further source.

**Reversible?** Yes: it is one function; stored recipes are not touched.

**Review:** open.

### 6. How are recipe types shown on the editor page?

Source: from a note line. Alternatives: not recorded, to fill in with Roel.

**Question:** How does the editor show the nine recipe types?

**Decision:** toggle buttons, ordered by how common they are: Dinner, Lunch, Breakfast shown first with a "..." button; the rest sit on a second line that stays hidden until "..." is pressed, and shows by itself when the recipe already has one of those types. Roel's wish, 2026-12-07 23:08. Claude chose the order of the rest: Dessert, Baking, Side, Snack, Basics, Drink, as a guess at how common each is in a family collection. The list and the recipe page use the same order.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** Roel's wish of 2026-12-07 23:08 (recipes note, R18). The order after the first three is Claude's guess, open for Roel's opinion.

**Reversible?** Yes: screen layout only.

**Review:** open.

### 7. How does an author move a step?

Source: from a note line. Alternatives: not recorded, to fill in with Roel.

**Question:** How does the editor let an author change the order of steps without dragging?

**Decision:** each step has a move control around its number: an up button above it and a down button below it, so one tap moves a step. Moving the last prep step down makes it the first cook step, and back. Roel, 2026-12-07 23:08 (he accepted this option; the note names one other accepted option without describing it).

**Alternatives:** not recorded, to fill in with Roel.

**Why:** Roel's wish for an easy step order (recipes note, R19). Buttons also work without dragging.

**Reversible?** Yes: screen only.

**Review:** open.

### 8. Is "copied from another recipe" offered as a source?

Source: from a note line. Alternatives: not recorded, to fill in with Roel.

**Question:** The editor offers sources "My own recipe", "From a website" and "From a product". What about "copied"?

**Decision:** the "copied" kind is stored but not offered in the editor yet. Claude, 2026-12-07.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** only the copy feature (its own row in the plan) can fill in which recipe is copied. Source: recipes note, Decisions.

**Reversible?** Yes: the copy feature turns it on.

**Review:** open.

### 9. Does a weighed amount use the plural of the ingredient?

Source: from a note line. Alternatives: not recorded, to fill in with Roel.

**Question:** How does "500 g" of an ingredient read: with its singular or its plural name?

**Decision:** a weighed or measured amount shows the ingredient's plural when the catalogue has one ("500 g potatoes", "900 g kippendijen"); spoons and pinches keep the singular. Claude, 2026-12-08. The starting list names "champignons" and "aardbeien" in the plural for this reason ("250 g champignon" read wrong).

**Alternatives:** not recorded, to fill in with Roel.

**Why:** source: recipes note, Decisions (seed notes of 2026-12-08).

**Reversible?** Yes: text only.

**Review:** open.

## Units

### 10. What happens to the plan row "Metric only, US units converted on import"?

Source: from the autopilot question, 2026-12-08.

**Question:** Recipes are already metric only: only grams, kilograms, millilitres, litres, spoons, pieces, pinch and no unit are allowed. No import exists yet, and all import rows in the plan are Should or Could, so there was nothing to convert. What should the row become?

**Decision:** close the row and move "convert US units" to whichever import is built first. Roel, 2026-12-08 20:10.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Close; move to import (chosen, recommended)** | No code now. The row is marked Done, and the conversion becomes a requirement of the first import. | Simplest: nothing to keep up before an import needs it. |
| Convert while typing | The amount field also reads "2 cups", "8 oz" or "1 lb" and stores ml or g; a step with "350°F" gets a button that changes it to "175°C". About effort S. | Helps someone who copies a US recipe by hand today, but it is code with no plan row behind it. |
| Converter only, no caller | A tested converter now, for imports to call later. | Nothing uses it until an import exists, against the plan's "no code for a feature until it's picked up". |
| Wait for the first import | The row stays "Not started" and is handed over again with the first import. | The autopilot lets go of it; more to hand over later. |

**Why:** a converter now has no caller. Source: the metric-only note, Decisions.

**Reversible?** Yes: nothing was built.

**Review:** open.

### 11. What does a cup of a dry ingredient become?

Source: from the autopilot question, 2026-12-08.

**Question:** When RSipe converts US units, what does a cup of flour or sugar become? A cup is a volume, but Dutch recipes weigh flour and sugar, and the catalogue holds no weight per cup.

**Decision:** grams where the catalogue knows the weight, else millilitres. Roel, 2026-12-08 20:10, although no converter is built now. It moved to the first import (record 24).

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| Millilitres (the recommended option) | 1 cup = 240 ml, half a cup = 120 ml, for every ingredient. | Simple, no new data. "240 ml flour" reads odd to a Dutch cook who weighs flour. |
| **Grams where known (chosen)** | A new catalogue column "grams per cup" for about 20 dry ingredients, checked by Roel like the allergens; other ingredients fall back to ml. | Better for baking; more data to keep right. |
| Decide with the import | Leave it open; the first import asks again. | Nothing settled now. |

**Why:** better results for baking. Source: the metric-only note, Decisions.

**Reversible?** Yes: it is one catalogue column and a rule in the import.

**Review:** open.

## Ingredient coverage check

### 12. Does the coverage check cover variations now?

Source: from the autopilot question, 2026-12-08.

**Question:** The plan says the check that every ingredient is named in a step runs per variation, with a tab per variation. Variations did not exist yet. What should this feature do?

**Decision:** build the check for the base recipe now; the per-variation rules become requirements of the variations feature. Roel, 2026-12-08 18:25. (Variations were built later: records 29 to 35.)

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Base check now (chosen, recommended)** | The per-variation rules (a tab per variation, a replacement covered where the original is named, an added ingredient needs a step, removed ones hidden) are built by the variations feature on the same functions. | Nothing unused is built. |
| Wait for variations | Hold this feature until variations are built, then build both together. | Slower. |
| Variation logic now, unused | Write and test the per-variation functions now, with nothing calling them. | Code with no user until variations exist. |

**Why:** no variation code existed. Source: the ingredient-coverage note, Decisions.

**Reversible?** Yes.

**Review:** open.

### 13. How does a tapped ingredient sit in a step?

Source: from the autopilot question, 2026-12-08.

**Question:** Tapping an ingredient in the bar above the steps puts it into the step text. Steps are a plain text field, and a save re-creates every ingredient line. How should a tapped ingredient sit in the step?

**Decision:** as its plain name, found again by matching names. Roel, 2026-12-08 18:25.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Plain name, matched (chosen, recommended)** | Tapping "ui" types "ui" at the cursor. A step uses every ingredient whose name (singular or plural, Dutch or English) appears in it as a whole word. Nothing extra is stored. | "de kip" does not count for "kippendijen": that one stays red until the step names it. |
| Bracketed link, stored | Tapping "ui" types "[ui]", a stored link to that ingredient line: it follows a rename and tells two lines of the same ingredient apart. | Authors see the brackets; needs a stable id per line and a change to how saves work. |
| Chip inside the text | The link shows as a chip inside the step text, as in a chat app. | Needs a custom text editor, which often misbehaves with Android keyboards, and adds to the download. |

**Why:** it is the simplest route, and amounts in steps, swaps and warnings later find the same words. Source: the ingredient-coverage note, Decisions.

**Reversible?** Mostly: a stored link could be added later, with a migration.

**Review:** open.

### 14. What does the ingredient bar do, and what does it block?

Source: from a note line. Alternatives: not recorded, to fill in with Roel.

**Question:** How does the coverage check behave in the editor?

**Decision:** Claude, 2026-12-08 (the note does not give a time per line). Page 3 of the editor shows a bar with one chip per ingredient, pinned while the steps scroll; an ingredient no step names shows in red with a "!" mark. "Publish" on a draft is blocked while one is missing, and so is "Save" on an already published recipe, so a published recipe cannot lose its coverage later; "Save as draft" and "Next" still save. The server enforces the same rule, not only the editor. The chips keep the ingredient list's order (not "missing first"), so they do not jump while typing. A tap puts the name at the cursor of the step last used, else at the end of the last step. A new ingredient whose name has no letter or digit (an emoji) never counts as missing, because it cannot be matched. Amounts inside steps stay out; they are their own feature (records 15 to 18).

**Alternatives:** not recorded, to fill in with Roel. The plan itself says "publishing is blocked while one is red, drafts save anyway".

**Why:** source: the ingredient-coverage note, Decisions and R6.

**Reversible?** Yes: it is one rule in the editor and the server.

**Review:** open.

## Ingredient amounts in steps

### 15. Where do steps show their amounts?

Source: from the autopilot question, 2026-12-09.

**Question:** RSipe shows step text on the recipe page (the same list prints), on the step screen of cooking mode, and in the editor (raw text). Where should a step show the amounts it uses, such as "Snijd de ui (1) en de knoflook (2 tenen)"?

**Decision:** recipe page, print and cooking mode. Roel, 2026-12-09 21:47. The editor and the "All steps" rows stay plain: the editor edits the stored text, and a row is a label (Claude).

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Recipe page, print and cooking mode (chosen, recommended)** | Every place a cook reads a step. | Print comes for free, as the recipe page and print share one list. |
| Cooking mode only | The recipe page keeps plain steps, since the ingredient list sits right above them. Print stays plain too. | Less to read on the page, but the cook at the stove only sees them in cooking mode. |
| Recipe page and cooking mode, not print | Paper keeps the plain text; the printed ingredient column is beside the steps anyway. | One more rule to keep. |

**Why:** a cook reads steps in all three places. Source: the amounts-in-steps note, Decisions.

**Reversible?** Yes: nothing is stored; amounts are worked out when a step shows.

**Review:** open.

### 16. Which steps show an ingredient's amount when several name it?

Source: from the autopilot question, 2026-12-09.

**Question:** Steps are matched to ingredients by name, so "add the rest of the butter" also names butter. When two or more steps name the same ingredient, which steps show its amount?

**Decision:** only the first step that names it. Roel, 2026-12-09 21:47. This was not the recommended option.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| Every step that names it (the recommended option) | In cooking mode the cook sees the amount on whatever step is open. A step like "half the butter (100 g)" shows the whole amount, and the cook halves it. | A partial use can be misread. |
| **Only the first step that names it (chosen)** | No repeated amounts. | A later step shows no amount, even when it is the step that uses it. |

**Why:** a partial use later in the recipe is never misread. Source: the amounts-in-steps note, Decisions.

**Reversible?** Yes: it is a rule in the matching code.

**Review:** open.

### 17. What do two lines of one ingredient show?

Source: from the autopilot question, 2026-12-09.

**Question:** An ingredient can sit on two lines of one recipe, such as 2 cloves of garlic for the marinade and 1 for the sauce. Matching by name cannot tell which line a step means. What should such a step show after "knoflook"?

**Decision:** each line's amount, joined by a plus sign. Roel, 2026-12-09 21:47.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Each line's amount, joined by + (chosen, recommended)** | "knoflook (2 + 1 tenen)": the ingredient list shows which section each belongs to. | Honest, but a little longer. |
| The total when the units match | "knoflook (3 tenen)"; different units stay side by side, as the shopping list does. | Wrong when the step uses only one portion. |
| No amount for such an ingredient | Only ingredients on a single line get an amount in steps. | Less help for the cook. |

**Why:** a total is wrong when a step uses one portion. Source: the amounts-in-steps note, Decisions.

**Reversible?** Yes.

**Review:** open.

### 18. How does an amount in a step look?

Source: from a note line. Alternatives: not recorded, to fill in with Roel.

**Question:** How is the amount written inside the step text?

**Decision:** Claude, 2026-12-09: "name (amount unit)", the plan's own example "add the onions (2)". The amount is bold text in brackets, in the step's own colour, so nothing new needs a contrast check. A number and its unit never split over two lines. The note above the scaled steps stays but is reworded: free text such as "bake in two batches" is still written for the recipe's own yield, but the bracketed amounts follow the servings. When no step shows an amount, the note keeps its old text.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** source: the amounts-in-steps note, Decisions.

**Reversible?** Yes: display only.

**Review:** open.

## Recipe import

### 19. How is recipe import split into releases?

Source: from the autopilot question, 2026-12-10.

**Question:** Link and text import can work without AI: recipe sites carry structured data (found on 5 of 5 sites that could be fetched; Albert Heijn blocks every fetch), and a parser reads text with ingredient and step headings, with the US unit conversion. Photos and messy text need the AI provider (Mistral).

**Decision:** two releases. Roel, 2026-12-10 00:34. Release 1: the Import screen, link import, text import with headings, the line parser, US units and grams per cup, no AI. Release 2: the Mistral provider for photos and for text the parser cannot split. At the time of writing the git log of the app holds no commit for release 2 yet.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Two releases (chosen, recommended)** | As above. | Release 1 is useful on its own and smaller to review. |
| One release | All three ways in at once, AI included. | One review, but a large release that waits on the Mistral account before it can be checked end to end. |
| Three releases, one per plan row | Link, then text, then AI. | Smallest releases, but the Import screen and the line parser land in the first and get changed twice. |

**Why:** Source: the recipe-import note, Decisions.

**Reversible?** Yes.

**Review:** open.

### 20. How does photo import read the picture?

Source: from the autopilot question, 2026-12-10.

**Question:** Mistral has no free API tier any more; it needs prepaid credits. Mistral keeps inputs 30 days for abuse checks unless zero data retention is granted on request. A photo costs about $0.0005 (an estimate from Mistral's token formula, not measured). RSipe would shrink the photo in the browser, send it once, and never store or log it.

**Decision:** Mistral on the EU endpoint. Roel, 2026-12-10 00:34. Settings: Mistral Small 4, training switched off, zero data retention requested, about EUR 10 of credits with auto recharge off, and a EUR 5 monthly spending limit on the key. If Small 4 is not on the EU endpoint, the build asks again.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Mistral, EU endpoint (chosen, recommended)** | The photo is processed in the EU and EFTA only; 10% dearer. | Needs the account set up by Roel. |
| Mistral, global endpoint | Same, 10% cheaper. | No promise on where the photo is processed. |
| No AI: Lens, then paste | No photo upload. The app explains Google Lens "copy text" in Google Photos, then text import. | No cost and no photo leaves the phone, but more taps for Roel's partner, and handwriting works only as well as Lens reads it. |

**Why:** no free tier exists, and the EU endpoint keeps the photo in the EU and EFTA. Source: the recipe-import note, Decisions and Findings; the project README ("AI import").

**Reversible?** Yes: the AI part is built so it can be removed without touching the rest.

**Review:** open.

### 21. Does the app make imported steps the author's own words?

Source: from the autopilot question, 2026-12-10.

**Question:** The plan says imported text is rewritten in the author's own words (ingredients are facts and free to copy; step text and photos can be protected). How should the app handle imported steps?

**Decision:** a notice, and the AI rewrites where it already runs. Roel, 2026-12-10 00:34.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Notice, AI rewrites (chosen, recommended)** | Where the AI already runs (photos, messy text) it writes the steps short in its own words in the same call. Link and text imports keep the text, and editor page 3 shows "Imported steps: put them in your own words before you publish". Nothing is blocked. | The text from links and pasted text is not rewritten. |
| Block until edited | Publishing waits until the author has changed every imported step. | Safest on copyright, but annoying for a recipe from Roel's own notes. |
| Notice only | No AI rewrite anywhere; only the notice on page 3. | Weakest protection. |

**Why:** Source: the recipe-import note, Decisions and R8, R15.

**Reversible?** Yes: it is a notice and a prompt.

**Review:** open.

### 22. Under which name does the app fetch a recipe link?

Source: from the autopilot question, 2026-12-10.

**Question:** Jumbo and allrecipes refuse a fetch that says it is a server (measured on 2026-12-09 from Roel's PC); they answer one that claims to be Chrome. Albert Heijn refuses both. How should RSipe fetch a link?

**Decision:** under its own honest name, "RSipe/1.0 (+https://rsipe.com)". Roel, 2026-12-10 00:34.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Honest name (chosen, recommended)** | A site that refuses gets the message "This site doesn't allow it: copy the recipe text and paste it". | Respects the site's choice; Jumbo and Albert Heijn links need the paste route. |
| Browser user agent | RSipe claims to be Chrome, so Jumbo and allrecipes work. | It goes around the site's bot check, which the site did not allow; Albert Heijn still fails. |

**Why:** Source: the recipe-import note, Decisions.

**Reversible?** Yes: one setting.

**Review:** open.

### 23. How are US units converted on import?

Source: from a note line. Alternatives: not recorded, to fill in with Roel.

**Question:** Which US units does the import convert, and to what?

**Decision:** the first import converts them (Roel, 2026-12-08, record 10). The details are Claude's, written into the requirements: cups and fluid ounces become millilitres, ounces and pounds become grams, US tablespoons and teaspoons become the Dutch tablespoon and teaspoon, rounded as scaling rounds that unit. "oz" alone is a weight; "fl oz" is a volume. A cup of a liquid is 235 ml (shown as 235, or 475 for two cups). A stick of butter is 115 g (113 g exactly, rounded by the editor's rounding). Temperatures in steps change from °F to °C, rounded to the nearest 5 (350 °F becomes 175 °C). The import summary says how many US amounts were converted. The list of allowed units stays metric: the import adds no US unit, and a save with a cup unit is refused.

**Alternatives:** not recorded, to fill in with Roel. Record 11's question showed 240 ml for a cup; the build uses 235 ml for a liquid cup (the note gives no reason for the change).

**Why:** source: the metric-only note (requirements I1 to I4), the recipe-import note, Decisions.

**Reversible?** Yes: rules in one conversion function.

**Review:** open.

### 24. Which dry ingredients have a weight per cup?

Source: from a note line. Alternatives: not recorded, to fill in with Roel.

**Question:** Roel chose "grams where known" (record 11). Which ingredients, and from which source?

**Decision:** Claude, 2026-12-10: 20 rows, all from King Arthur Baking's ingredient weight chart, per cup.

**Alternatives:** not recorded, to fill in with Roel. Only the rows named above were rejected.

**Why:** one source for all rows, each row keeps its source line. Source: the recipe-import note, Decisions.

⚠️ UNCERTAIN: a cup of "all-purpose flour" becomes millilitres, because the catalogue knows only the UK name "plain flour" (requires human review). Roel decides whether a short list of US names is worth adding (note, "Seen nearby").

**Reversible?** Yes: one value per row.

**Review:** open.

### 25. Does the app read photos in the browser, without AI?

Source: from a note line. Alternatives: not recorded, to fill in with Roel.

**Question:** Could text recognition inside the browser replace the AI for photos?

**Decision:** no browser text recognition. Claude, 2026-12-10.

**Alternatives:** not recorded, to fill in with Roel. Rejected: Tesseract.js in the browser.

**Why:** it is about 9 MB and poor on photos, so it cannot fit the 2900 KiB download budget (note, Findings).

**Reversible?** Yes.

**Review:** open.

### 26. How often can a member import?

Source: from a note line. Alternatives: not recorded, to fill in with Roel.

**Question:** What limits stop a loop or a leaked session from costing money?

**Decision:** Claude, 2026-12-10: 30 link imports an hour per member; 20 AI imports a day per member and 100 a day for all members together; 20,000 characters of pasted text; 10 seconds and 2 MB per fetched page; 60 seconds per AI call. A member over a limit gets a message.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** family use stays far below these numbers; they only stop abuse. Source: the recipe-import note, Decisions.

**Reversible?** Yes: they are settings.

**Review:** open.

### 27. What happens to the ingredients in imported steps?

Source: from a note line. Alternatives: not recorded, to fill in with Roel.

**Question:** The coverage check needs each ingredient named in a step. Imported steps carry no such marks. What does the author do?

**Decision:** imported steps carry no ingredient names yet, so publishing asks the author to name the ingredients through the ingredient bar. The author saves a draft first, then does this on page 3 (seen in a browser test on 2026-12-10). Claude did not change the coverage rule for imports.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** the existing coverage rule stays as it is (record 14). Source: the recipe-import note, Decisions.

**Reversible?** Yes.

**Review:** open.

### 28. Can recipes be shared into RSipe from another app?

Source: from a note line. Alternatives: not recorded, to fill in with Roel.

**Question:** Should the installed app appear in the phone's share menu, so a recipe can be sent from Google Keep straight to RSipe?

**Decision:** left out. Claude, 2026-12-10.

**Alternatives:** not recorded, to fill in with Roel. Rejected: the share target.

**Why:** it works on Chrome on Android only, and it needs a new kind of code in the app; Keep's "Send" and copy-then-paste cover the need (note, Decisions).

**Reversible?** Yes.

**Review:** open.

## Recipe variations

### 29. What do the author's own variations cover?

Source: from the autopilot question, 2026-12-09.

**Question:** What should the feature cover? The plan has separate rows for variations by other members and for "make it vegan" swaps. Variation steps can also replace a base step.

**Decision:** as drawn: the author's own variations. Roel, 2026-12-09 21:50.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **As drawn (chosen, recommended)** | The author's own variations: replace, leave out and add ingredients, plus steps of their own (new, or replacing a base step); editor tabs with the coverage check per variation; the recipe page's pick, which cooking mode, print and step timers follow. | Contributed variations, swaps and search on variations stay their own rows. |
| Ingredients first | Only the ingredient changes and the recipe page's pick now. | Smaller, but an added ingredient cannot pass the publish check until variation steps exist, so "add" waits too. |
| Also contributed ones | As drawn, plus any member can add a variation to someone else's recipe, credited to them. | Bigger: rights, credit and a notice when the author changes a line it uses. |

**Why:** Source: the recipe-variations note, Decisions. Contributed variations came the next day (records 36 to 40).

**Reversible?** Yes, but variations are stored: removing the feature later needs a migration.

**Review:** open.

### 30. How does a step read in a variation?

Source: from the autopilot question, 2026-12-09, plus note lines.

**Question:** When a step names an ingredient the variation replaces or leaves out (Vegan replaces chicken thigh with tofu and leaves out fish sauce), how should the step read? Dropping the words can leave a broken sentence ("Warm it with the coconut milk and the .").

**Decision:** swap and drop, and the swapped-in word gets its own colour so it stands out as injected. Roel, 2026-12-09 21:50 (his own answer; the colour must meet WCAG 2.2 AA contrast and meaning must not rest on colour alone).

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| Swap and strike (the recommended option) | "Fry the tofu": the new name goes in. "and the ~~fish sauce~~": the left-out name is struck through, with hidden text "left out" for a screen reader. | The reader sees what was left out. |
| **Swap and drop, with a colour (chosen, Roel's own wording)** | The new name goes in; a left-out name's words are removed. Sentences can break; the author fixes that by replacing the step in the variation. | Cleaner text, with some risk of broken sentences. |
| Text as written, plus a line | The step text stays as written; under it a line says "In Vegan: tofu instead of chicken thigh, without fish sauce". | No text surgery, but the reader translates while cooking. |

**Why:** Roel's choice. Claude's details: the colour is a new teal (not the link colour and not the error colour), with a dotted underline and hidden text as a second cue besides colour. Dropping also takes an article right before the name and a joining word the gap leaves dangling ("and", "or", "en", "of", a comma), only when the ingredient name stands next to it; the rules use a fixed word list per language. In "Add the lime (or the fish sauce)." the "or" stays. A sentence that wraps to a new line after a joining word loses its end when its second line is only the cut name: accepted, the author can replace the step. A variation step that names nothing after a cut is left out (Claude, 2026-12-09 and 2026-12-10).

**Reversible?** Yes: display rules only.

**Review:** open.

### 31. Does the recipe page remember the picked variation?

Source: from the autopilot question, 2026-12-09.

**Question:** Is the mockup right (variation choice under the tiles, changed lines labelled "instead of chicken thigh" and "added", a variations part and change form in the editor, a tab per variation on page 3)? And does the pick start at Original each time?

**Decision:** approve as drawn: the pick starts at Original each time the page opens. Roel, 2026-12-09 21:50.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Approve as drawn (chosen, recommended)** | The build follows the mockup; the pick starts at Original each time, like the servings. | Not remembered on the device. |
| Remember the pick | Approve, but the page remembers the last variation picked per recipe on the device. | Fewer taps for a household that always cooks the vegan version; one more stored value. |
| I'll look first | Hold the design until Roel has looked at it on his phone. | Slower. |

**Why:** Source: the recipe-variations note, Decisions. Claude's detail: cooking mode keeps one cooking place per recipe, so cooking another variation replaces it.

**Reversible?** Yes.

**Review:** open.

### 32. Which codes and icons do variations have?

Source: from a note line. Alternatives: not recorded, to fill in with Roel.

**Question:** How can a reader see at a glance what a variation is (vegan, spicy and so on)?

**Decision:** Roel's four points, 2026-12-09 22:00. (1) A variation has a code from a fixed list, with an icon (a leaf for vegan and vegetarian, a pepper for spicy). (2) Each code has a colour, never the colour alone, with contrast calculated in both themes. (3) A vegan or vegetarian original shows that icon on "Original". (4) A recipe with no variations shows no variation button.

Claude's choices inside this: the list is Other, Vegan, Vegetarian, Spicy, Gluten free, Dairy free (Roel named only vegan, vegetarian and spicy, "and so on"). "Other" is the default and has two arrows in a muted colour. Colours: green for Vegan and Vegetarian, orange for Spicy (not red, which is the error colour), yellow for Gluten free, purple for Dairy free; lowest contrast 7.22 to 1 in dark and 5.14 to 1 in light. The original's icon is worked out from its ingredients (the strictest diet among them), not stored. A recipe with an ingredient of unknown diet, or with fish or meat, shows no icon. Point 4 was already true in the code; the editor keeps its "+ Variation" button, since that is how an author adds the first one. Vegan and Vegetarian show the same leaf icon.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** Roel's wishes. Source: the recipe-variations note, change of 2026-12-09 22:00.

**Reversible?** Mostly: the code is stored as a number, so a later code goes at the end of the list.

**Review:** open.

### 33. Does search cover variations?

Source: from a note line. Alternatives: not recorded, to fill in with Roel.

**Question:** Do the recipe list, search and filters know about variations?

**Decision:** no: they stay on the base recipe. Claude, 2026-12-09.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** the plan names no variation search, and it keeps the change smaller (note, Decisions).

**Reversible?** Yes.

**Review:** open.

### 34. How does the author order a variation's own steps?

Source: from a note line. Alternatives: not recorded, to fill in with Roel. The note says one option was rejected: up and down buttons.

**Question:** How does an author place a step that exists only in a variation?

**Decision:** a "Comes after" choice (which base step to follow). Claude, 2026-12-10. Two steps after the same base step keep the order they were added in; the author cannot reorder them except by removing one and adding it again.

**Alternatives:** not recorded, to fill in with Roel. Rejected: up and down buttons.

**Why:** cheaper than a second control for a rare case (note, Decisions).

**Reversible?** Yes.

**Review:** open.

### 35. What does a shared read-only link show for a recipe with variations?

Source: from a note line. Alternatives: not recorded, to fill in with Roel.

**Question:** A share link shows a recipe to someone who is not signed in. Does it show variations?

**Decision:** it shows the recipe as written, with no variations and no pick. Claude, 2026-12-10.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** the share-link design says steps as written, and the variations design left this to the second builder (note, Decisions). Follow-up, not built: the share panel does not say that the link shows the original when a variation is picked.

**Reversible?** Yes.

**Review:** open.

## Contributed variations

### 36. What do contributed variations build now?

Source: from the autopilot question, 2026-12-10.

**Question:** The plan says contributed variations are "auto-applied for matching rules", with the author's diet variation first, else the best-rated one. None of that has a base yet: users have no diet setting or food rules, meals have no ratings, and the catalogue has no swaps. What should this feature build?

**Decision:** contribute now, auto-apply later. Roel, 2026-12-10 (question "Scope").

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Contribute now, auto-apply later (chosen, recommended)** | Any member adds a variation to another member's published recipe: live at once, credited "by {name}", managed by its creator and the admin, with its code (Vegan, Spicy and so on). Auto-apply, best-rated order and generic swaps move to the Food rules and Swaps rows. | Readers pick a variation by hand for now. |
| Also a small diet setting | As the first option, plus a diet setting on the Account page (vegan, vegetarian or none) that opens a recipe in the first variation with that code. | The Food rules row would build on a setting designed in this feature. |
| Wait for Food rules | Do not build this until the diet setting and food rules exist. | The whole row lands at once, but later. |

**Why:** Source: the contributed-variations note, Decisions.

**Reversible?** Yes, but stored variations need a migration to remove.

**Review:** open.

### 37. What happens when the author changes a recipe under a contributed variation?

Source: from the autopilot question, 2026-12-10.

**Question:** A contributed variation points at the author's lines and steps. When the author later removes or changes a line it replaces or leaves out, or removes or rewrites a step it replaces, what should happen? Swaps and in-app notifications do not exist yet.

**Decision:** hide it until fixed. Roel, 2026-12-10 (question "Out of date").

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Hide it until fixed (chosen, recommended)** | Other readers no longer see it in the pick. Its creator and the admin see it marked "Needs an update" on the recipe page, and the creator sees it in a "Your variations" list on the Account page. Opening it shows what changed; a save that fixes it makes it live again. No mail. | The variation can vanish from readers without notice, until the creator looks. |
| Keep it, with a warning | It stays in the pick for everyone, marked "May be out of date"; the changes that no longer fit are skipped. | Readers may follow an outdated variation. |
| Hide it and mail the creator | As the first option, plus one mail to the creator. | Uses the Migadu budget of 20 mails a day for all domains, and login mail was not live at the time. |

**Why:** Source: the contributed-variations note, Decisions. Claude's details: the check runs on the server on each save of the author's recipe, and the author's save never fails because of a contributed variation. A variation whose added steps push the recipe over 50 steps is marked too.

**Reversible?** Yes.

**Review:** open.

### 38. Is a variation's code checked?

Source: from the autopilot question, 2026-12-10.

**Question:** A variation's code (Vegan, Vegetarian, Gluten free, Dairy free) is the creator's free choice: nothing checks that the result fits it. With other members adding variations, and auto-apply later trusting the code, should the code be checked against the catalogue's labels? This applies to the author's variations too.

**Decision:** warn, do not block. Roel, 2026-12-10 (question "Code check").

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Warn, don't block (chosen, recommended)** | The editor names each ingredient in the result that does not fit the code by the catalogue, or has no label yet; the save still goes through. Spicy and Other are not checked. | A wrong code can still be saved, because a new ingredient has no labels until someone sets them. |
| Block the save | A Vegan, Vegetarian, Gluten free or Dairy free code needs every ingredient in the result to fit by the catalogue. | A new ingredient without labels blocks the save until its labels are set. |
| No check | The code stays the creator's word. | Nothing helps the creator. |

**Why:** Source: the contributed-variations note, Decisions. Claude's detail: the check reads the catalogue's diet and, for Gluten free and Dairy free, the gluten and milk allergen tags.

**Reversible?** Yes.

**Review:** open.

### 39. Who may add, change and remove a contributed variation, and how many?

Source: from a note line. Alternatives: not recorded, to fill in with Roel.

**Question:** What are the rights and limits for contributed variations?

**Decision:** Claude, 2026-12-10, following Roel's answer in record 36. Any signed-in member except the recipe's author can add one, on a published recipe only. Only its creator or the admin can change or remove it; the admin also sees and removes one that needs an update. The name must be unique among all of the recipe's variations (author's and contributed), ignoring case and accents. At most 10 contributed variations per recipe. The coverage check (every ingredient named in a step) must pass to save. The author's own save never sends or drops contributed variations.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** source: the contributed-variations note (requirements R3, R4). The limit of 10 is Claude's number; the note gives no reason.

**Reversible?** Yes: limits are settings.

**Review:** open.

### 40. What happens to a contributed variation when its creator leaves or the recipe is deleted?

Source: from a note line. Alternatives: not recorded, to fill in with Roel.

**Question:** What happens to a contributed variation when its creator leaves RSipe, or the author deletes the recipe?

**Decision:** Claude, 2026-12-10. A member who leaves keeps their variations, shown as "by former member". Deleting a recipe removes its contributed variations.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** source: the contributed-variations note (requirement R1). It follows the login design, where leaving removes a member's name and keeps the row.

**Reversible?** Yes.

**Review:** open.
