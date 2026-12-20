# Nutrition per recipe

Source: the feature "Nutritional info per recipe" (records 1 to 8) and "NEVO seed fixes" (record 9), on 2026-12-18, "NEVO review of the ingredient seed" (records 10 and 11), on 2026-12-19, and "Recipe page: info icon, wide-screen steps, Add a variation, Make it vegan width" (records 12 and 13), on 2026-12-20. Only Roel's decisions are here.

## 1. Where do the nutrition values of the ingredients come from?

**Decision:** the NEVO table of RIVM, the Dutch one (Roel, 2026-12-18, from the autopilot question).

**Alternatives**
- **NEVO (chosen):** 2,328 Dutch foods with Dutch and English names, free to use with a source line.
- CIQUAL (French): open licence, but no Dutch names, so matching is more work.
- USDA (US): public domain, has piece weights, but US foods match Dutch products less well.
- The admin types the values: no outside table, most work for the admin.

**Why:** Dutch foods, Dutch and English names, free. **Undo:** a new import and seed, medium.

## 2. Which values does a recipe show per portion?

**Decision:** energy plus protein, carbohydrate and fat (Roel, 2026-12-18, from the autopilot question).

**Alternatives**
- **Energy and the 3 main nutrients (chosen):** short on a phone.
- The EU label's 8 values: more complete, a longer block.
- The 4 values, the rest behind "More": one more button.
- Energy only: the smallest block.

**Why:** short on a phone, and what most recipe sites show. **Undo:** easy, the data holds only these 4 values.

## 3. What is a portion for a recipe in tins or in pieces?

**Decision:** per piece for pieces, and per whole tin for tins (Roel, 2026-12-18, from the autopilot question).

**Alternatives**
- **Per piece, and per whole tin (chosen):** the title says which.
- The author sets the slices per tin: a new editor field, values per slice.
- Tins show the whole recipe.

**Why:** RSipe does not know how many slices a tin gives. **Undo:** easy.

## 4. What does the block do with lines it cannot count?

**Decision:** show the sum of the lines it can count and name the rest (Roel, 2026-12-18, from the autopilot question).

**Alternatives**
- **Show the sum, name the rest (chosen):** "Not counted: salt, dragon fruit powder".
- Hide the numbers until every line is known: many recipes would show nothing.
- Show the numbers only above 90% of the known weight: a rule readers do not see.

**Why:** honest, and it nearly always shows something, like "Not known yet" on the labels. **Undo:** easy.

## 5. Where does the nutrition block show?

**Decision:** on the same four places as the diet and allergen row (Roel, 2026-12-18, from the autopilot question).

**Alternatives**
- **The recipe page, cooking mode's ingredients screen, paper and the shared page (chosen):** one shared calculation.
- The recipe page and paper only.
- The recipe page only.

**Why:** the four places agree. **Undo:** easy.

## 6. How do ingredients that members add get values?

**Decision:** the admin links a NEVO food and sets the grams per piece on the ingredients page (Roel, 2026-12-18, from the autopilot question).

**Alternatives**
- **The admin links them (chosen):** search the NEVO table by name, pick one.
- Seed only for now: member-added ingredients stay "Not counted".

**Why:** otherwise they stay "Not counted" for good. **Undo:** easy.

## 7. Where do the weights per piece come from?

**Decision:** Claude estimates them and Roel checks them after the merge (Roel, 2026-12-18, from the autopilot question).

**Alternatives**
- **Claude estimates, Roel checks (chosen):** a CSV of common average weights, checked like the allergen labels.
- From the USDA table: US sizes and a second source to match.
- Pieces are not counted: many recipes would have a gap (eggs, onions).

**Why:** one source, quick, checked like the allergen labels. **Undo:** replace the CSV with a new seed.

**Replaced by** [record 9](#9-who-checks-the-nevo-links-and-the-weights-per-piece) (2026-12-18): Roel does not check by hand.

## 8. How does the block look on the recipe page?

**Decision:** folded, with the kcal in the title line (Roel, 2026-12-18, from the autopilot question).

**Alternatives**
- **Folded, "Nutrition per person · about 540 kcal" (chosen):** opens to the rest.
- Always open: everything at a glance, a longer page.

**Why:** keeps the page short on a phone. **Undo:** easy.

## 9. Who checks the NEVO links and the weights per piece?

**Decision:** nobody by hand: Claude checks the links against the NEVO data and fixes what it finds (Roel, 2026-12-18, from a note line).

**Alternatives**
- **Claude checks against NEVO, no hand check (chosen):** a link changes only when a NEVO name equals the seed's Dutch name or the food type was wrong; two of the changed links are low-confidence stand-ins (thyme, rice noodles). Weights rest on general knowledge: their source column says "estimate".
- Roel checks both CSVs after the merge ([record 7](#7-where-do-the-weights-per-piece-come-from)): slow for 304 rows.

**Why:** a check of 304 rows by hand is not worth Roel's time. **Undo:** easy, a new seed and migration.

**Replaces** the checking part of [record 7](#7-where-do-the-weights-per-piece-come-from).

## 10. Which parts of the NEVO review of the ingredient seed are built?

**Decision:** fix the wrong NEVO links and add common foods (Roel, 2026-12-19, from the autopilot question).

**Alternatives**
- **Fix links and add common foods (chosen):** vegetarian mince moves to a vegan NEVO food; foods such as vegetable oil, pear and lamb get rows with labels and a link.
- Also NEVO synonyms as search words: the picker and recipe search would read short words, which is more code for a small gain.
- Also rename seed rows to NEVO wording: NEVO writes table names ("Kool bloem- rauw"), which read worse.

**Why:** the links give wrong values, and missing foods have no labels or nutrition. NEVO holds no allergen data, so no label changes. **Undo:** easy, a later seed file.

## 11. How many common foods are added to the seed?

**Decision:** about 50 (Roel, 2026-12-19, from the autopilot question).

**Alternatives**
- **About 50 (chosen):** foods that 3 or more NEVO recipes use, plus everyday foods that ranking misses.
- About 25: only the top of the ranking.
- About 90: every candidate.

**Why:** covers the clear gaps in one batch. **Undo:** the admin removes rows; a later file adds more.

## 12. Where does the (i) of the nutrition block sit?

**Decision:** in the open block, beside the values; the folded line stays one button (Roel, 2026-12-20, from the autopilot question).

**Alternatives**
- **In the open block beside the values (chosen):** the folded line stays one button; the (i) shows only when the block is open.
- On the folded line beside the open arrow: always seen, but two buttons on one line.

**Why:** the values are what the reader looks at; the note and the source are for those who ask. **Undo:** easy, client only.

## 13. Which places get the (i)?

**Decision:** the app and the shared page; paper keeps both lines as text (Roel, 2026-12-20, from the autopilot question).

**Alternatives**
- **App and shared page, paper keeps the text (chosen):** the CC BY 4.0 credit stays on paper.
- Only the app: the shared page keeps the long line.
- Everywhere, also paper: no credit on paper, which the licence asks for.

**Why:** the credit stays reachable everywhere the values show, and on paper as text. **Undo:** easy.
