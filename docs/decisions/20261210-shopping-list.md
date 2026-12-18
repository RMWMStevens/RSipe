# Shopping list

Source: the features "Shopping list summed across recipes", "Small whole-app fixes", "Pack sizes" and "Recipe page: Make it button and plus menu" (record 9), 2026-12-10 to 2026-12-17. Only Roel's decisions are here.

## 1. Does the shopping list sort by supermarket section?

**Decision:** yes, in this feature, in the built-in section order. The plan's separate row for sorting is taken into this feature. Staples (salt, oils, spices) show below the list as "You'll also need: ... Check you have them", are not exported, and a tap moves one onto the list. Each member's own section order stays for later (Roel, 2026-12-10).

**Alternatives**
- **Include, default order (chosen):** only screen work: the catalogue already holds sections (13 in use) and staples (31) for all 206 seed ingredients, so there is no database change.
- Include, with own order: same, plus a section order per member (a new column and a screen to reorder). Makes the feature about twice as big.
- Sum only: lines in alphabetical order, staples on the list like any other ingredient. The sorting row stays Not started for a later feature.

**Why:** the catalogue already has the data. **Undo:** the member's own order can be added later.

## 2. Where is the list of picked recipes kept?

**Decision:** on the device, in the browser's storage, like the place in cooking mode. It survives a reload and a restart, and is forgotten at sign-out. Each device has its own list, and a partner's list is separate (Roel, 2026-12-10).

**Alternatives**
- **On the device (chosen):** no database change and no API. A phone and a PC do not share a list.
- On the server, per member: a new table and API. The same list on phone and PC, but more code and a database change. The week plan may later want its own server-side store anyway.

**Why:** it needs no migration and no API. **Undo:** possible with more work: a server store needs a new table and API.

## 3. How do recipes get onto the shopping list?

**Decision:** with an "Add to shopping list" button on the recipe page, next to Print and Share, at the servings shown. The list page sits behind a cart button in the header with a count. There the servings change or a recipe is removed (Roel, 2026-12-10).

**Alternatives**
- **Button on the recipe page (chosen).**
- Also a select mode on the recipe list: add several recipes, each at its own yield. More work on the busiest screen.

**Why:** the recipe list stays simple, servings are picked first, and one at a time is enough (Roel, 2026-12-18). **Undo:** a select mode can still be added.

**Replaced by** [record 4](#4-which-icon-does-the-shopping-list-button-show) (2026-12-11): a list icon replaces the cart.

**Replaced by** [record 18 of Navigation and the recipe page top row](20261210-navigation.md#18-where-do-add-to-shopping-list-and-add-to-week-plan-go-on-the-recipe-page) (2026-12-17), in part: the button is a row of the "+" menu.

## 4. Which icon does the shopping list button show?

**Decision:** a list icon, in every place the app drew the cart: the header button and the "Add to shopping list" button (Roel, 2026-12-11, from his bug row; the options are complete).

**Alternatives**
- **A list icon (chosen):** matches the page, which is a list.
- A cart: as built on 2026-12-10. Reads as shopping, but the page is a list, not a shop.

**Why:** Roel's pick. **Undo:** easy.

**Replaces** [record 3](#3-how-do-recipes-get-onto-the-shopping-list).

## 5. Who fills and changes the pack sizes?

**Decision:** a seed file only: Claude fills a CSV with a source per row, Roel checks it after the merge, and a change is a new CSV and migration (Roel, 2026-12-15, from the autopilot question).

**Alternatives**
- **Seed file only (chosen):** no new page and no download cost; a change needs a release.
- Seed file plus an admin page: changes without a release; adds a client page to the download.
- Seed file plus any member: most flexible, but one wrong value changes everyone's list.

**Why:** the smallest way. **Undo:** a page can be added later.

## 6. Which shop do the pack sizes follow?

**Decision:** Albert Heijn: its own-brand packs (Roel, 2026-12-15, from the autopilot question).

**Alternatives**
- **Albert Heijn (chosen):** the largest Dutch chain.
- Jumbo: its own-brand packs.
- Lidl: a smaller range, so more ingredients may stay without a size.
- The most common size across shops: the shops named per row.

**Why:** the largest Dutch chain. **Undo:** a new CSV and migration.

## 7. One pack size per ingredient, or several?

**Decision:** one, the most common pack (Roel, 2026-12-15, from the autopilot question).

**Alternatives**
- **One size (chosen):** simple to fill and to read: 300 ml cream is 2 × 200 ml.
- Up to three sizes: the list picks the mix with the least left over; more data to fill and harder to check.

**Why:** simple. **Undo:** more sizes need a new column or table.

## 8. How does a shopping list line show the packs?

**Decision:** the amount needed first, the packs in brackets, "300 g butter (2 × 250 g)", also in Share and Copy, with no switch (Roel, 2026-12-15, from the autopilot question).

**Alternatives**
- **Need, then packs (chosen):** nothing is lost.
- "2 × 250 g butter": shorter; the amount needed shows only after a tap and is not in the export.
- "500 g butter": the total rounded up to whole packs; hides that it is 2 packs and what is needed.

**Why:** nothing is lost. **Undo:** text only.

## 9. How does a member count a recipe twice on the shopping list?

**Decision:** with the list page's servings − and + of the recipe; no separate "× 2" count (Roel, 2026-12-17, from the autopilot question). The recipe is on the list once, and a second add on the recipe page changes nothing at the same servings.

**Alternatives**
- **Servings are the count (chosen, recommended):** the same total with the stepper that exists.
- A separate "× 2" count: a second way to the same total.

**Why:** the list already takes a recipe once. **Undo:** cheap.
