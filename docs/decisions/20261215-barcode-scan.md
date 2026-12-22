# Barcode scan

Source: the features "Barcode scan", "Who's eating" and "Wording fixes from the wording review", 2026-12-15 to 2026-12-22. Only Roel's decisions are here.

## 1. What should a scan do in the first version?

**Decision:** a timer from a scan, a product recipe filled in (brand and name), the box photo from Open Food Facts, and the ingredients the cook adds, not the box's own list (Roel, 2026-12-15, from the autopilot question).

**Alternatives**
- **Timer, fill a product recipe, box photo, the cook's own ingredients (chosen):** the cook needs the shopping part; the mix is in the box already.
- The box's own ingredient list from Open Food Facts: not chosen.

**Why:** Roel: "the ingredients that I need to add myself, not as much the ingredients that are in the box already (the spices and such)". **Undo:** cheap, each part is separate.

## 2. Where do the ingredients the cook adds to a box come from?

**Decision:** from the product recipe, typed once or pasted from the back of the box; the recipe keeps the barcode (Roel, 2026-12-15, from the autopilot question).

**Alternatives**
- **The product recipe (chosen):** one place, works today, and the shopping list works as usual.
- Also show the free text "preparation" of Open Food Facts in the editor: more to build, often empty.
- Leave it to the AI photo import later.

**Why:** the simplest route that works now. **Undo:** cheap.

## 3. What do devices without the built-in reader get?

**Decision:** the ZXing reader, loaded on demand from rsipe.com, outside the first download, the precache and the 2,900 KiB budget (Roel, 2026-12-15, from the autopilot question).

**Alternatives**
- **ZXing on demand (chosen):** everyone can scan, and the start stays fast.
- Type the number only: people on those browsers type 13 digits.
- Raise the budget to about 3,300 KiB: every install downloads the reader.

**Why:** the cost falls only on the first scan on such a device. **Undo:** cheap.

## 4. Who may change a shared cooking time, and is it named?

**Decision:** anyone changes it, and no name is stored (Roel, 2026-12-15, from the autopilot question).

**Alternatives**
- **Anyone changes, no name (chosen):** no personal data crosses group borders.
- Anyone changes, named "set by Sam": personal data across groups, and it needs a retention rule.
- Only the member who set it.

**Why:** the time is a fact about the box, not about a member. **Undo:** cheap, but times set before have no name.

## 5. What to do with the Open Food Facts allergens?

**Decision:** show them only, marked as not checked (Roel, 2026-12-15, from the autopilot question).

**Alternatives**
- **Show only, "not checked" (chosen):** nothing unchecked feeds a safety warning.
- Pre-fill the labels of the box's ingredient, unverified: a missing entry at Open Food Facts could hide an allergen.
- Leave them out.

**Why:** a missing or wrong entry must never look like "no allergen". **Undo:** cheap.

## 6. Where is the Scan button?

**Decision:** on the Import page, reached by "New" and then "Import", not on the start screen (Roel, 2026-12-16, from the autopilot question about the "Who's eating" button: "Scan button moves to New->Import, people icon goes next to New button on the home page").

**Alternatives**
- **On the Import page (chosen):** the start screen's title line has room for "Who's eating". A scan takes two more taps.
- On the start screen next to "New", as before: the title line wraps on a phone.

**Why:** Roel's pick. **Undo:** easy: one link moves.

## 7. What is a scanned box called?

**Decision:** a product, in both languages (Roel, 2026-12-22, from a note line: the wording review's marks).

**Alternatives**
- **"Product" (chosen, recommended):** the page title says "Product" already, and Dutch shoppers say "pak", not "doos".
- Keep "box" and "doos", the words of the scan design.

**Why:** one word on the scan button and the product page. **Undo:** easy, texts only.
