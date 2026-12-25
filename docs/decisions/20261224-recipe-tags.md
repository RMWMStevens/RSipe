# Style and spice tags on recipes

Source: the autopilot questions of the feature "More tags and filters". Dates: 2026-12-23. Only Roel's decisions are here. How it works is in [Recipe editor](../features/recipe-editor.md#the-editor), [Recipe page](../features/recipe-page.md#what-the-page-shows) and [More filters](../features/more-filters.md).

## 1. Who says how spicy a recipe is?

**Decision:** the author, optional, with a reminder: while a recipe has a hot ingredient and no level, the editor asks "How spicy is it?" and suggests no level (Roel, 2026-12-23, from the autopilot question).

**Alternatives**
- **Author, with a reminder (chosen, recommended):** optional; the question names the ingredients and suggests no level, because that depends on the amount.
- Author only, no reminder: less to build, but more spicy recipes stay without a level, and then the spice filter hides them.
- Author must pick: no publishing without a level; the filter covers every new recipe, but it is one more required step, also for a cake.

**Why:** not given. **Undo:** easy, the question is app code only.

## 2. Where do the style and spice tags show?

**Decision:** on the recipe page only: tiles "Style" and "Spice" next to Type and Ready in, as chosen for Season; the cards stay calm (Roel, 2026-12-23, from the autopilot question).

**Alternatives**
- **Recipe page only (chosen, recommended):** tiles as for Season; the cards stay calm.
- Also on the cards: a line with a leaf and "Vegan", and one to three peppers; visible while scrolling, but each card with a tag gets a line taller.

**Why:** not given. **Undo:** easy, tiles and card markup.

## 3. What do the two styles say in Dutch?

**Decision:** "Makkelijk" and "Uitgebreid" (Roel, 2026-12-23, from the autopilot question).

**Alternatives**
- **Makkelijk / Uitgebreid (chosen):** "Uitgebreid" says how much work it is, clear as the opposite of easy, but a simple steak dinner can be fancy too.
- Makkelijk / Feestelijk (recommended): "Feestelijk" says when you make it: for guests or a special evening.
- Doordeweeks / Speciaal: reads naturally, but the English words would then better be "Weekday" and "Special" too.

**Why:** not given. **Undo:** easy, texts only.
