# Nutrition per recipe

A recipe shows roughly how much energy, protein, carbohydrate and fat one portion has. The values come from the Dutch food table NEVO, linked to the catalogue's ingredients, and from each line's weight. They are rough values, not advice. Decisions: [Nutrition per recipe](../decisions/20261218-nutrition.md).

## What the reader sees

- **Where:** right under the diet and allergen row, on the [recipe page](recipe-page.md), on cooking mode's ingredients screen and, in the [wide layout](wide-layout.md), beside each step ([cooking mode](cooking-mode.md)), on [paper](printing.md) and on the [shared page](share-links.md#the-shared-page-rcode). One shared calculation ([`RecipeNutrition`](#how-a-portion-is-worked-out)) feeds all four, so they agree.
- **In the app** it is one folded line, a button of 44 px at least: "Nutrition per person · about 540 kcal". It opens to protein, carbohydrate and fat and the ingredients that were not counted. An (i) button beside the values (under them where the row is too narrow), 44 x 44 px, opens "Rough values from ingredient tables, not advice." and the source line; it is named "About these values" ("Over deze waarden"). Both buttons say whether they are open (`aria-expanded`) and name the part they open (`aria-controls`). The block is a labelled group.
- **On paper** both lines show as text and the buttons are not printed. **On the shared page** the same (i) shows, as a `<details>` with the (i) as its `<summary>`, so the page needs no script; on paper there the disclosure is forced open and its button hidden.
- **The word in the title** follows the recipe's yield: "per person" for people, "per piece" for pieces, "per tin" for tins ("per persoon", "per stuk", "per vorm" in Dutch).
- **Numbers:** energy in whole kcal; grams to 1 g from 10 g and to 0.1 g below ([`NutritionText`](../../src/RSipe.Lib/Recipes/NutritionText.cs)). Every value says "about".
- **Not counted:** a line with no amount, an ingredient with no NEVO food, or a line in pieces (or with no unit) for an ingredient with no grams per piece adds nothing. The block names those ingredients once: "Not counted: salt, dragon fruit powder". The sum of the other lines still shows. With no countable line only the "Not counted" line shows.
- **Variations and swaps:** the block follows the lines shown, as the label row does. Picking a variation or a swap changes the numbers on the recipe page and in cooking mode. Paper follows the recipe page, except that the Print row prints a swapped recipe's numbers as written ([Printing](printing.md#what-the-member-sees)). The shared page shows the recipe as written.
- **The servings** the reader picks do not change the values: a portion is a portion.

## How a portion is worked out

`RecipeNutrition.Of(lines, yieldAmount, yieldUnit)` adds up the lines as the author wrote them and divides the four sums by the yield. For people that is per person, for pieces per piece (also while the page shows batches), and for tins per tin.

`LineWeight.Grams(line)` gives the grams of one line, or null:

| Unit | Grams |
|---|---|
| g, kg | the amount, or 1,000 times it |
| ml, l, tbsp (15 ml), tsp (5 ml) | the millilitres times the density: the ingredient's grams per US cup over 236.6, else 1 g/ml |
| pinch | 0.5 g, for every ingredient |
| piece, no unit | the amount times the ingredient's grams per piece; null without one |

The spoon sizes and the pinch are RSipe's own data. Grams per piece come from RIVM's Portie-online or are RSipe's own estimates. Grams per cup come from USDA FoodData Central, couscous from Portie-online ([Grams per cup](import-text.md#grams-per-cup)). A few NEVO foods (53, all infant formula and rehydration salts) are stated per 100 ml; RSipe reads them as per 100 g, which counts 1 ml as 1 g.

```mermaid
flowchart LR
    NEVO["NEVO foods<br/>(NevoFoods table)"] -->|"Ingredients.NevoCode"| Line["Recipe line:<br/>IngredientName.Nutrition"]
    Own["Grams per piece,<br/>grams per cup"] --> Line
    Line --> Weight["LineWeight.Grams"]
    Weight --> Sum["RecipeNutrition.Of"]
    Sum --> App["Recipe page,<br/>cooking mode, paper"]
    Sum --> Share["Shared page"]
```

## Where the values come from

- **NEVO 2025/9.0** (RIVM, the Dutch Food Composition Database), licence CC BY 4.0. `Seed/20261218-nevo-foods.csv` holds its 2,328 foods reduced to the code, both names and four values per 100 g: energy (kcal), protein, available carbohydrate and fat. The numbers are NEVO's own; only the decimal comma became a point, and the file uses `|` as NEVO's does. Columns: `nevo_code|name_nl|name_en|kcal|protein_g|carbohydrate_g|fat_g`.
- **The licence** asks for a reference and a mention of changes. Behind the (i) the block says "Source: Dutch Food Composition Database, NEVO-online version 2025/9.0, National Institute for Public Health and the Environment (RIVM). License: CC BY 4.0. Adapted: a selection of the values.", with the licence name as a link, and then names the weights from Portie-online with RIVM's reference for them (in Dutch in both languages) and says that the other weights come from other sources or are estimates. In Dutch the NEVO reference is the one RIVM gives in Dutch. Paper keeps the line as text, so the credit stays on paper. All notices: [Licence notices](licence-notices.md).
- **The links** are in `Seed/20261218-nevo-links.csv` (`name_en,nevo_code,confidence,note`): one row for each of the 224 seed ingredients, 212 of them linked to a NEVO food and 12 left out on purpose (their note starts with `left out:`, for example fish sauce, which NEVO does not hold). How the first links were matched is not recorded; they were checked against the NEVO 2025/9.0 data and fixed in the migration `FixNevoLinks` (below). The confidence column says how sure each match is.
- **The weights per piece** are in `Seed/20261218-grams-per-piece.csv` (`name_en,grams_per_piece,confidence,source`), 80 estimates of the weight of one typical piece. The weights are general knowledge, not NEVO's: no NEVO file holds piece weights.
- **The fixes** are the migration `FixNevoLinks`, from a check of both CSVs against the NEVO data: `Seed/20261218-nevo-link-fixes.csv` (same columns as the links) moves 9 links to a better NEVO food (for example soy sauce from the salty ketjap to plain soy sauce), clears the links of puff pastry and vegan puff pastry (NEVO holds only baked puff pastry), and links thyme to NEVO's average fresh herbs. A row with no code clears the link. `Seed/20261218-grams-per-piece-fixes.csv` changes the weight of 5 ingredients (orange, onion, garlic clove, taco seasoning, lemon). After the fixes, 211 of the 224 ingredients are linked and 13 left out. Nobody checks the CSVs by hand ([record 9](../decisions/20261218-nutrition.md#9-who-checks-the-nevo-links-and-the-weights-per-piece)).
- **The additions** are the migration `AddNevoAdditions`, from a review of the seed against NEVO ([records 10 and 11](../decisions/20261218-nutrition.md#10-which-parts-of-the-nevo-review-of-the-ingredient-seed-are-built)). `Seed/20261219-nevo-additions.csv` (the format of the ingredient seed) holds 49 common foods that NEVO has and the catalogue lacked, such as vegetable oil, pear, lamb and quinoa, with names in both languages, diet, allergens, section and staple. `SwapSeed.InsertIngredients` inserts them like the plant ingredients: a row a member typed with the same name is taken over. With its flag `leaveAdminWork`, a row whose name `RemovedIngredients` holds is skipped, and so is a row with `EditedByAdminAt`, also one that is not verified. `Seed/20261219-nevo-additions-links.csv` links each to a NEVO food (high or medium confidence, no stand-ins); its note also names the evidence for the row's labels, since NEVO holds no allergen data: the food itself, or the ingredients of the NEVO recipe for a compound food. `Seed/20261219-nevo-additions-grams-per-piece.csv` has the 10 weights per piece (estimates, one for each row with plurals). `Seed/20261219-nevo-link-fixes.csv` moves vegetarian mince from a NEVO food with egg white to a vegan one. The picks and their evidence come from a script run over the NEVO files (a food that NEVO recipes use 3 or more times, or an everyday food that ranking misses). The NEVO file is not touched.
- **The Dutch kitchen ingredients** are the migration `AddDutchIngredients` ([Recipe data](recipe-data.md#seed-list)): `Seed/20261222-dutch-links.csv` links the new rows, and `Seed/20261222-dutch-grams-per-piece.csv` and `-dutch-grams-per-cup.csv` give weights to new and older rows, some of them from RIVM's Portie-online 2026/2.1 (CC BY 4.0).
- A seed file never changes once a migration used it (a test pins each one), so a correction is a new seed file with a new migration. The seed leaves the admin's work alone: it skips an ingredient with `EditedByAdminAt` and a name in `RemovedIngredients` ([Migrations](../migrations.md), rule 5).

## Data

```mermaid
erDiagram
    NevoFoods ||--o{ Ingredients : "stands for"
    NevoFoods {
        int Code "NEVO code, the key"
        string NameNl
        string NameEn
        decimal Kcal "per 100 g"
        decimal Protein
        decimal Carbohydrate
        decimal Fat
    }
    Ingredients {
        int NevoCode "empty: not linked"
        decimal GramsPerPiece "empty: unknown"
    }
```

The migration `AddNutrition` adds the table `NevoFoods` and two columns that may be empty, then loads the seed files. It only adds, so the release before it runs on the new schema ([Migrations](../migrations.md)). `Ingredient.Nevo` is always loaded with the ingredient (`AutoInclude`), so every query that loads a recipe's lines has the values.

## How the values travel

- A recipe line's `IngredientName` has an optional `Nutrition` (`IngredientNutrition`): the four values per 100 g, the grams per piece and the grams per cup. It is empty for an ingredient with no NEVO food.
- The recipe call (`GET /api/v1/recipes/{id}`, with its variations and contributed variations) and the swaps call (`GET /api/v1/swaps`, for the ingredient a swap brings in) fill it. The catalogue list for the picker does not.
- The NEVO table stays on the server. The app never downloads it, so the first download does not grow with it.
- An offline copy made before this feature has no `Nutrition`, so the copy format went up (`RecipeCopyStore.Format`): every old copy counts as old and the next sync fetches the recipe again. The admin's changes raise the `ContentStamp` of the recipes that use the ingredient, as a label change does, so a copy reloads then too.

## The first download

The feature adds code to the client (`RecipeNutrition`, `LineWeight`, the block, the admin fields), and the first download has a budget ([Deployment](deployment.md#download-size)); it went up for this feature ([record 12 of Start speed and the start animation](../decisions/20261207-start-speed.md#12-may-the-download-budget-go-up-for-the-nutrition-block)). Two choices keep the growth small: `RecipeNutrition` is a class, because the members a record generates (equality, `ToString`) would add to `RSipe.Lib` and nothing uses them, and `RSipeJsonContext` generates most of its types in `Metadata` mode, the nutrition fields and the admin's ingredient page among them: the client only reads or writes them in small calls, so their fast writer stays out of the first download ([record 14](../decisions/20261207-start-speed.md#14-how-does-main-get-back-under-the-download-budget)). The NEVO table never reaches the client.

## The admin's part

On the [admin ingredients page](admin-ingredients.md) an ingredient has a "Nutrition" part: the NEVO food linked now (name and kcal per 100 g) with a Clear button, a search by Dutch or English name (its button waits for 2 characters), and "Grams per piece". The search is `GET /api/v1/admin/ingredients/nevo?q=` (admin only, 403 for a member): at least 2 characters, up to 20 foods, names that start with the text first. The save carries `nevoCode` and `gramsPerPiece`; a save states the whole ingredient, so an empty value clears it. A code that is not in the table is `UnknownValue` on `nevoCode`; grams of 0 or under, or over 2,000, are `OutOfRange` on `gramsPerPiece`.

## Not here

Health advice or claims, daily-value percentages, other nutrients (saturated fat, sugars, fibre, salt), nutrition on the home page cards, filters by nutrient, the shopping list, cooking losses, and slices per tin.

## Tests

| What | Test |
|---|---|
| Grams of a line, per unit | `LineWeightTests` |
| A portion per person, piece and tin; what is not counted; a swap changes the numbers | `RecipeNutritionTests`, `RecipeSwapsTests` |
| The numbers as text, both languages | `NutritionTextTests` |
| The files, the links of every seed ingredient, the migrations (`AddNutrition`, `FixNevoLinks`) and the admin's work left alone | `NevoSeedTests`, `NutritionMigrationTests` |
| The added foods: names unique, links, weights, the moved mince link, the migration with a typed row, a removed name and the admin's work | `NevoAdditionsTests` |
| The Dutch kitchen ingredients | `DutchIngredientsTests` |
| Search, link, clear and the rules; the values in the recipe and swaps calls | `IngredientNutritionApiTests` |
| The shared page agrees with the app's calculation, both languages, and hides the note and the source behind the (i) | `SharePageNutritionTests` |
| The fold's and the (i)'s markup, the 44 px targets, paper | `NutritionBlockMarkupTests` |

## Files

- `src/RSipe.Lib/Recipes/IngredientNutrition.cs`, `LineWeight.cs`, `RecipeNutrition.cs`, `NutritionText.cs`, `IngredientName.cs`
- `src/RSipe.Lib/Ingredients/NevoFoodInfo.cs`, `AdminIngredient.cs`, `IngredientAdminSave.cs`, `IngredientAdminRules.cs`, `IngredientAdminPaths.cs`
- `src/RSipe.DAL/Entities/NevoFood.cs`, `Ingredient.cs`; `Seed/NevoFoodSeed.cs`, `NevoLinkSeed.cs`, `GramsPerPieceSeed.cs` and the five `20261218-*.csv` files (three first files, two fixes), the four `20261219-*.csv` files of the additions and the `20261222-dutch-*.csv` files; `SwapSeed.cs` (`InsertIngredients`); `Migrations/*_AddNutrition.cs`, `*_FixNevoLinks.cs`, `*_AddNevoAdditions.cs`, `*_AddDutchIngredients.cs`
- `src/RSipe.App/Ingredients/IngredientAdminOrchestrator.cs`, `IngredientAdminEndpoints.cs`; `Recipes/RecipeMapping.cs`; `Swaps/SwapOrchestrator.cs`; `Sharing/SharePageRenderer.cs`, `SharePageText.cs`; `wwwroot/css/share.css`
- `src/RSipe.Client/Components/NutritionBlock.razor`, `InfoButton.razor`, `IngredientAdminFields.razor`, `CookingIngredients.razor`; `Pages/RecipePage.razor`; `Services/IngredientDraft.cs`, `IngredientAdminApi.cs`, `RecipeCopyStore.cs` (the format); `Resources/FoodStrings*.resx`, `IngredientStrings*.resx`; `wwwroot/css/search-and-recipe-page.css`, `variations-and-food-rules.css`, `editor-fields-and-notices.css` (`.info-button`), `print.css`
