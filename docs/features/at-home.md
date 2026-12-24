# At home

A member keeps a list of what they have at home and want to use soon: ingredients in counted packs, and ready-to-eat items with a typed name. The week plan shows the list on a card, the shopping list leaves out what is at home, and the list's page is where items are added, counted and removed. The decisions are in [At home](../decisions/20261223-at-home.md). Not a full pantry: only what is added this way is tracked.

## What the user sees

- **The week plan** has a card "At home" above the days, on every plan and week, with the names of what is on the list; an empty list says what the page is for. The card's button opens the page. The card reads the member's own list (the default group's, or their own without one), whatever plan the page shows.
- **The page**, `/app/week/at-home` (the Week tab stays marked), says whose list it is (the group's name, or "Only you"). Ingredient rows show the name, the pack size, the freezer tick and the count with − and +; a tap on the name opens the sheet that changes the pack size and tick. The cross removes the row. − on the last pack removes it too. Both show a short message with Undo, which adds the row back with the count it had. Ready-to-eat items stand under their own heading "Ready to eat", with the count and − and + but no pack and no tick.
- **Add** opens a sheet with a search over the catalogue in both languages, short names included. Several ingredients can be picked before one Save; each picked row has its pack size (filled in from the catalogue where it has one, and changeable), a count with − and +, and the tick "In the freezer", on. A typed name that is not picked appears below the findings as "Add '{name}' as ready to eat".
- **The shopping list** has a button to the page. Under "To buy" it shows "You have at home": each ingredient of the listed recipes that is at home, with its amount. A tap puts the full amount on the list after all (the same moved ids as a moved staple); "Clear list" forgets that. Share and Copy hold only what is to buy.

## The list and its API

The list belongs to the member's default group, or to the member alone without one. Every accepted member of the group sees and changes it; anyone else, an invited person and a former member included, gets 404, as for a group's week plan. The routes, all behind the member filter, with an optional `groupId` query (no group: the default group's list, else the caller's own):

- `GET /api/v1/at-home` answers `AtHomeList` (the group id and name, and the items).
- `POST /api/v1/at-home/items` adds an item (`AtHomeAddRequest`): a catalogue ingredient with its pack size and freezer tick, or a typed name for a ready-to-eat item, with a `Count` of packs to put on, 1 to 99. The same ingredient with the same pack size and tick raises the count of the row that is there by that many, and so does the same name, capitals aside; another size or tick is a row of its own. 201 for a new row, 200 for a raised count, 400 for a broken rule, 409 when the list holds 100 rows.
- `POST /api/v1/at-home/items/{id}/step` applies one pack more or less (`AtHomeStepRequest`, delta ±1) in one SQL statement, so two members who tap at the same moment both count. 200 with the item, 204 when the step took the last pack off, 400 at the count's limits.
- `PUT /api/v1/at-home/items/{id}` changes the pack size and tick (`AtHomeUpdateRequest`); when the change makes the row equal to another, the two merge and their counts add up. A ready-to-eat item refuses it.
- `DELETE /api/v1/at-home/items/{id}` removes the row.

Two members can write at the same moment. An add or a merge puts its count only on a row that still has the pack size and tick it asks for: else an add makes a new row, and a merge changes nothing and answers 400, so the member tries again. A row removed before the write reads it back answers 404.

An item is an ingredient with a count of 1 to 99 packs of one size in g, ml or pieces, or without an amount; a ready-to-eat item has a name of 1 to 60 characters on one line, without a link, mail address or phone number (`GroupRules.CheckName`), and no pack or tick. A list holds at most 100 rows (`AtHomeRules`). A log line names ids only, never what someone has at home.

## The shopping list takes it off

`ShoppingSum.Of` takes the at-home items next to the moved staple ids. Per ingredient, `AtHomeSubtract` (in `RSipe.Lib/Shopping`) takes what is at home off the summed need, after variations and swaps, over all recipes together: the same units subtract as they are; different units compare through the grams of `LineWeight.Grams` (the grams per piece or per cup). When that cannot be done, when an item has no amount, or when the recipes give none, what is at home counts as enough. A remainder keeps the need's units, scaled by the part that is left, and the whole packs follow the rest. The per-recipe parts keep the full need. An ingredient with rows at home comes back in `ShoppingResult.AtHome` with what is there and shows under "You have at home", also when part of the need is left to buy (a staple's rest is a normal line, not under "You'll also need"); an id in the moved set puts its full amount on the list after all. Ready-to-eat items never reach the sum.

The shopping page shows no lines before the at-home list is read or failed, next to the wait for the food rules and the swaps. Without a connection the API answers the copy kept on the device (`KeptAtHome`, `localStorage` key `rsipe.at-home`, kept at every successful read and forgotten at every end of a session, see [Accounts](accounts.md#the-app)). With no copy the list shows everything and says that nothing was left out, with "Try again".

## Data

`AtHomeRow` (`src/RSipe.DAL/Entities/AtHomeRow.cs`, table `AtHomeItems`, migration `AddAtHomeItems`, additive): `GroupId` or `OwnerId` (check constraint, as `PlannedMeal`), `IngredientId` or `Name` (check constraint, as `GroupFoodRule`), `Count`, `PackAmount` and `PackUnit` (both empty or both set), `InFreezer`, `CreatedAt`. The database deletes a group's rows with the group; the ingredient's key restricts, so the admin moves the rows first: `IngredientAdminOrchestrator.MoveAtHomeRowsAsync` moves them to the replacement and merges rows of one list that then hold the same pack and tick, their counts added up. A member's own rows stay when they leave, so `AccountOrchestrator.RemoveAsync` deletes them by hand (`AtHomeOrchestrator.DeleteOwnListAsync`), as the own week plan.

## Words and access

All text is in `AtHomeStrings.resx` and `AtHomeStrings.nl.resx`. The page needs a connection, as the week plan does (`OfflineGate`). The buttons are real buttons with a visible focus and 44 px targets; the count between − and + is a status; a hidden status region says what a press did. The sheet is the shared `Sheet` (native dialog, Back and Escape close it).

## Files

- `src/RSipe.Lib/AtHome/` (`AtHomeRules`, `AtHomeItem`, `AtHomeList`, `AtHomePaths`, the request records), `src/RSipe.Lib/Shopping/AtHomeSubtract.cs`, `src/RSipe.Lib/Shopping/ShoppingCovered.cs`, `src/RSipe.Lib/Shopping/ShoppingSum.cs`, `src/RSipe.Lib/Shopping/ShoppingResult.cs`, `src/RSipe.Lib/Recipes/LineWeight.cs` (the `Grams` overload), `src/RSipe.Lib/Recipes/IngredientName.cs` (`Pack`), `src/RSipe.Lib/RSipeJsonContext.cs`
- `src/RSipe.DAL/Entities/AtHomeRow.cs`, `src/RSipe.DAL/RSipeDbContext.cs`, `src/RSipe.DAL/Migrations/*_AddAtHomeItems.cs`
- `src/RSipe.App/AtHome/` (`AtHomeOrchestrator`, `AtHomeEndpoints`, `AtHomeOutcome`), `src/RSipe.App/Program.cs`, `src/RSipe.App/Login/AccountOrchestrator.cs`, `src/RSipe.App/Ingredients/IngredientAdminOrchestrator.Remove.cs` (`MoveAtHomeRowsAsync`), `src/RSipe.App/Ingredients/IngredientAdminOrchestrator.cs` (`NeedsReplacementAsync`), `src/RSipe.App/Recipes/RecipeMapping.cs` (`NameExpression` sends the pack)
- `src/RSipe.Client/Pages/AtHomePage.razor`, `src/RSipe.Client/Components/AtHomeSheet.razor`, `src/RSipe.Client/Components/AtHomePackEditor.razor`, `src/RSipe.Client/Pages/WeekPage.razor` (the card), `src/RSipe.Client/Pages/ShoppingPage.razor`, `src/RSipe.Client/Services/AtHomeApi.cs`, `src/RSipe.Client/Services/KeptAtHome.cs`, `src/RSipe.Client/Services/AccountStore.cs`, `src/RSipe.Client/Layout/FocusAfterStart.razor`, `src/RSipe.Client/Resources/AtHomeStrings.resx` and `AtHomeStrings.nl.resx`, `src/RSipe.Client/Program.cs`
- `tests/RSipe.Lib.Tests/AtHome/AtHomeRulesTests.cs`, `tests/RSipe.Lib.Tests/Shopping/AtHomeSubtractTests.cs`, `tests/RSipe.Lib.Tests/Shopping/ShoppingSumAtHomeTests.cs`, `tests/RSipe.Lib.Tests/Text/MainNavigationTests.cs`, `tests/RSipe.App.Tests/AtHomeApiTests.cs`, `tests/RSipe.App.Tests/AtHomeOrchestratorTests.cs`, `tests/RSipe.App.Tests/AtHomeMarkupTests.cs`, `tests/RSipe.App.Tests/AtHomePrivacyTests.cs`, `tests/RSipe.App.Tests/AtHomeMigrationTests.cs`, `tests/RSipe.App.Tests/AtHomeIngredientRemoveTests.cs`, `tests/RSipe.App.Tests/SessionEndTests.cs`, `tests/RSipe.App.Tests/LeaveTests.cs`, `tests/RSipe.App.Tests/OfflineActionsMarkupTests.cs`, `tests/RSipe.App.Tests/UiTextTests.cs`
