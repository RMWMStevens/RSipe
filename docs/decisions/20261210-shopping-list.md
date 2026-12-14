# Shopping list

Source: the features "Shopping list summed across recipes" and "Small whole-app fixes", 2026-12-10 to 2026-12-11. Only Roel's decisions are here.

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
- **Button on the recipe page (chosen):** one recipe at a time.
- Also tick on the recipe list: the button, plus a select mode on the recipe list to add several recipes at their own yield in one go. More screen work on the busiest screen.

**Why:** not recorded. **Undo:** the select mode can be added later.

**Replaced by** [record 4](#4-which-icon-does-the-shopping-list-button-show) (2026-12-11): a list icon replaces the cart.

## 4. Which icon does the shopping list button show?

**Decision:** a list icon, in every place the app drew the cart: the header button and the "Add to shopping list" button (Roel, 2026-12-11, from his bug row; the options are complete).

**Alternatives**
- **A list icon (chosen):** matches the page, which is a list.
- A cart: as built on 2026-12-10. Reads as shopping, but the page is a list, not a shop.

**Why:** Roel's pick. **Undo:** easy.

**Replaces** [record 3](#3-how-do-recipes-get-onto-the-shopping-list).
