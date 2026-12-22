# Copy a recipe

Source: project notes, the feature "Copy a recipe with a "based on" link". Dates: 2026-12-22. Only Roel's decisions are here. How it works is in [Copy a recipe](../features/copy-a-recipe.md).

## 1. Which recipes can a member copy?

**Decision:** Recipes of other members (Roel, 2026-12-22, from the autopilot question).

**Alternatives**

- **Recipes of other members (chosen):** an own recipe has variations for a change.
- **Also your own recipes:** a start for a similar dish.

**Why:** the plan asks for it, and an own recipe has variations.

**Undo:** easy, one condition in the menu and one on the server.

## 2. What does the row in the "+" menu say?

**Decision:** "Make my own version", in Dutch "Maak mijn eigen versie" (Roel, 2026-12-22, from the autopilot question).

**Alternatives**

- **"Make my own version" (chosen):** says what you get.
- **"Copy recipe":** shortest, but reads as copying text or a link.
- **"Copy to my recipes":** looks like "Add to my recipes", and takes two lines in Dutch.

**Why:** it says what you get.

**Undo:** easy, two strings.

## 3. Which text goes into the copy of a translated recipe?

**Decision:** The text on screen, so the copy is in the reader's language (Roel, 2026-12-22, from the autopilot question).

**Alternatives**

- **The text on screen (chosen):** a machine translation can hold mistakes.
- **Always the original text:** no translation mistakes, but the member edits a language they may not read well.

**Why:** you edit what you read.

**Undo:** easy for new copies.

## 4. What happens with the recipe's variations?

**Decision:** They are optional, the member picks which come along (Roel, 2026-12-22, from the autopilot question).

**Alternatives**

- **Optional (chosen):** one more step before the editor.
- **All of the author's come along:** no step, but the copy may hold variations nobody wants.

**Why:** Roel: "If we're keeping this separate then I'd prefer to not copy all the variations, instead make them optional".

**Undo:** easy for new copies.

## 5. How do you choose which variations come along?

**Decision:** A dialog after the tap, with a tick box per variation, none ticked (Roel, 2026-12-22, from the autopilot question).

**Alternatives**

- **A dialog with nothing ticked (chosen):** the copy is built once.
- **The same dialog with all ticked:** fewer taps to take all.
- **Tick boxes on the editor's first page:** no dialog, but they clash with edits of the copy.
- **A button to add them later:** no question, but one more action.

**Why:** the copy is built once, before any edit.

**Undo:** easy.

## 6. Does the dish photo come along?

**Decision:** No (Roel, 2026-12-22, from the autopilot question).

**Alternatives**

- **No photo (chosen):** the copy looks unfinished until the member adds one.
- **Copy the photo:** looks finished at once, but the server copies files and two cards show one picture.

**Why:** the photo is the other member's and shows their dish.

**Undo:** medium, the server must then copy the files.

## 7. How does the "Based on" line look?

**Decision:** A pill that opens the original, like the website badge (Roel, 2026-12-22, from the autopilot question).

**Alternatives**

- **A pill (chosen):** easy to tap.
- **Plain grey text:** quieter, but nothing to tap, as the app has no text links.

**Why:** not recorded.

**Undo:** easy, markup only.

## 8. Can the maker of a copy remove the line?

**Decision:** No, it stays (Roel, 2026-12-22, from the autopilot question).

**Alternatives**

- **It stays (chosen):** also on a recipe that changed a lot.
- **Removable in the editor:** for a recipe that changed a lot.

**Why:** the first cook keeps the credit.

**Undo:** easy to allow later.

## 9. What does the share page say about the original?

**Decision:** A link to the original in the app, without the other member's name (Roel, 2026-12-22, from the autopilot question).

**Alternatives**

- **A link without the name (chosen):** Roel: "I don't want the name, but I do want the link to the original in the app."
- **The original's name without a link:** nothing for a visitor to open.
- **With the other member's name:** shows a member's name to anyone with the link.
- **Nothing:** the page does not say the recipe is a copy.

**Why:** not recorded.

**Undo:** easy, the page is drawn at each visit.

## 10. Does a copy follow later changes to the original?

**Decision:** No, a copy is its own recipe: a later variation does not reach it, and no note says the original changed (Roel, 2026-12-22, from the autopilot question).

**Alternatives**

Not recorded, to fill in with Roel.

**Why:** not recorded.

**Undo:** a new feature.
