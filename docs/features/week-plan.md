# Week plan

A member plans meals over days for a group, or for themselves ("Only me"). A meal is a recipe cooked on one day that covers 1 to 7 days, so one pot can feed several days. A day can also hold a ready item from At home or a typed note: [ready items and notes](day-entries.md). The part of a long meal for day 4 and later is frozen on the cooking day. The week page shows 7 days, lists what to move from the freezer to the fridge for tomorrow, and puts the recipes of a shopping trip, or of the days shown, on the shopping list. A device can get the list for tomorrow as a notification the evening before: [freezer reminders](freezer-reminders.md).

Decisions: [Week plan, freezer reminders and shopping days](../decisions/20261215-week-plan.md).

On a wide window the seven day cards stand in a grid ([Wide layout](wide-layout.md#the-other-pages)).

## What a member sees

- **Add to week plan** is on the recipe page after "Add to shopping list" (not on a draft). On a phone it is a row of the [plus menu](recipe-page.md#the-plus-menu); a wide screen shows it as a [direct action button](recipe-page.md#direct-actions-on-a-wide-screen). It opens the meal form in a [sheet](sheets.md), with the focus, with a mouse or keyboard, on the picked day. The form has the cooking day (a button for each of 14 days from today, today picked; "Another day" shows a date field, also shown for a day outside them), the days it covers (1 to 7), the people (the group's accepted members, 1 for "Only me"; 1 to 50) and, with more than one plan, the plan (the default group is picked). A recipe counted in people gets servings = people × days, one in pieces or tins has the servings stepper of the shopping list. A [short message](short-messages.md) says what was added, with "Open". **Once a day:** the same recipe on the same start day of the same plan is added once: a second add gets 409 ([calls](#pages-and-calls)) and the form says "Already planned for Thu 17 Dec.". The check reads, then adds: two adds at the same moment (two tabs, or two members of a group) can both go through ([record 12](../decisions/20261215-week-plan.md#12-what-does-a-repeat-add-of-a-recipe-mean-for-the-week-plan)).
- **The calendar button** in the top bar, left of the shopping list button, opens `/app/week`; with the [bottom bar](main-navigation.md) it is the Week tab. It shows for a signed-in member only and reads nothing before the first render (the label is in `Strings`, which the first render loads).
- **The week page** opens on the plan its `plan` query names (a group id, or `me`; the button in the message after an add sets it), else on the default group, or "Only me" when there is none. It reads the device's day each time it loads days, so a page left open past midnight moves on. It shows 7 days from today as a card each, and the arrow buttons "Earlier" and "Later" move by 7 days; while the days load they keep the focus, look dimmed (`aria-disabled`), and a second press does nothing. When the days can't be read again after a meal changed or went, "Try again" takes the place of the days, as for the first load.
- **A day card** has the day ("Today" and "Tomorrow" in words), "Shopping day" with a bag on a shopping day, and "+". Under them are the meals cooked that day and the meals eaten from earlier ones, each with the recipe's small photo or a pot. A cooked meal shows the people or servings, the days, and a pencil button; the others say "Leftovers, cooked Mon" or "From the freezer, cooked Mon". An empty day is the head alone. A tap anywhere on a row opens the recipe: the link on the name covers the row, and the pencil stays on top. A meal whose recipe is a draft again, or gone, says "This recipe is not available" and can still be moved or removed. When someone of the plan has the recipe marked as cooked on its cooking day, the row shows a tick and "Cooked"; on a cooking day of the last 7 days the row also has the "Cooked" button that opens the marking sheet ([Cooked meals](cooked-meals.md)).
- **The plan's name** in the title row opens a sheet with the plan (when the member has a group) and the shopping days, a toggle per weekday, Monday first, off (`aria-disabled`) until the plan's days are read. The button hides while the app is offline. See [Shopping days and trips](#shopping-days-and-trips).
- **"+" on a day** opens a sheet with the member's recipes of the start screen, drafts left out, and a search by name. It also offers [ready items and a typed note](day-entries.md), and the recipes that [use what is at home](at-home.md#recipes-and-the-week-plan). A recipe pick opens the meal form with that day and the plan filled in. After Save the page shows the plan and week of the meal, a short message says what was added, and the focus goes to the "+" of its day.
- **The pencil** opens the meal form in a sheet: the day, the days, the people or the servings, a tick per ingredient "Take from the freezer", and "Remove meal". The form of a new meal offers only what is [at home in the freezer](at-home.md#recipes-and-the-week-plan). A screen reader hears the form's name ("Add to week plan" or "Edit {recipe}"), and an edit form's field ids carry the meal's. After a move, the focus goes to the meal's pencil on its new day. A hidden status region says what was saved.
- **Remove meal** removes at once, with [Undo](short-messages.md#undo): the same day, days, people, servings, freezer ticks and [guest rules](guest-rules.md).
- **Guests:** a meal can keep the [guest rules](guest-rules.md) of the recipe it was added from; it shows them on its cooking day.
- **For tomorrow** stands above the days when the plan shown has something to thaw tomorrow. It shows only on the week that holds today (not after "Earlier" or "Later").
- **"At home"**: a card above the days on every plan and week, naming what is on the member's [At home list](at-home.md); empty, it says what the page is for.
- **The offer line** stands above the days, on the week that holds today only, when a planned recipe has a main ingredient on offer in the member's stores: the best day to shop, or a warning that the offers end before the first shopping day. It has the credit link, no price and no product. See [Offers](offers.md#the-week-plans-line-r19-r20).
- **Add these days to the shopping list** puts each recipe cooked on the days shown on the list at its servings. A recipe cooked twice gets the sum (at most 1,000). A recipe already on the list takes these servings and keeps its variation and swaps state. A new one is added as the recipe opens: a variation that fits the member's food rules if there is one (the author's first, else a contributed one), with the swaps on ([record 11](../decisions/20261210-shopping-list.md#11-what-does-the-list-use-for-a-recipe-added-from-the-week-plan-which-has-no-variation)). A full list (20 recipes) names the recipes it had no room for. With shopping days set, the button first asks which days (below). With no meal cooked on the days it can add, there is no button. With shopping days set, each recipe also keeps the day it is bought, which the list's [store names](offers.md#the-shopping-lists-store-names) use.

## Shopping days and trips

A plan can hold the weekdays on which the household shops, none at first. A group's days are the same for every member, and any accepted member changes them; "Only me" has its own. A toggle is saved at once. A save that fails says so and puts the toggle back (`ShoppingDaysChoice`: a toggle made while a save runs is sent after it, and the last save wins).

A **trip** runs from a shopping day up to the day before the next one. With shopping days set, "Add these days to the shopping list" opens a choice in a [sheet](sheets.md): one option per trip that covers a day shown, then "All days shown". A trip that was under way on the first day shown starts at that day ("Today to Thu 17 Dec"). The first trip that starts on a shopping day is picked. A trip can run up to 6 days past the days shown and takes those meals too: the page reads the meals that far, and reads the recipes of the later days only when such a trip is added. A [short message](short-messages.md) names the days added. "Nothing is planned for …" and "Not added: …" stay in the page. With no shopping days, the button adds the days shown at once.

```mermaid
flowchart LR
    subgraph shown ["Days shown: Wed to Tue, shopping days Fri and Mon"]
        A["Wed, Thu<br/>under way"] --> B["Fri to Sun<br/>picked first"] --> C["Mon to Thu<br/>2 days past the view"]
    end
```

The rule is `WeekTrips` in `src/RSipe.Lib/Week/`.

## The freeze rule

The cooking day is day 1. Days 1 to 3 are eaten from the fridge; the part for day 4 and later is frozen on the cooking day and eaten from the freezer on its day (fridge leftovers keep 2 days, Voedingscentrum). A meal of 4 or more days shows "Freeze right away: the part for Thu and Fri" on its cooking day, with the portions for a recipe counted in people ("4 portions for Thu and Fri"). The code is `WeekFreeze`, `WeekDays` and `WeekThaw` in `src/RSipe.Lib/Week/`.

```mermaid
flowchart LR
    D1["Day 1: cooked"] --> D2["Day 2: fridge"] --> D3["Day 3: fridge"] --> D4["Day 4 and later: from the freezer<br/>frozen on day 1"]
```

"For tomorrow" is `WeekThaw.ForDay`: the frozen portions of meals eaten that day, then the ingredients ticked "from the freezer" on meals cooked that day. A meal whose recipe is not available is left out. The [reminder](freezer-reminders.md#sending) uses the same builder.

## The freshness warning

A meal warns on its cooking day when an ingredient would be old by then: a line under the meal, after the freeze note, with a clock icon and words, not colour alone: "Buy fresh: salmon on Thu or later, spinach on Wed or later. Or freeze it." It names each distinct ingredient of the recipe with days fresh set whose cooking day is more than that many days after the buying day, with the latest day to buy it on (the cooking day minus the days fresh, never before today when the cooking day is today or later; a meal cooked earlier keeps the computed day). The buying day is the last shopping day on or before the cooking day; with no shopping days set it is today, and the warning shows only on the week that holds today ([record 10](../decisions/20261215-week-plan.md#10-what-happens-on-a-plan-with-no-shopping-days)). An ingredient ticked "Take from the freezer" in Edit never warns, so ticking it and saving clears the warning. One there is [enough of at home](at-home.md#recipes-and-the-week-plan) for the meal never warns either, and a recipe that is not available never warns. The values are the catalogue's [days fresh](recipe-data.md#seed-list); an ingredient without a value never warns. The rule is `WeekFresh` in `src/RSipe.Lib/Week/`, next to `WeekFreeze`; the meal row reads it from the recipe's lines, which carry `DaysFresh` like they carry `ShopSection`.

## Pages and calls

```mermaid
sequenceDiagram
    participant Page as Week page
    participant Groups as /api/v1/groups
    participant Week as /api/v1/week
    participant Offers as /api/v1/offers
    participant Recipes as /api/v1/recipes
    Page->>Groups: the member's groups and default group
    par at the same time
        Page->>Week: GET meals from, to + 6 days, groupId
        Week-->>Page: the meals that cover a day in the range
    and
        Page->>Week: GET shopping-days, groupId
        Week-->>Page: the plan's shopping days
    and
        Page->>Offers: GET week, groupId (the week that holds today)
        Offers-->>Page: the day the plan's offers end
    end
    Page->>Recipes: each recipe of the days shown
    Page->>Page: WeekDays, WeekThaw, WeekShopping
    Page->>Page: the offer line when the offers answer arrives
```

The page reads after its first render (`docs/fast-start.md`, rules 4 and 5). "Today" comes from the device through `rsipe.today()` in `js/app.js`: the client has [no time zone data](languages.md#days-without-time-zone-data).

| Call | Does |
|---|---|
| `GET /api/v1/week/meals?from=&to=&groupId=` | The meals of one plan that cover a day from `from` to `to` (at most 63 days, both ends counted), oldest first. No `groupId` is the caller's "Only me" plan. A group the caller is not in is 404. |
| `POST /api/v1/week/meals` | Puts a meal on a plan: 201 with the meal. A broken field (days, people, servings, day or a missing list of ticked ingredients) or a recipe that is not published is 400. A plan that holds 2,000 meals is full and the call is 409 with a problem body; a plan that has the recipe on that start day already is 409 with that meal as JSON, and nothing is added; past meals count until the sweep deletes them. The meal form says "This plan is full". |
| `GET /api/v1/week/meals/{id}` | One meal, for a recipe opened from it. |
| `PUT /api/v1/week/meals/{id}` | Edits the day, days, people, servings, ticked ingredients and [guest rules](guest-rules.md). The plan and the recipe stay. |
| `DELETE /api/v1/week/meals/{id}` | Deletes the meal: 204. |
| `GET /api/v1/week/shopping-days?groupId=` | `{groupId, days}` of one plan, `days` as names ("Wednesday, Saturday" or "None"). No `groupId` is "Only me". A group the caller is not in is 404. |
| `PUT /api/v1/week/shopping-days` | Sets them from the same body: 204. A bit that is no weekday is 400, a group the caller is not in 404. |

Limits (`WeekRules`): 1 to 7 days, 1 to 50 people, servings from 0.5 to 1,000, and a day within 400 days of the server's today (UTC). A ticked ingredient the recipe has no line for is dropped on save, and a line the author removes later no longer counts.

## Who may do what

- A group's plan is read and changed by the members who accepted the group. Any of them may edit or delete any meal of the group. Anyone else, an invited person included, gets 404 on every call, as for groups.
- An "Only me" plan is its owner's alone.
- Deleting a group or a recipe deletes its meals (database cascade), and a group's shopping days go with its row. A member who leaves the app has their "Only me" meals deleted by hand, like their pins and views, and their shopping days cleared, because their user row stays; the group's meals and days stay.
- A refused call is logged with the ids only, never a recipe name or who called.

## Data

| Table | Holds |
|---|---|
| `PlannedMeals` | `GroupId` or `OwnerId` (exactly one: a check constraint), `RecipeId`, `Day`, `Days`, `People`, `Servings`, `CreatedAt` |
| `PlannedMealFrozen` | `MealId`, `IngredientId`: the ingredients ticked "from the freezer", unique per meal |
| `PlannedMeals.GuestDiet`, `GuestAllergens`, `PlannedMealGuestIngredients` | The meal's [guest rules](guest-rules.md#data-and-api), shown on its cooking day |
| `Groups.ShoppingDays`, `Users.ShoppingDays` | The weekdays as bits (`ShoppingDays`: Monday 1 to Sunday 64), 0 for none |

The migration `AddWeekMeals` only adds the two tables, and `AddShoppingDays` only the two columns with a default of 0, so the release before each still runs ([migrations](../migrations.md)). The daily `WeekMealSweepService` (a `DailySweepService`, like the [photo sweep](photos-server.md#storage-and-the-sweep); first run 5 minutes after the start) deletes the meals whose last day is more than 12 months back. The tick and the Cooked button come from the cooked rows, which are their own table with their own sweep: see [Cooked meals](cooked-meals.md).

## Words and access

All text is in Dutch and English (`WeekStrings.resx`, `WeekStrings.nl.resx`; the label of the top bar button is `WeekTitle` in `Strings`, and the offer line's words are in `OffersStrings`). Controls follow the shared palette variables, 44 px targets and visible focus; status lines are `role="status"` regions that are in the page before their text.

## Files

- `src/RSipe.Lib/Week/` (`WeekMeal`, `WeekMealRequest`, `WeekPaths`, `WeekRules`, `WeekFreeze`, `WeekFresh`, `WeekDays`, `WeekRecipe`, `WeekThaw`, `WeekShopping`, `ShoppingDays`, `WeekShoppingDays`, `WeekTrips`)
- `src/RSipe.DAL/Entities/PlannedMeal.cs`, `src/RSipe.DAL/Entities/PlannedMealFrozen.cs`, `src/RSipe.DAL/Entities/Group.cs`, `src/RSipe.DAL/Entities/User.cs`, `src/RSipe.DAL/RSipeDbContext.cs`, `src/RSipe.DAL/Migrations/20261215223412_AddWeekMeals.cs`, `src/RSipe.DAL/Migrations/20261216052648_AddShoppingDays.cs`
- `src/RSipe.App/Week/` (`WeekEndpoints`, `WeekOrchestrator`, `WeekOutcome`, `WeekMealSweepService`), `src/RSipe.App/Hosting/DailySweepService.cs`, `src/RSipe.App/Login/AccountOrchestrator.cs` (leaving)
- `src/RSipe.Client/Pages/WeekPage.razor`, `src/RSipe.Client/Components/WeekMealRow.razor`, `src/RSipe.Client/Components/WeekDayCard.razor`, `src/RSipe.Client/Components/WeekAddSheet.razor`, `src/RSipe.Client/Components/DayPhoto.razor`, `src/RSipe.Client/Components/WeekMealForm.razor`, `src/RSipe.Client/Components/WeekDayPick.razor` (the day buttons), `src/RSipe.Client/Components/RecipeWeekAdd.razor`, `src/RSipe.Client/Components/WeekText.cs`, `src/RSipe.Client/Components/ShoppingDaysPick.razor`, `src/RSipe.Client/Components/WeekShopButton.razor`, `src/RSipe.Client/Layout/WeekButton.razor`
- `src/RSipe.Client/Services/ShoppingDaysChoice.cs`, `src/RSipe.Client/Services/ToggleChoice.cs` (its save loop), `src/RSipe.Client/Services/WeekApi.cs`, `src/RSipe.Client/Services/WeekPlan.cs`, `src/RSipe.Client/Services/OffersApi.cs` (the week line), `src/RSipe.Client/Services/BrowserToday.cs`, `src/RSipe.Client/wwwroot/js/app.js` (`today`)
- `src/RSipe.Client/Resources/WeekStrings.resx`, `src/RSipe.Client/Resources/WeekStrings.nl.resx`, `src/RSipe.Client/wwwroot/css/account-shopping-and-groups.css`
