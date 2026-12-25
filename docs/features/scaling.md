# Scaling and amounts in steps

The recipe page scales the amounts to another yield, and a step shows the amount of an ingredient where it names it. Both follow the servings picked on the page and in [cooking mode](cooking-mode.md).

## Scaling

The stepper (−, a number, +) works in the yield's own unit, from 1 to 1000, for people and tins; a recipe in pieces counts [batches](#batches). A screen reader hears − and + with the unit ("Fewer people", "More tins"), or as "Fewer batches" and "More batches". Each amount is multiplied by the new yield ÷ the recipe's yield and rounded by `Scaling` in `RSipe.Lib`:

| Unit | Rounded to |
|---|---|
| g, ml | 0.5 below 10; 1 from 10 to 100; 5 above 100 (150 g × 1.5 = 225 g) |
| kg, l | 0.05 |
| tablespoon, teaspoon, pinch, pieces, no unit | a quarter, shown as ¼ ½ ¾ (3 tbsp × 1.5 = 4½ tbsp) |

An amount above zero never rounds to zero: it shows the smallest step of its unit. Lines marked "don't scale" and lines without an amount stay as written. At the recipe's own yield the page shows the author's amounts. The steps keep their own text, except for the [amounts in brackets](#amounts-in-steps), which follow the servings. While scaled, a line under the stepper says both numbers ("6 people, scaled from 4 people"), with a "Back to 4" button beside it. The line is a status region, so a screen reader hears each new number. A step back to the recipe's own number is said too, as hidden text ("4 people"). The ready-in time doesn't change.

### Batches

A recipe whose yield is in pieces ("25 pieces") counts batches instead: the yield the author wrote is one batch (`ServingRules.InBatches`, `RSipe.Lib`). The stepper on the recipe page and on the [shopping list](shopping-list.md) goes ½, 1, 2, 3 … batches, and the words after it show the pieces: "Makes − 2 + batches · 50 pieces", "Makes − ½ + batch · about 12 pieces". Recipes for people and for tins keep the stepper above. The editor, the database and the API don't change: the yield stays a whole number of pieces.

```mermaid
flowchart LR
    stepper["Stepper: ½, 1, 2 … batches"] --> servings["Servings in pieces: 12.5, 25, 50 …"]
    typed["Typed: ½, 0,5, 1.5, 26 …"] --> fit["ServingRules.Fit: the nearest batch value"]
    kept["A value kept on the phone"] --> fit
    fit --> servings
    servings --> scale["Scaling.Scale(line, yield, unit, servings)"]
    scale --> whole{"Whole batches, 2 or more?"}
    whole -- yes --> exact["The author's amount × batches, no rounding"]
    whole -- no --> round["Rounded per unit, as above"]
```

- **Batch values:** ½, then the whole numbers 1, 2, 3 … up to the largest n with n × yield ≤ 1000 pieces. A recipe of more than 500 pieces has ½ and 1 only. − at ½ and + at the largest value are disabled.
- **Whole batches are exact:** 113 g for 2 batches is 226 g, not the 225 g the rounding gives, so a pack of 8 g vanilla sugar becomes 16 g, then 24 g. Half a batch rounds per unit as above (8 g → 4 g, 113 g → 57 g, 1 egg → ½). "Don't scale" lines stay as written.
- **Servings** stay counted in pieces everywhere (`decimal`): 2 batches of 25 are 50, half a batch is 12.5. Half a batch of an odd yield shows "about 12 pieces" (rounded down), and no piece count when it is under 1 piece (half a batch of 1 piece).
- **Typing** in the field (a text field with a decimal keyboard) takes "½", "0,5", "0.5", "1½" or a whole number. A value between batch values goes to the nearest one, a half going up (1.5 → 2), and anything below 0.75 goes to ½; a value past the end goes to the end (`ServingRules.Fit`).
- **Kept values:** a shopping list entry or a cooking place from before batches may hold a value off the batch values (26 pieces for a yield of 25). It shows and sums as the nearest batch value (1 batch) and is written back at its next change.
- **Texts:** "2 batches (50 pieces), scaled from 1 batch. Back to 1 batch", "The amounts in brackets are for 2 batches. The rest is written for 1 batch.", print "For 2 batches (50 pieces), scaled from 1 batch (25 pieces)", and the shopping list's lines in batches. "Batch" is also the Dutch word ("1 batch · 25 stuks").

Amounts use the number format of their language: "1,5" in Dutch, "1.5" in English (`AmountText`). The editor reads "1,5", "1.5", "½", "1½" and "1 1/2". Units are el and tl in Dutch, tbsp and tsp in English. An ingredient shows its name in that language, else the other one. That language is the app's, but in a recipe's own lines and steps it is the text's ([Translations](translations.md#ingredient-lines)). With a plural in the catalogue it shows the plural for a counted amount other than 1 and for any weight or volume: "1 onion", "1½ onions", "500 g potatoes" (`IngredientText`).

## Amounts in steps

A cook who reads "Snijd de ui en de knoflook fijn" should not have to look back at the ingredient list. Where a step names an ingredient for the first time in the recipe, the step shows its amount right after the name: "snijd de ui (**1½**) en de knoflook (**3 + 1½**) fijn". Nothing is stored: the step text stays as the author wrote it, and the brackets are computed when a step shows. There is no migration and no API change.

```mermaid
sequenceDiagram
    participant Page as RecipePage or CookingPage
    participant Amounts as StepAmounts (RSipe.Lib)
    participant Mentions as IngredientMentions
    participant Text as StepText
    Page->>Amounts: Of(step texts in numbered order, ingredient lines), each time the lines are worked out
    Amounts->>Mentions: Find(step text), for each step
    Mentions-->>Amounts: mentions (start, length, ingredient key)
    Amounts-->>Page: pieces per step: text, then the lines whose amounts follow it
    Page->>Text: pieces, the recipe's yield, the servings
    Text->>Text: Scaling.Scale(line), RecipeText.Amount: "1½", "3 + 1½"
    Text-->>Page: text, " (", bold amount, ")"
```

- **First mention only.** The steps are read in the order the page numbers them (prep steps first in the prep-first layout, as `CookingSteps` orders them). The first step that names an ingredient shows its amount; later mentions, in the same step or a later one, show the text as written. So "the rest of the butter" is never read as a second full amount. An ingredient first named in a cook step shows its amount there.
- **Several lines.** An ingredient on several lines (one catalogue ingredient, such as garlic in two sections) shows the amount of each line in the ingredient list's order, joined by " + ": "(3 + 1½)", "(50 g + 1 el)". It is not added up: a total is wrong when the step uses one portion. A line without an amount adds nothing. An ingredient with no amount at all shows no brackets, and its first mention is used up.
- **Look.** The amount and unit are those of the ingredient list (`RecipeText.Amount`: the app's number format and units, also inside a step written in the other language), in bold (`strong.step-amount`, not the list's `amount` class, which is a column of fixed width), with the step's own colour for the brackets. The brackets are elements of their own: the step text is still encoded text with its line breaks (`white-space: pre-line`), and nothing in it becomes markup. Removing the brackets gives the step's text back exactly (`StepAmountsTests`): the stored text, or in a variation its swapped and cut text. A screen reader reads the amount in place.
- **Scaling.** The amounts follow the servings stepper on the recipe page, and the servings picked for cooking mode, through `Scaling.Scale(line, …)` (also in [batches](#batches)): a "don't scale" line stays as written. A change of servings scales the lines again; the matching runs only when the lines are worked out again: at a load, a pick of a variation, new food rules or swaps, a switch between translation and original, and around a print of a swapped recipe. While scaled, the note above the steps says "The amounts in brackets are for 6 people. The rest is written for 4 people.", or, when no step shows an amount, "The steps are written for 4 people."
- **Where.** The recipe page (also under its "Prep ahead" tab, [Prep ahead](prep-ahead.md): the same `StepList` and amounts), the printed page (the same `StepList`) and the step screen of [cooking mode](cooking-mode.md). Not in the editor, which shows the raw text, and not in cooking mode's "All steps" rows, which are a label.
- **Where it can be wrong.** Names of both languages count, and a name that is also another word counts too: "butter the tin" shows the amount of the butter there, at its first mention. The author can reword the step. A number the author wrote before the name ("2 uien") is followed by the amount as well: "2 uien (2)".

## Files

- The amounts in steps: `src/RSipe.Lib/Recipes/StepAmounts.cs`, `StepPiece.cs`; `src/RSipe.Client/Components/StepText.razor`, `StepList.razor`. `IngredientMentions.cs` finds the names, see [Ingredient coverage](ingredient-coverage.md#files)
- `tests/RSipe.Lib.Tests/Recipes/` (`StepAmountsTests`, `ScalingTests`, `ServingRulesTests`), `tests/RSipe.App.Tests/RecipeTextBatchTests.cs`
