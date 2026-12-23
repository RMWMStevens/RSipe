# Diet and allergen icons

A recipe shows its diet and its allergens at a glance: one diet icon with its word (Vegan, Vegetarian, Pescatarian or Not vegetarian) and one chip per allergen, an icon with its name. They come from the labels of the ingredients, so they follow the picked variation. The same row is on the recipe page, on cooking mode's ingredients screen, on paper and on the shared page. It is the same for every reader.

## What the reader sees

```mermaid
block-beta
    columns 4
    title["Chicken satay with dragon fruit powder"]:4
    tiles["Type: Dinner   Ready in: 40 min"]:4
    picker["Variation: (o) Original  ( ) Vegan"]:4
    start["Start cooking"]:4
    row["(steak) Not vegetarian   (wheat) Gluten   (bean) Soybeans"]:4
    unknown["Not known yet: dragon fruit powder"]:4
```

- **The row** sits under Start (after the tiles and the Variation picker) on the recipe page, above the food rules block on cooking mode's ingredients screen, under the rule below the facts on paper, and under the tiles on the shared page. The overview of cooking mode doesn't have it; a step screen has it only in the [wide layout's](wide-layout.md) side column.
- **The diet chip** is first and bold: a leaf for Vegan and Vegetarian (the leaf of the variation icons), a fish for Pescatarian, a steak for Not vegetarian. That word, and not "Meat", because it also covers a food such as parmesan, which is made with calf rennet.
- **An allergen chip** has the allergen's own icon and its name, in the order of the EU list (Gluten, Crustaceans, Eggs, Fish, Peanuts, Soybeans, Milk, Nuts, Celery, Mustard, Sesame, Sulphites, Lupin, Molluscs).
- **No allergens:** a recipe whose ingredients are all labelled and hold no allergen shows a chip "No allergens listed".
- **Unknown labels:** a line under the chips, "Not known yet: {ingredient names}", names each ingredient that has no known diet or no known allergens, once each. A member-added ingredient has no labels until the admin sets them on the [ingredients page](admin-ingredients.md). The line is shown on paper and on the shared page too. With an unknown ingredient, the row never says "No allergens listed".
- **Follows the variation:** picking a variation, or the page opening a fitting one on its own, changes the row. The shared page shows the recipe as written.
- **The same for everyone:** the row never reads the member's [food rules](food-rules.md). A chip for an allergen the member avoids looks like any other; the warning block above the ingredients is the place for the rules.
- **Colour and access:** the icons and words use the text colour. On screen the chip's fill makes the pill and its edge is transparent (forced colours show it); on paper the edge is drawn. Colour carries no meaning. Every icon has its word beside it and is hidden from a screen reader. The row is a labelled group ("Diet and allergens") and wraps at 320 px and at 200% zoom.
- **Pills that are buttons:** on the recipe page only, a pill that leads to a "Make it …" option is a button (`MakeItPill`): the accent edge, a chevron, at least 44 px high, and a popup with the options ([Swaps](swaps.md#what-a-member-sees) says which pill offers which). Its name is the pill's word and "Make it options". Every other pill, and every pill in cooking mode, on paper and on the shared page, stays plain text: on paper the button is drawn as a plain pill without its chevron.

## How the row is worked out

`RecipeLabels.Of` (`src/RSipe.Lib/Recipes/RecipeLabels.cs`) reads the ingredients of the lines shown and returns the diet, the allergens and the unknown ingredients.

| Part | Rule |
|---|---|
| Diet | The least strict known diet over the lines: Vegan, then Vegetarian, Fish (shown as Pescatarian), Meat (shown as Not vegetarian). A recipe without lines has none. |
| Unknown diet | An ingredient with no known diet leaves the diet open, so no diet chip, unless another line is Meat: nothing is less strict, so the recipe is Not vegetarian. |
| Allergens | The union of the allergens of the ingredients that have them known. |
| Unknown | The ingredients whose diet or allergens are `null`, each once (by id), in order of first use. |

`RecipeDiet.Of`, which gives the leaf of the Original button in the [variation picker](variations.md#what-the-cook-and-the-author-see), calls `RecipeLabels.Of`, so there is one rule for the diet.

```mermaid
flowchart LR
    Lines["Lines shown (AppliedRecipe)"] --> Labels["RecipeLabels.Of"]
    Detail["RecipeDetails (shared page)"] --> Labels
    Labels --> Row["RecipeLabelRow (app)"]
    Labels --> Html["SharePageRenderer.Labels (server)"]
    Icons["LabelIcons (SVG paths, in Lib)"] --> Row
    Icons --> Html
```

## One set of icons

`LabelIcons` (`src/RSipe.Lib/Recipes/LabelIcons.cs`) holds the SVG path of each icon once, for a 24 by 24 box with a 2 unit round stroke: a leaf, a fish, a steak and 14 allergens. The app draws them in `LabelIcon.razor`; the server writes the same path into the shared page's HTML. The variation code icons (`VariationCodeIcon.razor`) read the leaf and the wheat ear from here too, so the leaf of a Vegan variation and the diet chip are one drawing. A test checks that every diet and allergen has a path, and that no two allergens share one.

## The shared page

`SharePageRenderer.Labels` writes the row for the recipe as written, after the tiles. The shared page has its own list of words (`SharePageText`): the keys `ShareLabels…`, `ShareLabelDiet…` and `ShareAllergen…`, the app's `FoodStrings` words with `Share` in front. A test checks that both languages have every word, that each equals the app's, and that every allergen and diet has one. `share.css` has the chip styles: on screen the soft fill `--soft` with the text `--on-soft` and no edge, as in the app; on paper a thin edge, because a print drops fills.

## Words

The words are in `FoodStrings.resx` and `FoodStrings.nl.resx`: `LabelsTitle`, `LabelDiet{Vegan,Vegetarian,Fish,Meat}`, `LabelsNoAllergens` and `LabelsUnknown`, besides the `Allergen{name}` words the food rules use. In Dutch the diets are "Vegan", "Vegetarisch", "Pescotarisch" and "Niet vegetarisch".

## Not here

- The recipe cards on the home page (they need list fields and a new version of the list copy on the device).
- Filters by diet or allergen, and the shopping list.
- The nutrition of a portion, which sits right under this row ([Nutrition](nutrition.md)).

## Files

- `src/RSipe.Lib/Recipes/RecipeLabels.cs`, `src/RSipe.Lib/Recipes/LabelIcons.cs`, `src/RSipe.Lib/Recipes/RecipeDiet.cs`
- `src/RSipe.Client/Components/RecipeLabelRow.razor`, `src/RSipe.Client/Components/MakeItPill.razor`, `src/RSipe.Client/Components/LabelIcon.razor`, `src/RSipe.Client/Pages/RecipePage.razor`, `src/RSipe.Client/Components/RecipeIngredientList.razor`, `src/RSipe.Client/Components/CookingIngredients.razor`
- `src/RSipe.Client/Resources/FoodStrings.resx`, `src/RSipe.Client/Resources/FoodStrings.nl.resx`, `src/RSipe.Client/wwwroot/css/search-and-recipe-page.css` (`.label-row`), `src/RSipe.Client/wwwroot/css/print.css`
- `src/RSipe.App/Sharing/SharePageRenderer.cs`, `src/RSipe.App/Sharing/SharePageText.cs`, `src/RSipe.App/wwwroot/css/share.css`
- `tests/RSipe.Lib.Tests/Recipes/RecipeLabelsTests.cs`, `tests/RSipe.Lib.Tests/Recipes/LabelIconsTests.cs`, `tests/RSipe.App.Tests/SharePageLabelsAndLanguageTests.cs`, `tests/RSipe.App.Tests/ShareStyleTests.cs`, `tests/RSipe.App.Tests/FoodStringsTests.cs`
- Decisions: `docs/decisions/20261214-diet-and-allergen-icons.md`
