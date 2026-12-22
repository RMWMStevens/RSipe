# Swaps from the catalogue

Source: the features "Swaps from the catalogue" (records 1 to 4), on 2026-12-15, "Recipe page: Make it button and plus menu" (records 5 and 6), on 2026-12-17, "Seen nearby 2026-12-21" (record 7), on 2026-12-21, "Wording fixes from the wording review" (records 8 and 9), on 2026-12-22, and "Accessibility fixes" (record 10), on 2026-12-22. Only Roel's decisions are here; record 9 says how it was taken.

## 1. Who fills the swaps?

**Decision:** a seed list plus an admin-only page to add, change and remove swaps (Roel, 2026-12-15, from the autopilot question).

**Alternatives**
- **Seed list plus an admin page (chosen):** the seed fills the table once, then the admin keeps it without a migration.
- Seed list only: Claude writes it and Roel checks the file; a change needs a migration.
- Seed list and members add swaps: more swaps, but unverified until someone approves them.

**Why:** no reason given. **Undo:** cheap for the page; the seeded rows need a migration to remove.

## 2. How do automatic swaps meet variations?

**Decision:** a fitting author variation opens first, and swaps then replace each line still avoided in what is shown (Roel, 2026-12-15, from the autopilot question).

**Alternatives**
- **Variation first, swaps fill the gaps (chosen):** also for a variation picked by hand and for its added lines.
- A variation, else swaps on the original only.
- Swaps on the original only.

**Why:** no avoided line stays when a swap exists. **Undo:** cheap, client code only.

## 3. What ships with swaps?

**Decision:** "Make it vegan", "Make it vegetarian", "Make it dairy free" and "Make it gluten free" buttons, and "Fits with swaps" on the recipe list (Roel, 2026-12-15, from the autopilot question; alternatives from the same question).

**Alternatives**
- **All four buttons and the list mark (chosen):** they match the variation codes and the plan.
- **Only "Make it vegan":** the least work, but no other diet button.
- **Shopping list follows swaps:** "Add to shopping list" adds the swapped lines. It changes the list's data, so it is a separate row for later (Roel's words).

**Why:** matches the variation codes and the plan. **Undo:** cheap.

**Replaced by** [record 5](#5-how-does-the-recipe-page-reach-make-it-without-four-buttons) (2026-12-17), in part: the four buttons are the pills.

## 4. Is there a mockup first?

**Decision:** no mockup; the page reuses the variation swap look and the food rule block, and the PR shows screenshots (Roel, 2026-12-15, from the autopilot question).

**Alternatives**
- **No mockup (chosen):** faster, because the looks exist.
- A mockup of four phone screens first.

**Why:** the parts already have a look. **Undo:** not applicable.

## 5. How does the recipe page reach Make it, without four buttons?

**Decision:** the diet and allergen pills become buttons that open a popup with the "Make it …" links, and a ring pulses around them twice when the page loads (Roel, 2026-12-17, from the autopilot question).

**Alternatives**
- **Tap the pills (chosen):** Roel's pick, with "an animation on the pills, or a circle around them once or twice".
- One "Make it …" button that opens a list (recommended): one control, but still a control on the page.
- Both: more controls, which the page was meant to lose.

**Why:** fewer controls on the page. **Undo:** cheap: client only.

**Replaces** [record 3](#3-what-ships-with-swaps), in part: the four buttons.

## 6. What does the page show once a Make it variation exists?

**Decision:** the option is hidden once any variation the reader can see, the author's or a contributed one, has its code (Roel, 2026-12-17, from the autopilot question).

**Alternatives**
- **Hide for any variation (chosen, recommended):** the variation picker shows the variation with its icon already.
- Keep it, marked done with a tick that shows the variation.
- Hide only for the author's variation (as built): a contributed vegan variation leaves "Make it vegan" showing.

**Why:** nothing is left to do for that code. **Undo:** cheap.

## 7. Which Dutch text does the Make it pill's label get?

**Decision:** "{0}: opties om het aan te passen" (Roel, 2026-12-21, from the autopilot question).

**Alternatives**
- **"{0}: opties om het aan te passen" (chosen):** plain Dutch, says what the popup holds.
- "{0}: Maak het …": the same words as the menu items, but the dots read as a gap.
- Keep "Maak-het-opties".

**Why:** plain Dutch, says what the popup holds. **Undo:** easy, one text.

## 8. What does the button that turns the swaps off say?

**Decision:** "Show without swaps", in Dutch "Zonder vervangers tonen" (Roel, 2026-12-22, from a note line: the wording review's marks).

**Alternatives**
- **"Show without swaps" (chosen, recommended):** says what goes.
- Keep "Show original": shorter.

**Why:** the translation button says "Show original" too, and both can be on one page. **Undo:** easy, texts only.

## 9. What does that button do on the recipe page?

**Decision:** only the swaps go, the variation stays, as in cooking mode (2026-12-22, from the autopilot question; the recommended option was taken for Roel by the autopilot's auto mode, not picked by Roel).

**Alternatives**
- **Only the swaps off (chosen, recommended):** the button does what it says, the same on both pages.
- New words only: it still drops the variation too.
- "Original recipe" on the recipe page, working as before: two texts for one button.

**Why:** the words name the swaps only. **Undo:** easy, client only.

## 10. Does the Swaps page mark the wrong field?

**Decision:** yes: a refused save marks the wrong field and puts the focus there (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Mark it and put the focus there (chosen, recommended):** as all other forms.
- Leave the one message: saves 20 to 30 lines.

**Why:** one way for every form. **Undo:** easy, client only.
