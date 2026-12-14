# Diet and allergen icons

Source: the feature "Allergen and diet icons", on 2026-12-14. Only Roel's decisions are here.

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
