# Ready items and notes on a day

A day of the [week plan](week-plan.md) can hold two things without a recipe: a ready-to-eat item from [At home](at-home.md) (two frozen pizzas) and a typed note ("Takeaway"). The decisions are records 10 to 14 of [At home](../decisions/20261223-at-home.md#10-can-a-day-hold-something-without-a-recipe).

## What a member sees

- **"+" on a day** opens the [sheet](sheets.md) with the recipes. Above them, "Ready to eat" holds the ready items of the member's At home list that are not all planned, each with that number: "Frozen pizza (2)". This shows on every plan and also on a past day. The search field narrows these names too, and the part is away when nothing fits. When the items can't be read, the sheet works without them.
- **A tap on a ready item** puts a form in the sheet's place: the day, and "How many" (1 filled in, at most what is left). Save puts it on the day.
- **A note:** the text typed in the search field also shows below the recipes, as "Add "Takeaway"". A tap puts it on the day at once, and a [short message](short-messages.md) offers Undo. A text that breaks the rule says so instead.
- **The day card** lists the entries under the day's meals. A ready item shows its name, "2 from At home" and, on its day and the 6 days after, the button "Eaten". A note shows its text. A day with only entries is not empty.
- **Eaten** takes that number off the At home list the item came from, at most what is there. The row then says "Eaten" and the message offers Undo, which puts back exactly what was taken, also when the item is off the list by then. Nothing goes off without the tap.
- **The pencil** changes the note's text, or the number, and the day, or removes the entry with Undo. An eaten item keeps its number, and removing it puts nothing back on At home.
- When the entries can't be read, the meals still show, with a line and "Try again".

An entry has no recipe, so it never reaches the shopping list, "For tomorrow", the [evening reminder](freezer-reminders.md) or the freshness warning. A week with only entries has no shopping button.

## The rules

- A note has the rule of a ready item's name: 1 to 60 characters on one line, without a link, mail address or phone number (`GroupRules.CheckName`).
- **Left to plan** is the number on At home, less the entries of that name from that list that are planned from today on and not eaten, on any plan. A higher number than that is refused, also when an entry moves from a past day to today or later.
- A day within 400 days of today, as for a meal. A plan holds at most 2000 entries, past ones included.
- An entry keeps the item's name and which list it came from, not the row of At home: a row can go and come back. Eaten takes from the rows of that name, oldest first. Its Undo ignores the list's limits of 100 rows and 99 packs.

```mermaid
flowchart LR
    plan["Planned<br/>At home unchanged"] -- "Eaten" --> eaten["Eaten<br/>number taken off At home"]
    eaten -- "Undo" --> plan
```

## The API

All behind the member filter, under `/api/v1/week`:

| Call | Does |
|---|---|
| `GET ready` | The ready items of the caller's list (`ReadyItem`: id, name, left). |
| `GET entries?from=&to=&groupId=` | The entries of one plan. No `groupId` is the caller's "Only me" plan. |
| `POST entries` | A ready item (`itemId`, `count`) or a note (`text`): 201. 400 for a broken rule, 404 for an item that is not on the caller's list, 409 when the plan is full. |
| `PUT entries/{id}` | The day and the text or the number. |
| `DELETE entries/{id}` | 204. |
| `POST entries/{id}/restore` | Undo of a removal, with a new id. The server holds a removed entry in memory for 10 minutes (`DayEntryRemovals`), so a restart forgets it. |
| `POST entries/{id}/eaten`, `DELETE entries/{id}/eaten` | Eaten and its Undo. A second Eaten changes nothing, so two members take the number off once: each runs in one transaction, and SQLite gives one writer at a time. The server takes Eaten from one day before the 7 until one day after, as for [Cooked](cooked-meals.md). |

Who may see and change an entry is as for a [meal of that plan](week-plan.md#who-may-do-what); anyone else gets 404. Whoever may change a plan may press Eaten, also for an item of another group's list: it was planned there to be eaten. A log line names ids only, never an entry's text.

## Data

`DayEntryRow` (table `DayEntries`, migration `AddDayEntries`, additive): `GroupId` or `OwnerId` (check constraint, as `PlannedMeal`), `Day`, `Text`, `Count` (empty for a note), `ListGroupId` or `ListOwnerId` (the list an item came from), `Taken` (what Eaten took, empty when not eaten), `CreatedAt`.

The database deletes a group's entries with the group, and empties `ListGroupId` on other plans. A member who leaves has their "Only me" entries deleted and `ListOwnerId` emptied by hand (`DayEntryOrchestrator.LeaveAsync`). The daily `WeekMealSweepService` deletes the entries whose day is more than 12 months back.

## Words and access

All text is in `WeekStrings.resx` and `WeekStrings.nl.resx`. The controls are real buttons with 44 px targets and a visible focus. The page needs a connection.

## Files

- `src/RSipe.Lib/Week/` (`DayEntry`, `DayEntryRules`, `DayEntryPaths`), `src/RSipe.Lib/RSipeJsonContext.cs`
- `src/RSipe.DAL/Entities/DayEntryRow.cs`, `src/RSipe.DAL/RSipeDbContext.cs`, `src/RSipe.DAL/Migrations/*_AddDayEntries.cs`
- `src/RSipe.App/Week/` (`DayEntryOrchestrator`, `DayEntryEndpoints`, `DayEntryRemovals`, `WeekMealSweepService`), `src/RSipe.App/AtHome/AtHomeOrchestrator.cs` (`DefaultListAsync`), `src/RSipe.App/Login/AccountOrchestrator.cs` (leaving), `src/RSipe.App/Program.cs`
- `src/RSipe.Client/Services/DayEntryApi.cs`, `src/RSipe.Client/Components/` (`DayEntryForm`, `DayEntryItem`, `DayEntryIcon`, `WeekDayPick`, `WeekAddSheet`, `WeekDayCard`), `src/RSipe.Client/Pages/WeekPage.razor`, `src/RSipe.Client/Program.cs`, `src/RSipe.Client/wwwroot/css/account-shopping-and-groups.css`, `src/RSipe.Client/wwwroot/css/wide-layout.css`
- `tests/RSipe.App.Tests/DayEntryApiTests.cs`, `tests/RSipe.App.Tests/DayEntryClientTests.cs`, `tests/RSipe.App.Tests/DayEntryRemovalsTests.cs`, `tests/RSipe.Lib.Tests/Week/DayEntryRulesTests.cs`, `tests/RSipe.App.Tests/DayEntryMigrationTests.cs`, `tests/RSipe.App.Tests/FreezerReminderTests.cs`, `tests/RSipe.App.Tests/WeekPageMarkupTests.cs`, `tests/RSipe.App.Tests/LeaveTests.cs`
