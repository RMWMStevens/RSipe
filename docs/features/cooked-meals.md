# Cooked meals

A member marks a recipe as cooked: who ate it, and on which day of the last 7. The rows say who ate what, and are used for two things only: the week plan's tick, and the "Suggested" order, which puts what someone eating had lately at the bottom. No page shows who ate or when. Roel's decisions: [Cooked meals](../decisions/20261222-cooked-meals.md).

## What the user sees

- **The button** "Cooked" (Dutch "Gekookt") sits beside Start on the [recipe page](recipe-page.md) (a recipe without steps has it too), beside Finish at the end of [cooking mode](cooking-mode.md) (there it is the blue button, Finish the grey one), and on a planned meal of the [week plan](week-plan.md) whose cooking day is today or one of the 6 days before. A recipe only on the device (not sent yet) has no button: there is no server row to mark.
- **The sheet** ([Sheets](sheets.md)) asks who ate and on which day. Filled in are the member and the people of the [Who's eating](whos-eating.md) pick (without a pick: the default group); from a planned meal, the plan's people (a group plan's accepted members, an own plan just the member), and the meal's day instead of today. The day grid offers the last 7 days, the oldest first and today last. A person whose "Remember what I ate" switch is off is named ("Cleo does not keep what they ate.") and cannot be ticked. The member can untick themselves; with nobody ticked, Save is off and says so. The sheet says what is kept, for how long and why.
- **Save** keeps one row per person, recipe and day; the same save again adds nothing. A [short message](short-messages.md) says for how many people, with Undo when the save added rows; Undo removes only the rows this save added, and an open week page reads the plan again after it. In cooking mode a successful Save also does what Finish does, when the cook is still on "All steps" as the answer arrives and does not have the sheet open again. Offline, the button and Save are off with the reason; after cooking offline, the day can still be picked later, within the 7 days ([Connection state](connection.md)).
- **The week plan** shows a tick and "Cooked" on a planned meal when someone of that plan has the recipe marked as cooked on its cooking day, wherever it was marked. The mark says that, not who. A marked meal of the last 7 days keeps the Cooked button, so a person can still be added ([record 6 of Cooked meals](../decisions/20261222-cooked-meals.md#6-does-a-marked-meal-keep-the-cooked-button)).
- **The Food rules page** has the switch "Remember what I ate", on by default, next to "Share my food rules with my groups". Off deletes the member's rows at once, and nobody can mark them; the switch's note says what is kept, for how long and why. See [Food rules](food-rules.md).
- **Suggested** puts what someone eating had in the last 4 weeks at the bottom; above it fewest dislikes, best rated (no rating counts as 3), never had or longest ago, then newest. See [Sorting](sorting.md) and [Who's eating](whos-eating.md#suggested).

## Used from At home

The sheet takes what was cooked off the [At home list](at-home.md): the default group's list, or the member's own without one.

- The part "Used from At home" holds each item of the list that is an ingredient of the recipe, as cooked: the servings and variation on the recipe page or in cooking mode, the meal's servings from the week plan. Without such an item, the part is away. Ready-to-eat items are never in it.
- Filled in are the packs needed, rounded up, at most what is there (`AtHomeCooked.Of`, with the amounts as the [shopping list](shopping-list.md) sums them and `LineWeight.Grams` across units). Several rows of one ingredient are used in the list's order. When the amounts can't be compared, or the recipe gives none, it is 1 pack of the first row.
- An item without a pack size has the tick "It is gone", on. − and + change the packs before Save.
- When someone of the group already marked the recipe on the picked day, everything starts at 0, so nothing is taken off twice.
- Save takes the packs off in the same transaction as the cooked rows. When a row's count is not the count the sheet showed, nothing is saved (409), and the sheet reads the list again and says so.
- Undo on the message removes the rows and puts the packs back. The server holds what a save took for 10 minutes, in memory (`AtHomeTakes`). After that, or after a restart, Undo still removes the rows and the message says that At home was not put back.

```mermaid
sequenceDiagram
    participant S as Cooked sheet
    participant A as API
    participant D as Database
    S->>A: GET /api/v1/at-home/cooked?recipe=5
    A-->>S: items of the list, days already marked
    S->>A: PUT /api/v1/recipes/5/cooked (day, people, used)
    A->>D: one transaction: cooked rows and At home counts
    A-->>S: added row ids, taken token (409: the list differs, nothing saved)
    S->>A: DELETE .../cooked?rows=...&taken=token (Undo)
    A->>D: remove the rows, put the packs back
```

## Data and calls

- One row per member, recipe and day (`CookedMeals`, unique `(RecipeId, UserId, Day)`): `RecipeId`, `UserId`, `Day` (the day as the member's device gave it). The database deletes the rows with their recipe; leaving deletes the member's rows by hand ([Accounts](accounts.md#leaving)). A daily sweep (`CookedSweepService`, like the week meal sweep) deletes rows before the 12-month cutoff of `ViewRetention` and leaves no total, unlike the view sweep. Until it has run, the reads count only rows inside the window, so an older row counts for nothing either way.
- `Users.RememberWhatIAte` (on by default, like `ShareFoodRules`) is read and saved with the food rules (`FoodRules.RememberWhatIAte`, `FoodRulesSave.RememberWhatIAte`; null in the save keeps the stored choice, so an older client never switches it back on). Saving it off deletes the member's rows in the same transaction, so a cooked save that runs while the switch goes off either stores before the delete or sees the switch off and refuses.
- `GET /api/v1/recipes/{id}/cooked?eating=...` answers the people the caller can mark, each with their switch (`CookedPerson`): the caller and the accepted members of the pick, independent of food-rule sharing (`CookedAudience`). `PUT` with `CookedSave` (day, people and, optionally, `CookedUse` items: item id, the count the sheet showed, packs to take) marks them: a day outside today-7 to today+1 (the 7 pickable days with one day of room at each end for time zones, `CookedRules`), nobody ticked, a recipe the caller may not see, or a person who is not the caller or an accepted groupmate, who left, or whose switch is off, is refused (400 or 404 as an unknown id) and nothing is saved. A take of less than 1 or more than the shown count is 400; an item that is not on the caller's default list with that count is 409 and nothing is saved. The answer `CookedSaved` holds the ids of the rows this save added, and a `Taken` token when it took something off. `DELETE` with `?rows=` (and `&taken=`, which may come with no rows) removes those rows and puts the packs back, for Undo (404 when the server no longer holds the token; the rows are removed even then): only rows of the recipe that belong to the caller or an accepted groupmate go (anyone in the group may undo), and the answer is 204 also when they are gone already; a missing or unreadable `rows` answers 400.
- The list call sends each recipe's `LastDayEaten`: the last day someone eating (the pick, the caller included) has the recipe cooked, one day for all of them together, over the rows inside the 12 months. It is not in the list copy on the device (`RecipeListText` v8) and `RecipeListStore.DropMarks` clears it with the dislikes, so what someone ate stays on the server and offline "Suggested" falls back to newest. The week list sends `WeekMeal.MarkedCooked` per meal.
- No log line, span or metric holds a person with a recipe; a refusal is logged with the recipe id only, and a span shows the query string redacted. Apache's own access log for rsipe.com does hold the query string of the people call (`GET /api/v1/recipes/{id}/cooked?eating=u7,9`), so user ids next to a recipe id; the list call sends the pick too, but its address holds no recipe id ([Logging](logging.md#what-is-never-sent), [record 8 of Logging and monitoring](../decisions/20261207-logging-and-monitoring.md#8-may-apaches-access-log-for-rsipecom-keep-the-query-string), [record 7 of Cooked meals](../decisions/20261222-cooked-meals.md#7-may-apaches-access-log-hold-the-cooked-pick)).

## Files

- Data: `src/RSipe.DAL/Entities/CookedMeal.cs`, `User.cs`, `src/RSipe.DAL/RSipeDbContext.cs`, `src/RSipe.DAL/Migrations/20261224061036_AddCookedMeals.cs`
- Server: `src/RSipe.App/Recipes/CookedOrchestrator.cs`, `CookedAudience.cs`, `CookedSweepService.cs`, `RecipeEndpoints.cs`, `RecipeOrchestrator.List.cs`, `src/RSipe.App/Week/WeekOrchestrator.cs`, `src/RSipe.App/Food/FoodRulesOrchestrator.cs`, `src/RSipe.App/Login/AccountOrchestrator.cs`, `src/RSipe.App/Program.cs`
- At home part: `src/RSipe.Lib/AtHome/AtHomeCooked.cs`, `CookedAtHome.cs`, `AtHomePaths.cs`, `src/RSipe.Lib/Recipes/CookedUse.cs`, `src/RSipe.App/AtHome/AtHomeTakeOff.cs`, `AtHomeTakes.cs`, `AtHomeEndpoints.cs`, `src/RSipe.Client/Services/AtHomeApi.cs`, `AtHomeStrings.resx` and `.nl.resx`, `tests/RSipe.App.Tests/CookedAtHomeApiTests.cs`, `tests/RSipe.Lib.Tests/AtHome/AtHomeCookedTests.cs`
- Shared: `src/RSipe.Lib/Recipes/CookedPerson.cs`, `CookedSave.cs`, `CookedSaved.cs`, `CookedRules.cs`, `RecipePaths.cs`, `RecipeSummary.cs`, `RecipeSorter.cs`, `RecipeSortBy.cs`, `src/RSipe.Lib/Week/WeekMeal.cs`, `src/RSipe.Lib/Food/FoodRules.cs`, `FoodRulesSave.cs`
- Client: `src/RSipe.Client/Components/CookedButton.razor`, `CookingNav.razor`, `WeekMealRow.razor`, `WeekDayCard.razor`, `WeekText.cs`, `src/RSipe.Client/Pages/RecipePage.razor`, `CookingPage.razor`, `WeekPage.razor`, `FoodRulesPage.razor`, `RecipeSearchPage.cs`, `src/RSipe.Client/Services/CookedApi.cs`, `RecipeListStore.cs`, `src/RSipe.Client/Program.cs`, `src/RSipe.Client/Resources/CookedStrings.cs`, `CookedStrings.resx` and `.nl.resx`, `src/RSipe.Client/wwwroot/css/search-and-recipe-page.css`, `account-shopping-and-groups.css`, `step-timers-and-cooking-mode.css`, `wide-layout.css`
- Tests: `tests/RSipe.App.Tests/CookedApiTests.cs`, `CookedApiClientTests.cs`, `CookedSweepTests.cs`, `CookedMigrationTests.cs`, `CookedPrivacyTests.cs`, `CookedMarkupTests.cs`, `CookedRaceTests.cs`, `tests/RSipe.Lib.Tests/Recipes/RecipeSorterTests.cs`, `tests/RSipe.Lib.Tests/Food/EatingTests.cs`, and `LeaveTests.cs`, `OfflineActionsMarkupTests.cs`, `SheetMarkupTests.cs`, `FoodRulesApiTests.cs`
