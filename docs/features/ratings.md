# Ratings

A member rates a published recipe with four rows of 1 to 5 stars: Would make again (needed), Taste, Time right and Ease. The recipe's one number is the average of Would make again over all members, with one decimal. There are no comments: they invite spam. Roel's decisions: [Ratings](../decisions/20261222-ratings.md).

## What the user sees

- **The rating line:** under the recipe's description, above the [personal notes](personal-notes.md): a star, the number and "3 ratings", or "Rate" when the recipe has none. Not on a draft, and not on paper. A tap opens the sheet.
- **The sheet** ([Sheets](sheets.md)): four rows of 1 to 5 stars, Would make again first, with a word at both ends of each row (Never to Surely, Bad to Great, Way off to Spot on, Hard to Easy). Each row shows its average and the stars of the people in the member's groups ("Anna 5, Ben 3"); the others count only in the averages and the count. An optional row that has a pick shows a Clear button that empties that row again and moves the focus to its first star. Before Save it says that the people in the groups see your stars with your name. "Remove my rating" deletes the member's own rating.
- **Save:** Would make again is needed; without it, the row says so. Saving again replaces the rating, and a [short message](short-messages.md) says it is saved or removed. After a removal the message has Undo, which saves the removed stars again, with the variation the page showed at the removal; when that fails, it says so with "Try again". When the page shows a variation the recipe no longer has, the save says to open the recipe again. The rating keeps the variation the page shows: a contributed one by its id, an author's one by its name, so a later save of the recipe (which makes the author's variations anew) does not lose it. A deleted contributed variation leaves the rating.
- **The cards** of Recipes and Find show the number before the time, the pinned cards too; a recipe without a rating shows nothing.
- **Best rated** is a sort on both pages: the highest number, then the most ratings, then newest; a recipe without a rating comes last. See [Sorting](sorting.md).
- **Suggested** takes the best rated key between the dislikes and newest; no rating counts as 3 ([Who's eating](whos-eating.md#suggested)).
- **Offline:** the line and the sheet show what the device holds; Save and Remove are off with the reason ([Connection state](connection.md)).

## Data and calls

- One row per member and recipe (`RecipeRatings`, unique `(RecipeId, UserId)`): `WouldMakeAgain` (1 to 5, needed), `Taste`, `TimeRight`, `Ease` (each empty or 1 to 5), `ContributedVariationId`, `AuthorVariationName`, `UpdatedAt`. A check constraint keeps every star within 1 to 5. Neither variation column is a foreign key: a deleted variation leaves the rating. The database deletes a rating with its recipe; leaving deletes the member's rows by hand ([Accounts](accounts.md#the-app)).
- The recipe keeps the number of its ratings and the sum of their Would make again stars (`Recipes.RatingCount`, `RatingSum`), so the list reads no rating. A save, a removal and leaving count them again in the same transaction (`RecipeRatingOrchestrator.RecountAsync`); new code that writes or deletes ratings has to do the same.
- `PUT /api/v1/recipes/{id}/rating` saves the caller's rating (an upsert in a transaction, so two saves at once leave one row) and answers the ratings the caller reads; `DELETE` removes only the caller's own, and when no rating is left it answers 204 with no body. For a draft or an unknown recipe, `PUT` answers 404 and `DELETE` answers 204. A star outside 1 to 5, a missing Would make again or an unknown variation answers 400 with the field.
- The list call sends each rated recipe's average and count (`RecipeSummary.RatingAverage`, `RatingCount`; an unrated recipe has neither field), also in the list copy on the device (`RecipeListText`, version `v8`). The recipe call sends `RecipeDetails.Ratings`: the averages over all members, the count, and the stars the caller may see, their own first, then those of accepted groupmates by name. An open invitation counts for nothing; a member who leaves the group is hidden at the next read.
- The average of Would make again is over all members, with one decimal (a half rounds up); a row's average is over the ratings that filled that row. Your own recipe counts like any other.
- A rating changes neither the recipe's version nor its content stamp. The device compares the list's average and count with the kept copy's ratings, as the notes stamp does for the notes (`RecipeCopies.RatingsMatch`), and a save or removal writes the answer into the copy and the list (`RecipeCopies.KeepRatingsAsync`).
- No log line holds the stars, only the recipe id and the broken rule.

## Files

- Data: `src/RSipe.DAL/Entities/RecipeRating.cs`, `Recipe.cs`, `src/RSipe.DAL/Migrations/20261223153953_AddRecipeRatings.cs`
- Server: `src/RSipe.App/Recipes/RecipeRatingOrchestrator.cs`, `RecipeEndpoints.cs`, `RecipeOrchestrator.cs`, `RecipeOrchestrator.List.cs`, `src/RSipe.App/Login/AccountOrchestrator.cs`
- Shared: `src/RSipe.Lib/Recipes/RecipeRatingSave.cs`, `MemberRating.cs`, `RecipeRatingsView.cs`, `RecipeRatingRules.cs`
- Client: `src/RSipe.Client/Components/RecipeRatingSection.razor`, `StarIcon.razor`, `RatingNumber.razor`, `RecipeCardList.razor`, `src/RSipe.Client/Pages/RecipePage.razor` (and `.State.cs`, `.Actions.cs`), `RecipeList.razor`, `src/RSipe.Client/Services/RecipeApi.cs`, `RecipeCopies.cs`, `src/RSipe.Client/Resources/RatingStrings.resx` and `.nl.resx`, `src/RSipe.Client/wwwroot/css/search-and-recipe-page.css`, `share-dialog-and-recipe-list.css`
- Tests: `tests/RSipe.App.Tests/RecipeRatingApiTests.cs`, `RecipeRatingClientTests.cs`, `RecipeRatingMarkupTests.cs`, `RecipeRatingMigrationTests.cs`, `AddedRecipesTests.cs`, `tests/RSipe.Lib.Tests/Recipes/RecipeRatingRulesTests.cs`, `RecipeSorterTests.cs`, `RecipeListTextTests.cs`, `tests/RSipe.App.Tests/RecipeCopiesTests.cs`, and `LeaveTests.cs`, `OfflineActionsMarkupTests.cs`
