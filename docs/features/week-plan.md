# Week plan

A member plans meals over days for a group, or for themselves ("Only me"). A meal is a recipe cooked on one day that covers 1 to 7 days, so one pot can feed several days. The part of a long meal for day 4 and later is frozen on the cooking day. The week page shows 7 days, lists what to move from the freezer to the fridge for tomorrow, and puts the recipes of the days shown on the shopping list. A device can get that list as a notification the evening before: [freezer reminders](freezer-reminders.md).

Decisions: [Week plan and freezer reminders](../decisions/20261215-week-plan.md).

## What a member sees

- **Add to week plan** on a recipe page, under "Add to shopping list" (not on a draft). It opens a form: the plan (the member's groups by name, then "Only me"; the default group is picked), the cooking day (today), the days it covers (1 to 7), and the people (the group's accepted members, 1 for "Only me"; 1 to 50). A recipe counted in people gets servings = people × days. A recipe in pieces or tins has the servings stepper of the shopping list. A status line says what was added and links to the week page.
- **The calendar button** in the top bar, left of the shopping list button, opens `/app/week`. It shows for a signed-in member only and reads nothing before the first render (the label is in `Strings`, which the first render loads).
- **The week page** opens on the plan its `plan` query names (a group id, or `me`; the link in the status line after an add sets it), else on the default group, or "Only me" when there is none. It reads the device's day each time it loads days, so a page left open past midnight moves on. A plan pick shows when the member has a group. It lists 7 days from today ("Today, Tue 15 Dec", "Tomorrow", then the weekday and date), and "Earlier" and "Later" move by 7 days. Each day lists the meals cooked that day, with an Edit button, and the meals eaten from earlier ones ("Leftovers: Chili (cooked Mon)", "From the freezer: ..."). An empty day says so. A meal whose recipe is a draft again, or gone, says "This recipe is not available" and can still be moved or removed.
- **Edit** opens the meal form under the meal: the day, the days, the people or the servings, a tick per ingredient "Take from the freezer", and "Remove meal" (it asks first).
- **For tomorrow** starts the page when the plan shown has something to thaw tomorrow. It shows only on the week that holds today (not after "Earlier" or "Later"), because the meals of other weeks are not read.
- **Add these days to the shopping list** puts each recipe cooked on the days shown on the list at its servings. A recipe cooked twice gets the sum (at most 1,000). A recipe already on the list takes these servings, as the recipe page's Add does. A full list (20 recipes) names the recipes it had no room for.

## The freeze rule

The cooking day is day 1. Days 1 to 3 are eaten from the fridge; the part for day 4 and later is frozen on the cooking day and eaten from the freezer on its day (fridge leftovers keep 2 days, Voedingscentrum). A meal of 4 or more days shows "Freeze right away: the part for Thu and Fri" on its cooking day, with the portions for a recipe counted in people ("4 portions for Thu and Fri"). The code is `WeekFreeze`, `WeekDays` and `WeekThaw` in `src/RSipe.Lib/Week/`.

```mermaid
flowchart LR
    D1["Day 1: cooked"] --> D2["Day 2: fridge"] --> D3["Day 3: fridge"] --> D4["Day 4 and later: from the freezer<br/>frozen on day 1"]
```

"For tomorrow" is `WeekThaw.ForDay`: the frozen portions of meals eaten that day, then the ingredients ticked "from the freezer" on meals cooked that day. A meal whose recipe is not available is left out. The [reminder](freezer-reminders.md#sending) uses the same builder.

## Pages and calls

```mermaid
sequenceDiagram
    participant Page as Week page
    participant Groups as /api/v1/groups
    participant Week as /api/v1/week/meals
    participant Recipes as /api/v1/recipes
    Page->>Groups: the member's groups and default group
    Page->>Week: GET meals from, to, groupId
    Week-->>Page: the meals that cover a day in the range
    Page->>Recipes: each recipe of the meals
    Page->>Page: WeekDays, WeekThaw, WeekShopping
```

The page reads after its first render (`docs/fast-start.md`, rules 4 and 5). "Today" comes from the device through `rsipe.today()` in `js/app.js`: the client has no time-zone data.

| Call | Does |
|---|---|
| `GET /api/v1/week/meals?from=&to=&groupId=` | The meals of one plan that cover a day from `from` to `to` (at most 62 days), oldest first. No `groupId` is the caller's "Only me" plan. A group the caller is not in is 404. |
| `POST /api/v1/week/meals` | Puts a meal on a plan: 201 with the meal. A broken field (days, people, servings, day or a missing list of ticked ingredients) or a recipe that is not published is 400. A plan that holds 2,000 meals is full and the call is 409; past meals count until the sweep deletes them. The meal form says "This plan is full". |
| `PUT /api/v1/week/meals/{id}` | Edits the day, days, people, servings and ticked ingredients. The plan and the recipe stay. |
| `DELETE /api/v1/week/meals/{id}` | Deletes the meal: 204. |

Limits (`WeekRules`): 1 to 7 days, 1 to 50 people, servings from 0.5 to 1,000, and a day within 400 days of the server's today (UTC). A ticked ingredient the recipe has no line for is dropped on save, and a line the author removes later no longer counts.

## Who may do what

- A group's plan is read and changed by the members who accepted the group. Any of them may edit or delete any meal of the group. Anyone else, an invited person included, gets 404 on every call, as for groups.
- An "Only me" plan is its owner's alone.
- Deleting a group or a recipe deletes its meals (database cascade). A member who leaves the app has their "Only me" meals deleted by hand, like their pins and views, because their user row stays; the group's meals stay.
- A refused call is logged with the ids only, never a recipe name or who called.

## Data

| Table | Holds |
|---|---|
| `PlannedMeals` | `GroupId` or `OwnerId` (exactly one: a check constraint), `RecipeId`, `Day`, `Days`, `People`, `Servings`, `CreatedAt` |
| `PlannedMealFrozen` | `MealId`, `IngredientId`: the ingredients ticked "from the freezer", unique per meal |

The migration `AddWeekMeals` only adds the two tables, so the release before it still runs ([migrations](../migrations.md)). The daily `WeekMealSweepService` (first run 5 minutes after the start) deletes the meals whose last day is more than 12 months back.

## Words and access

All text is in Dutch and English (`WeekStrings.resx`, `WeekStrings.nl.resx`; the label of the top bar button is `WeekTitle` in `Strings`). Controls follow the shared palette variables, 44 px targets and visible focus; status lines are `role="status"` regions that are in the page before their text.

## Files

- `src/RSipe.Lib/Week/` (`WeekMeal`, `WeekMealRequest`, `WeekPaths`, `WeekRules`, `WeekFreeze`, `WeekDays`, `WeekRecipe`, `WeekThaw`, `WeekShopping`)
- `src/RSipe.DAL/Entities/PlannedMeal.cs`, `src/RSipe.DAL/Entities/PlannedMealFrozen.cs`, `src/RSipe.DAL/RSipeDbContext.cs`, `src/RSipe.DAL/Migrations/20261215223412_AddWeekMeals.cs`
- `src/RSipe.App/Week/` (`WeekEndpoints`, `WeekOrchestrator`, `WeekOutcome`, `WeekMealSweepService`), `src/RSipe.App/Login/AccountOrchestrator.cs` (leaving)
- `src/RSipe.Client/Pages/WeekPage.razor`, `src/RSipe.Client/Components/WeekMealRow.razor`, `src/RSipe.Client/Components/WeekMealForm.razor`, `src/RSipe.Client/Components/RecipeWeekAdd.razor`, `src/RSipe.Client/Components/WeekText.cs`, `src/RSipe.Client/Layout/WeekButton.razor`
- `src/RSipe.Client/Services/WeekApi.cs`, `src/RSipe.Client/Services/WeekPlan.cs`, `src/RSipe.Client/Services/BrowserToday.cs`, `src/RSipe.Client/wwwroot/js/app.js` (`today`)
- `src/RSipe.Client/Resources/WeekStrings.resx`, `src/RSipe.Client/Resources/WeekStrings.nl.resx`, `src/RSipe.Client/wwwroot/css/account-shopping-and-groups.css`
