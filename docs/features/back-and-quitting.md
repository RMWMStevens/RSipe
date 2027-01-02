# Back and quitting

Every way Back ends on the start screen, which is in the history once, at the bottom. In the installed app on Android a first Back there asks before the second one leaves. The back button on a page is on the [Navigation](navigation.md#the-back-button) page, and what a save takes out of the history is in [History](history-after-a-save.md).

## The history

| The move | What the history holds after it | Back goes to |
|---|---|---|
| A link further into a place (a recipe, a settings page) | one entry more | the page before |
| A tab or a top bar button (Week, New, Shopping, You) | the start screen, then that page | the start screen |
| The Recipes tab, "RSipe", "Go to the recipes" | the start screen alone | out of the app |
| A back button | no entry more | the page before the one it shows |

```mermaid
flowchart TD
    tap["A tap on a tab"] --> above{"Entries above the start screen?"}
    above -->|yes| go["history.go(-depth), with no page drawn"]
    above -->|no| push["Push the tab's page"]
    go --> push
```

- **The count:** `js/app.js` keeps in each history entry how many entries it is above the start screen (`rsipeDepth`). `NavigationManager.GoToPlaceAsync` and `BackOrTo` (`Services/NavigationHistory.cs`) go back that many. Blazor does not hear that move before a tab's push, so no other page shows in between. A second tap while the move is on its way does nothing.
- **A start on another page** (a link, a notification, a restart): the first tap lays the start screen under it, so Back goes there first. A browser keeps an entry for Back only when a tap made it, so before the first tap Back leaves at once.

## Quitting the installed app

The app counts as installed when it runs in its own window (`display-mode` `standalone` or `minimal-ui`), and it asks on Android only: on a PC, Back does not close a window. A tap on the start screen then lays a second entry on it (the guard). The first Back lands on the entry under it (the base), and the [short message](short-messages.md) says what comes next.

```mermaid
flowchart TD
    back["Back on the start screen"] --> ask["'Press Back again to quit', 4 seconds"]
    ask -->|"Back"| out["The app closes"]
    ask -->|"a tap"| again["The second entry is laid again"]
```

- After the 4 seconds, with no new tap, the next Back still closes the app, without a message.
- **Firefox for Android skips on Back an entry that got no tap while it was shown.** The guard is laid by the tap that also opens a page, so Back from that page lands on the base under the guard. `js/app.js` then steps forward to the guard before Blazor hears the move: the start screen shows without the message and at its scroll place, Blazor hears that one move only, and the next Back asks as usual. Only a base this version laid steps forward (`rsipeGuardAbove` in its state): a base and page left by the version before, kept over the reload an update makes, have no guard between them, and Back there keeps the old behaviour: the message, then the next Back closes. A script can push a page from the base without a tap: the guard is laid first, so Back from that page ends on the start screen. Without it Back would land on the base, and the step forward would go onto the page again.
- **Ask before quitting** is a switch on [Settings](settings.md), under Look, kept per device (`rsipe.quit`, `Services/QuitChoice.cs`) and on until turned off. Off, Back on the start screen closes the app at once.
- **Firefox for Android under 164** shows an empty dark gray window on Back from the first entry ([Mozilla bug 2079243](https://bugzilla.mozilla.org/show_bug.cgi?id=2079243), fixed in 164). There the app stays on the start screen at each Back and says "Swipe up to leave. Firefox can't close the app with Back yet.", also with the switch off. Before the first tap after a start nothing can stop that window.

## A recipe's way back

A recipe opened from the [week plan](week-plan.md) or the [shopping list](shopping-list.md) has `?from=week` or `?from=shopping` in its address, as one opened from Find, At home, the offers, Statistics or Ingredients has its own value (`RecipeText.KnownFrom`). Its back button goes to that page and says so in its accessible name ("Back to Week plan"), also after cooking mode.

## Checked

Chrome and Firefox with Playwright on a local run, 412 px wide, 25 Dec 2026: the tabs, the back buttons, a deep start, the week plan and the shopping list's way back, no other page on a tab tap, and the installed app's two Backs, simulated with `display-mode`. The JS tests model Firefox's skip of an entry without a tap (`skipsUntapped` in `tests/js/app-back.test.mjs`): Back from a page opened by the first tap, a start on another page, Firefox 162 and 164, and a script's push from the base in Firefox and in Chrome.

## Files

- `src/RSipe.Client/wwwroot/js/app.js` (the count, the second entry, the Firefox case)
- `src/RSipe.Client/Services/NavigationHistory.cs`, `src/RSipe.Client/Services/BrowserHistory.cs`, `src/RSipe.Client/Services/QuitChoice.cs`
- `src/RSipe.Client/Layout/ShortMessageBar.razor`, `src/RSipe.Client/Layout/TabBar.razor`, `src/RSipe.Client/Layout/WeekButton.razor`, `src/RSipe.Client/Layout/ShoppingButton.razor`, `src/RSipe.Client/Layout/AccountButton.razor`
- `src/RSipe.Client/Components/RecipeText.cs`, `src/RSipe.Client/Components/RecipeTopRow.razor`, `src/RSipe.Client/Components/WeekMealRow.razor`, `src/RSipe.Client/Pages/ShoppingPage.razor`
- `tests/js/app-back.test.mjs`, `tests/RSipe.App.Tests/BackAndQuittingTests.cs`
