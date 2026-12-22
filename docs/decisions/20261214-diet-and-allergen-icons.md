# Diet and allergen icons

Source: the features "Allergen and diet icons" and "Dutch ingredients from the seed gap research, and the paprika import", 2026-12-14 to 2026-12-22. Only Roel's decisions are here, and the answers the autopilot took for Roel.

## 1. Besides the recipe page and cooking mode's ingredients screen, where do the diet and allergen icons show?

**Decision:** print and the shared page (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **Print (chosen, recommended):** the printed recipe gets the same row in black. No extra data.
- **Share page (chosen):** the public `/r/{code}` page shows the row for the recipe as written. Server-built HTML with its own words and colours.
- Recipe cards: a diet icon and allergen chips on each home-page card. It needs new list fields and a new version of the list copy on the device, which clashes with the "My recipes" work.

**Why:** the cards cost list fields and a device copy bump; the other two reuse the data the page already has. **Undo:** cheap; the cards can be added later.

## 2. Which diets get an icon?

**Decision:** all four: vegan, vegetarian, pescatarian and meat (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **All four (chosen):** every recipe with known labels shows one diet icon with its word, so a meat recipe shows "Meat".
- Add pescatarian (recommended): vegan, vegetarian and a fish icon; a meat recipe shows no diet icon, since meat is the usual case.
- Vegan and vegetarian only: the leaf icons the Original button has today; fish and meat recipes show none.

**Why:** Roel picked the fullest option, so meat recipes also show an icon; the word says what kind of eater the recipe suits. **Undo:** cheap; an icon less.

**Replaced by** [record 7](#7-what-does-the-label-meat-say-now-that-parmesan-falls-under-it) (2026-12-22, in part): the fourth word is "Not vegetarian".

## 3. How do the allergens show?

**Decision:** one chip per allergen, with its icon and name (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **A chip per allergen (chosen, recommended):** 14 line icons in one neutral colour, each next to its name.
- A text line "Contains: milk, gluten" with one warning icon: least to build, but no icon per allergen.
- Chips only for the allergens in the member's food rules: ties the row to the food rules and their open "Rules fail" item.

**Why:** the icon helps a quick look, and the word keeps it readable for everyone. **Undo:** cheap; display only.

## 4. Does an allergen chip that matches the member's food rules look different?

**Decision:** no, the icons and the food rules stay apart (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **No, keep them apart (chosen, recommended):** the row shows recipe facts, the same for every reader; the warning block already covers the member's rules.
- Yes, mark the avoided ones: a red edge and the word "avoid". It needs the rules on the page and waits for the "Rules fail" design.

**Why:** the icons are recipe facts, and the warning block covers the member's rules. **Undo:** cheap.

## 5. Is parmesan vegetarian?

**Decision:** no, it is made with calf rennet (Roel, 2026-12-22, from a note line).

**Alternatives**
- **Not vegetarian (chosen):** the label says what is in the cheese. Recipes with parmesan no longer show as vegetarian.
- Keep it vegetarian: a vegetarian eats calf rennet without a warning.

**Why:** its specification asks for calf rennet. **Undo:** a new seed file.

## 6. Which cheeses follow parmesan?

**Decision:** those often made with animal rennet: gorgonzola, grana padano, pecorino, gruyère, blue cheese, cheese spread, green and red pesto, tortellini and ravioli (taken for Roel by the autopilot under auto mode, 2026-12-22, from the autopilot question).

**Alternatives**
- **Often animal rennet (chosen, recommended):** the warning stands where it is likely to be right.
- Every cheese: 9 of 75 Gouda packs name animal rennet too, but nearly every recipe with cheese would warn a vegetarian.
- Only parmesan: gorgonzola's own specification asks for calf rennet.

**Why:** counts in the ingredient lists of Dutch packs (Open Food Facts, 2026-12-22). **Undo:** a new seed file.

## 7. What does the label "Meat" say, now that parmesan falls under it?

**Decision:** "Not vegetarian" ("Niet vegetarisch") everywhere (taken for Roel by the autopilot under auto mode, 2026-12-22, from the autopilot question).

**Alternatives**
- **Not vegetarian (chosen, recommended):** true for steak and for parmesan, and only a text changes.
- Keep "Meat": reads as a mistake on pasta with parmesan.
- A fifth label: a new stored value and icon, and older app versions must handle it.

**Why:** one word that holds for every food under it. **Undo:** change the text back.

**Replaces** [record 2](#2-which-diets-get-an-icon), in part.

## 8. Are the other old foods that miss an allergen by the 1-in-10 rule corrected too?

**Decision:** all five: breadcrumbs, mayonnaise, peanut butter, dark chocolate and burger bun (taken for Roel by the autopilot under auto mode, 2026-12-22, from the autopilot question).

**Alternatives**
- **All five (chosen, recommended):** every label found wrong is corrected.
- Only breadcrumbs and mayonnaise: the two that are common in recipes.
- Only bread: the others stay as they are.

**Why:** for example egg is in 4 of 6 packs of breadcrumbs, and a missing warning is the worse mistake. **Undo:** a new seed file.
