# Swaps

The catalogue knows what can take the place of an ingredient: butter by plant butter, an egg by 45 ml aquafaba. A member whose [food rules](food-rules.md) avoid butter sees a recipe with the swap already made, marked with a star. "Make it vegan", reached from the diet and allergen pills of the recipe page, builds a [variation](variations.md) from the same swaps and names the ingredients that have none. The admin keeps the swaps on a page of its own. Decisions: [Swaps from the catalogue](../decisions/20261215-swaps.md).

```mermaid
flowchart TD
    Seed["Seed: plant ingredients and swaps<br/>(one migration)"] --> Table[("IngredientSwaps")]
    Admin["Admin page /app/swaps"] -->|"add, change, remove, move"| Table
    Table -->|"GET /api/v1/swaps"| Store["SwapStore (memory)"]
    Store --> Auto["RecipeSwaps.Apply<br/>recipe page and cooking mode"]
    Store --> Make["MakeVariation.Build<br/>the Make it pages"]
    Table -->|"SQL, per list call"| List["Recipe list: Fits with swaps, fits=1"]
    Rules["Merged food rules"] --> Auto
    Rules --> List
```

## What a member sees

- **A swapped line** shows the new amount and ingredient with a star after it. The star is a button of 44 px with the hidden words "{ingredient}: changed from the original recipe" (in cooking mode it stands outside the tick box's label); a tap shows "Original: 100 g butter" under it, scaled to the servings. The line is no longer struck through. A line that no swap fits keeps its warning.
- **The rule block** says "Swapped: butter → plant butter (milk)" for each swap, with one button, "Show without swaps", or "Show swaps" when they are off; a press keeps the focus and is said ("The swaps are off.", "The swaps are on."). It starts open while a swap is made or turned off.
- **Steps** name the new ingredient as a variation does (swap colour, dotted underline, hidden "(instead of …)"), and the amounts in steps follow the new lines. The swap's tip shows under the first step that names the new ingredient: "Tip for plant butter: …". The tip is in the app's language; the words in the step follow [the step's text](translations.md#ingredient-lines).
- **Cooking mode** swaps the same way.
- **Show without swaps**, on the recipe page and in cooking mode, drops the swaps and keeps the variation shown (`FoodRulesStore.SwapsTurnedOff`, apart from the pick of the original, so a fitting variation still opens on the recipe page). "Show swaps", or a pick of a variation on the recipe page, turns them on again.
- **Which variation:** a fitting variation still opens first, the author's before a [contributed](contributed-variations.md) one ([Food rules](food-rules.md#what-the-member-sees)); the swaps then replace each line still avoided in what is shown: the original, that variation, one picked by hand, and its added lines (`RecipeSwaps`).
- **"Original" in the variation picker** shows the recipe as written, with its warnings, kept for that recipe until the member picks a variation or "Show swaps", opens or saves the food rules, changes who's eating, or the session ends (`FoodRulesStore.PickedOriginal`).
- **Print and the share page** show the recipe as written. The Print row draws the page without swaps (`RecipePage.Actions.cs`), and the share page has no member. The browser's own print (Ctrl+P) keeps the swaps ([Printing](printing.md#what-the-member-sees)).
- **The shopping list** follows the swaps: "Add to shopping list" keeps the shown variation and whether the swaps were on, and the list sums the swapped lines ([Shopping list amounts](shopping-list-amounts.md#variations-and-swaps)).
- **The recipe list** says "Fits with swaps" instead of "Breaks your food rules" when no variation opens and every breaking line of the recipe as written has a fitting swap. The "Fits my food rules" filter keeps those recipes. No swap makes a recipe less spicy: above the [spice limit](highest-spice-level.md#the-list) the food rules give no "Fits with swaps", and the card says "Too spicy" when the swaps leave no avoided line. A recipe that opens in a variation says "Fits with a variation", "Too spicy" or "Breaks your food rules" ([Food rules](food-rules.md#what-the-member-sees)). The [diet and allergen filters](diet-and-allergen-filters.md#the-mark-on-the-card) add "Fits" marks of their own.
- **Make it vegan, vegetarian, dairy free, gluten free:** the pills under Start are the way in ([record 5](../decisions/20261215-swaps.md#5-how-does-the-recipe-page-reach-make-it-without-four-buttons)). A pill whose code the recipe offers is a button with a chevron and the accent edge: the diet pill (Vegetarian, Pescatarian or Not vegetarian) leads to Make it vegan and Make it vegetarian, Milk to Make it dairy free, Gluten to Make it gluten free (`MakeVariation.ForDiet`, `ForAllergen`). A tap opens a popup under the row of pills (`MakeItPill`, the More menu's look, as wide as the "+" and More menus at 15rem, at the left of the row so a pill near the right edge on a 320 px screen keeps it in the window) with a link for each offered code and its icon. Every other pill is plain text. A code is offered when the catalogue labels say a line of the recipe breaks it and no variation with that code exists, the author's or a contributed one the reader can see (for the recipe's author, only one that needs no update; `MakeVariation.OfferedToReaders`), so an option that was made is gone. The pills follow the picked variation, the offer follows the recipe as written: while a variation without milk is shown, there is no Milk pill, and Original is one tap away. When the page loads, a ring pulses twice around each tappable pill (1.5 s), then stops; with reduced motion there is no pulse, and the chevron and edge stay ([Motion](motion.md)). A link opens the editor's variations part for the author, for anyone else on a published recipe the page that adds a contributed variation, with `?make=vegan` in the address; it replaces the popup's history entry, so Back from that page comes back to the recipe. The variation has the code's name, one Replace change for each breaking line that has a fitting swap (the swap's tip is the line's note when the line has none), and a notice names each ingredient with no swap. Nothing is saved until the member saves, and the usual coverage and limit checks run then. `MakeItNotice` has an always-present status region; on `ContributedVariationPage` it sits outside the draft-loading conditionals, above the editor.

## How a swap is picked

- **Fits:** a swap fits when its new ingredient passes the same rules as any ingredient (`FoodRuleCheck`): not avoided by name, no avoided allergen, not above the diet, and with the labels the rules need (an ingredient with no label for a rule is a Check, which never fits). So a swap has no "for vegan" tag: the labels decide.
- **Order:** the swaps of one ingredient are in a preference order, and the first that fits wins (`SwapPick.For`). The automatic swaps use the member's merged rules (their own and the part of the others [eating](whos-eating.md)); "Make it" uses the rules of its code (vegan or vegetarian diet, milk or gluten).
- **Amount:** new amount = amount × factor, in the swap's unit when it has one (an egg becomes ml of aquafaba), else in the line's unit. A line with no amount stays without. Scaling and batches work on the new line. The new line takes the new ingredient's shop section, staple flag and pack size from the swap (`ToSection`, `ToIsStaple`, `ToPack`, read from the catalogue by the API), so the [shopping list amounts](shopping-list-amounts.md#variations-and-swaps) sorts and packs it like any other line.
- **Which lines:** `RecipeSwaps.Apply` adds a Replace change for each base line the variation leaves alone, swaps the new line inside a Replace or Add change of the variation, and leaves a left-out line out. It runs the result through the variation code, so step names, cuts and amounts follow the variation rules.

## Data and API

One migration, `AddIngredientSwaps`, adds the table `IngredientSwaps` and rows to `Ingredients`, and changes no column: the release before it keeps working ([Migrations](../migrations.md)). The seed files never change: `20261215-plant-ingredients.csv` (18 plant ingredients with labels) and `20261215-swaps.csv`, pinned by their SHA-256 in `SwapSeedTests`. The seed loads once. A plant ingredient that a member typed already (an unverified row with the same name) takes the seed's labels, and its name in the other language is replaced by the seed's (even a name the member typed differently) unless another row holds the seed's name, so the unique names never stop the migration. When two typed rows each hold one name of the same ingredient, the one with the English name is the one the swaps use, and both take the labels. After that the table is the admin's, so a later seed is a migration that adds rows and never overwrites an edit. The migration `AddPlantPackSizes` gives 13 of the 18 plant ingredients a pack size for the [shopping list amounts](shopping-list-amounts.md#packs) from `20261217-plant-pack-sizes.csv` (same format as the first pack-size file, in [Recipe data](recipe-data.md)); the other five (aquafaba, smoked tofu, vegan grated cheese, vegan sausage, egg-free lasagne sheet) had no matching product in the dataset and show no packs.

| Column | Meaning |
|---|---|
| `FromIngredientId`, `ToIngredientId` | The pair, unique together; two foreign keys with restrict, so an ingredient with a swap cannot be deleted; a check that they differ |
| `Factor`, `Unit` | The new amount is the amount times the factor, in the unit (empty: the line's own) |
| `TipNl`, `TipEn` | An optional tip, at most 200 characters each, with no [link, email address or phone number](recipe-api.md#links-contact-details-and-invisible-characters) |
| `Position` | The place among the swaps of the same `FromIngredientId`, from 0 with no gap |

| Call | Who | Does |
|---|---|---|
| `GET /api/v1/swaps` | every member | all swaps by ingredient, each ingredient's in order, with both ingredients' names and labels, and the new ingredient's shop section, staple flag and pack size (`toSection`, `toIsStaple`, `toPack`) |
| `POST /api/v1/swaps` | admin | adds one at the end |
| `PUT /api/v1/swaps/{id}` | admin | changes the factor, unit and tips |
| `DELETE /api/v1/swaps/{id}` | admin | removes it and closes the gap |
| `POST /api/v1/swaps/{id}/up`, `/down` | admin | moves it one place |

When the admin [removes an ingredient](admin-ingredients.md#what-a-remove-moves), its swaps move to the replacement, behind the replacement's own; a duplicate, a swap of the replacement with itself and every swap with an unchecked replacement are dropped. A member who is not the admin gets 403 on the four calls that change. A save is refused with 400 when the ingredients are the same or not checked catalogue ingredients (`LabelsVerified`), the pair has a swap, the factor is outside 0.01 to 100, the unit is unknown, a tip is over 200 characters or a tip holds contact details (`SwapRules`). The swaps page checks the tips first and names the bit to take out. A refusal is logged with the rule's name only.

## The admin page

`/app/swaps`, linked from the account page for the admin only. An (i) beside the title says what a swap is and which one is used ([Short texts and the info button](info-button.md)). Swaps are grouped by the ingredient they replace, each with its factor, unit, tips and buttons to move it up or down, edit it (in a [sheet](sheets.md)) and remove it (a question asks first). The add form picks both ingredients from the catalogue's checked ingredients (a typed ingredient has no labels and could never fit). Every change loads the list again and puts it in `SwapStore`. A refusal or failure of the add form shows under the form; one of a change, move or remove shows under that swap, next to the pressed button. A hidden status region says an add, save, remove or move ("{to} is now number 2 of 3 for {from}."). The focus goes to what took the place of the button that was pressed, at both widths ([record 15 of Admin ingredients](../decisions/20261218-admin-ingredients.md#15-where-does-the-focus-go-on-a-phone-after-the-admins-actions)): Edit moves it to the edit form (a group named "Edit the swap {to} for {from}", `tabindex="-1"`) and Save back to that swap's Edit; a confirmed remove moves it to the next swap's Edit in the order on the page, else the one before, else the page title (`tabindex="-1"`), and to that swap's edit form when it is open; Move up and Move down keep it on the arrow that was pressed, now in the swap's new place, or on the other arrow when the pressed one is off at the end of its group. A form that the admin opened while a call ran stays open and keeps the focus. Each swap's row has `@key` of its id, so the references the page keeps to its buttons follow the swap when the order changes. On a wide window (840 x 480 px or more) the add form is the left column (a third, in view while the page scrolls) and the groups the right one, each swap's text and buttons on one line ([Wide layout](wide-layout.md#admin-pages)).

## On the device

`SwapStore` loads the list once per app start, on the first page that needs it (the recipe page, cooking mode, the shopping list, the Make it pages, the admin page), and the page draws again when it arrives. It is in memory only. Offline there are no food rules in memory either ([Food rules](food-rules-details.md#privacy)), so nothing is swapped, and the Make it pages need the API anyway. A failed load means no swaps: when the member has avoid rules or [guests](guest-rules.md) are checked, the notice under `FoodRulesNotice` says "Avoided ingredients are not swapped: the swaps could not be loaded" with "Try again", and it loads again by itself when the API answers again. A change of the admin's own (`SwapStore.Set`) replaces what was loaded.

## Privacy

The swaps are catalogue data every member may read. Which swaps a member's rules cause is worked out on the device from the rules in memory. The recipe list's mark and filter are worked out on the server as the food rules' are (`RuleLookup`): the member's rules are read for that call, and no rule, swap or result is logged or put in a span.

## The recipe list

`RuleLookup` reads, with the rules, the ids of the ingredients that have a swap whose new ingredient passes the rules (one query, empty when the member has no avoid rule). A recipe line breaks the rules (`Breaks`); `BreaksWithoutSwap` adds "and no fitting swap". In the list query, `FitsWithSwaps` is true when some line breaks and none is left without a swap. When the recipe page opens a fitting variation, the mark follows that variation instead ([The list's marks](food-rules-details.md#the-lists-marks)): swaps count on the variation's lines, and `FitsWithSwaps` is false. `fits=1` leaves out the recipes that break and fit neither way.

## Tests

`tests/RSipe.Lib.Tests/Swaps/RecipeSwapsTests.cs` (pick, amount, overlay on variations, tips, Make it builder, offer and pill map, rules), `tests/RSipe.App.Tests/SwapApiTests.cs`, `SwapSeedTests.cs`, `SwapMigrationTests.cs`, `SwapListTests.cs`, `VariationFitListTests.cs`, `SwapStoreTests.cs`, `MakeItOfferTests.cs` (who gets which Make it option, and its address).

## Files

- `src/RSipe.Lib/Swaps/`, `src/RSipe.Lib/Recipes/AppliedLine.cs`, `AppliedRecipe.cs`, `LineSwap.cs`, `RecipeVariations.cs` (`ApplyChanges`), `RecipeSummary.cs` (`FitsWithSwaps`), `src/RSipe.Lib/RSipeJsonContext.cs`
- `src/RSipe.DAL/Entities/IngredientSwap.cs`, `RSipeDbContext.cs`, `Seed/SwapSeed*.cs`, `Seed/20261215-*.csv`, `Migrations/20261215174857_AddIngredientSwaps.cs`, `Seed/20261217-plant-pack-sizes.csv`, `Seed/PackSizeSeed.cs`, `Migrations/20261217222704_AddPlantPackSizes.cs`
- `src/RSipe.App/Swaps/`, `src/RSipe.App/Food/RuleLookup.cs`, `src/RSipe.App/Recipes/RecipeOrchestrator.List.cs`, `RecipeOrchestrator.Fit.cs`, `src/RSipe.Lib/Food/FitVariation.cs`, `FitCandidate.cs`
- `src/RSipe.Client/Services/SwapApi.cs`, `SwapStore.cs`, `SwapView.cs`, `MakeIt.cs`, `ContributedDraft.cs`
- `src/RSipe.Client/Pages/SwapsPage.razor`, `RecipePage.*`, `CookingPage.*`, `ContributedVariationPage.razor`, `Editor/EditIngredients.razor`, `AccountPage.razor`
- `src/RSipe.Client/Components/LineMark.razor`, `SwapTip.razor`, `SwapFields.razor`, `MakeItPill.razor`, `MakeItOffer.cs`, `RecipeLabelRow.razor`, `MakeItNotice.razor`, `FoodRuleBlock.razor`, `StepList.razor`, `CookingStepBody.razor`, `CookingIngredients.razor`, `RecipeCardList.razor`, `RecipeCardMarks.razor`
- `src/RSipe.Client/Resources/FoodStrings*.resx`, `src/RSipe.Client/wwwroot/css/variations-and-food-rules.css`
