# Wide layout

Source: the feature "Browser and tablet view", on 2026-12-18. Only Roel's decisions are here. The page that describes the result is [Wide layout](../features/wide-layout.md).

## 1. Which screens get a wide layout?

**Decision:** the recipe page, cooking mode, and Home with Find (Roel, 2026-12-18).

**Alternatives**
- **Recipe page, cooking mode, Home and Find (chosen):** the recipe page has the ingredients left and the steps right, cooking mode has the ingredients beside the current step, and Home and Find show the recipe cards in a grid. Every other page keeps the 640 px column.
- Also the week plan and the shopping list: they read well as lists, so they wait for a later change.

**Why:** these screens waste most of a wide screen, and cooking mode makes the cook swipe between ingredients and steps. **Replaces** [record 2 of Start speed and the start animation](20261207-start-speed.md#2-how-are-the-app-pages-laid-out-on-a-wide-screen) for these pages. **Undo:** easy, it is CSS and two wrapper elements.

## 2. From what screen size does the wide layout start?

**Decision:** a window at least 840 px wide and 480 px tall (Roel, 2026-12-18).

**Alternatives**
- **840 px wide and 480 px tall (chosen):** Android's "expanded" width. A phone turned sideways is too low (under 480 px) and keeps the phone layout. One breakpoint.
- 600 px wide: a portrait tablet gets two columns too, and the ingredients column is about 200 px.
- Two steps, 600 px for the Home grid and 840 px for the two columns: the best fit, with twice the layouts to check.

**Why:** one number, and room for two columns. **Undo:** change one number in `css/wide-layout.css`.

## 3. How is a foldable handled?

**Decision:** by window size only (Roel, 2026-12-18).

**Alternatives**
- **Size only (chosen):** folded gets the phone layout, unfolded gets what its size gets, live on fold and unfold. No extra code.
- Split at the hinge with the Viewport Segments API: Chrome and Edge 138 and later only, not Firefox, and it needs a real foldable to test.
- Leave foldables out: the layout would still follow their size, but nobody would check it.

**Why:** no code beyond the media query. **Undo:** easy.

## 4. Does the top bar change on a wide screen?

**Decision:** no, it stays as it is (Roel, 2026-12-18).

**Alternatives**
- **Keep it (chosen):** the logo and three buttons.
- A side bar with Home, Find, Week plan, Shopping list and Settings: a second navigation to build and keep working with Back.
- Words next to the icons.

**Why:** there are only three top-level buttons. **Undo:** nothing to undo.

## 5. Is there a real tablet or foldable to check on?

**Decision:** yes, an Android tablet (Roel, 2026-12-18).

**Alternatives**
- **An Android tablet (chosen):** browser checks as planned, plus a short check list in the pull request for Roel to try after the merge.
- Browser sizes only.
- A foldable.

**Why:** a real device in the kitchen shows what a window size cannot, such as touch and the swipe hint. **Undo:** drop the check list.
