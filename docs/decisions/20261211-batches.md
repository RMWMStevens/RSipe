# Batches

Source: the feature "Recipe page: Start button and batches", on 2026-12-11. Only Roel's decisions are here.

## 1. Which recipes scale in batches?

**Decision:** every recipe whose yield is in pieces. The yield the author wrote is one batch. No editor, database or API change (Roel, 2026-12-11, from the autopilot question).

**Alternatives**
- **Every recipe in pieces (chosen):** a pieces recipe is already written as a batch ("25 cookies"), so nothing new is stored.
- A switch "Scale in whole batches" on page 1 of the editor, for any yield unit: the author decides, but it needs a migration and an editor field.
- Only recipes of the type Baking: a meatball recipe in pieces would keep stepping by 1.

**Why:** the first option needs no new data. **Undo:** a code change only.

## 2. What does the stepper on a batch recipe count?

**Decision:** batches: "Makes − 2 + batches · 50 pieces", on the recipe page and the shopping list. The amounts behind it are still counted in pieces (Roel, 2026-12-11, from the autopilot question).

**Alternatives**
- **Count batches (chosen):** the + adds a batch, as Roel's bug row asks.
- Count pieces and step a whole batch: "− 50 + pieces · 2 batches". The field stays in pieces, but the + jumps by 25 and reads oddly next to the field.

**Why:** a cook thinks in batches for cookies. **Undo:** a code change only.

## 3. May a batch recipe go below one batch?

**Decision:** yes: ½, 1, 2, 3 … batches (Roel, 2026-12-11, from the autopilot question).

**Alternatives**
- **½, 1, 2, 3 batches (chosen):** some bakers halve a recipe.
- Whole batches only: every amount is an exact multiple, which is simpler.

**Why:** Roel's pick. **Undo:** a code change only.

## 4. How does half a batch work for an odd yield?

**Decision:** ½ batch is always there. For 25 pieces it shows "½ batch · about 12 pieces" (rounded down), and servings can hold a half (Roel, 2026-12-11, from the autopilot question).

**Alternatives**
- **½ always (chosen):** every batch recipe gets the same choices. Servings are numbers with a decimal part, and a kept half ("12.5") is skipped by a release that has no batches.
- ½ only when the pieces split evenly, servings stay whole numbers: simpler data, but a recipe of 25 pieces gets no ½.
- No ½ after all.

**Why:** Roel's pick. **Undo:** cheap in code. A half kept on a phone is skipped by an older release, and the other kept places and list entries stay.

## 5. Should RSipe know pack sizes?

**Decision:** later, as an idea in the plan's Ideas inbox. Not in this feature (Roel, 2026-12-11, from the autopilot question).

**Alternatives**
- **Later, as an idea (chosen):** whole batches already give whole sachets (8 g vanilla sugar × 2 = 16 g).
- In this feature, with a pack-size column in the ingredient catalogue and a shopping list that rounds up to packs: bigger, and needs pack sizes for the seed ingredients.
- Not needed.

**Why:** the first option keeps this feature small. **Undo:** nothing is built.
