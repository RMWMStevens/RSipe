# Main navigation

On a phone, a signed-in member finds the main places (Recipes, Week, New, Shopping, You) in a bar at the bottom of the window, and each page has one bar at the top. [Settings](settings.md) can pick the top bar instead, per device. The decisions are in [Main navigation](../decisions/20261222-main-navigation.md).

```mermaid
block-beta
    columns 5
    back["(arrow)"] title["Shopping list"]:4
    space:5
    content["The page"]:5
    space:5
    timers["Timers bar, while a timer runs"]:5
    recipes["Recipes"] week["Week"] new["(+) New"] shopping["Shopping (2)"] you["You (1)"]
```

## Which bar shows

| Who and where | Main places |
|---|---|
| Signed in, window under 840 x 480 px, **Bottom bar** (the default) | the bottom bar |
| Signed in, window under 840 x 480 px, **Top bar** | the top bar: "RSipe" and the [week plan](week-plan.md), [shopping list](shopping-list.md) and account buttons |
| Signed in, window of at least 840 x 480 px | the top bar, with either choice ([Wide layout](wide-layout.md)) |
| Signed out | the top bar |

The choice is kept per device in `localStorage`, under `rsipe.navigation` (`bottom` or `top`). Any other value, or none, means `bottom`. Without `localStorage`, a pick lasts until the app closes.

```mermaid
flowchart TD
    start["js/app.js, in the head"] --> choice{"Choice is top,<br/>or window at least 840 x 480?"}
    choice -->|yes| top["No data-nav: the top bar"]
    choice -->|no| attr["data-nav=bottom on html"]
    attr --> member{"Signed in: is .tab-bar in the page?"}
    member -->|yes| bottom["navigation.css: bottom bar, one bar at the top"]
    member -->|no| top
```

`js/app.js` also follows the window as it changes (resize, rotate, fold). The navigation is CSS only: .NET holds no state for it, apart from the value the Settings page shows.

## The bottom bar

`Layout/TabBar.razor` draws it while someone is signed in. Each tab is an icon with its word.

| Tab (Dutch) | Opens | Marked on |
|---|---|---|
| Recipes (Recepten) | the start screen, as "RSipe" does, adding no history entry ([History](history-after-a-save.md#history-entries)) | the start screen, Find, recipe pages and every page not named below |
| Week | the week plan | the week plan and [At home](at-home.md) |
| New (Nieuw), named "New recipe" | the editor for a new recipe | Import, Scan and a scanned box |
| Shopping (Boodschappen), with the number of recipes on the list | the shopping list | the shopping list |
| You (Account), with the number of open group invitations and, for the admin, [join requests](join-requests.md#the-admins-answer) | your account | the account pages, Settings, About, People, Ingredients, Swaps, Start times |

- **One source for counts:** the Week, Shopping and You tabs are `WeekButton`, `ShoppingButton` and `AccountButton` with `Tab` set, so the counts come from the same place as in the top bar.
- **The current place** is bold, in the accent colour and on a pill, so not by colour alone. Its `aria-current` is `page` on the tab's own page and `true` on a page under it (a recipe under Recipes). The New tab's icon is always filled. `MainNavigation.TabOf` in `RSipe.Lib` says which tab a page belongs to.
- **No bar** on the editor's pages, the variation forms and cooking mode (`MainNavigation.HidesBar`): a tap there would leave the typed text or the step.
- **Hidden while you type** on a touch screen: with the focus in a field the keyboard is up, and the bar would stand between it and a [sheet](sheets.md) (`share-dialog-and-recipe-list.css`).
- **It stays in view** at the bottom of the window. The [timers bar](step-timers.md) sits above it. A focused control scrolls clear of both.

## The bar at the top

With the bottom bar, the page's own title row is the one bar at the top. It stays in view while the page scrolls.

- **Back** is an arrow alone. Its accessible name stays "Back to {page}" ([Back button](navigation.md#the-back-button)). The word stays in the page, hidden from sight.
- **The title** is beside the arrow, at the left. The page's actions are at the right end.
- **The start screen** has the logo at the left of its title line. No other page shows the logo. Its "New" button is away, because the New tab is there.
- **A recipe** keeps its large title. The bar shows the recipe's name once that title has scrolled under the bar. The name in the bar is hidden from screen readers, which have the heading.
- **The app header** is away. While the app is offline it shows as a slim row that holds only the [offline icon](connection.md).

With the top bar, the header shows "RSipe" and its buttons. On a window of at least 840 x 480 px the Week plan, Shopping list and Account buttons also show their words; below that size they keep their icons and accessible names. Page-level buttons keep their own rule: Statistics, the editor's Delete recipe and a note's Edit show their words on a wide screen. The page's own row with Back stays in view while the page scrolls, too. Cooking mode shows neither the header nor the bottom bar.

## At start

The static shell in `index.html` has the header with "RSipe". On a device kept as signed in (`rsipe.account` starts with `in`), `js/app.js` sets `data-member` on `<html>`. With the bottom bar, the shell then leaves its header out, so nothing moves when .NET takes over.

## Checks

`tests/js/app-navigation.test.mjs` runs the script part: `data-nav`, `data-member`, the side a [new page comes from](motion.md) and the recipe's name in the bar. `MainNavigationTests` covers the tab of each path, the mark of the current tab and the pages without a bar. The look is checked on a running app.

## Files

- `src/RSipe.Client/Layout/TabBar.razor`, `WeekButton.razor`, `ShoppingButton.razor`, `AccountButton.razor`, `MainLayout.razor`, `ConnectionIcon.razor`
- `src/RSipe.Client/Components/BackLink.razor`, `src/RSipe.Client/Components/RecipeTopRow.razor`
- `src/RSipe.Client/Pages/RecipeList.razor`, `src/RSipe.Client/Pages/CookingPage.razor`, `src/RSipe.Client/Pages/SettingsPage.razor`
- `src/RSipe.Client/Services/BrowserTheme.cs`
- `src/RSipe.Client/wwwroot/css/navigation.css`, `src/RSipe.Client/wwwroot/js/app.js`, `src/RSipe.Client/wwwroot/index.html`
- `src/RSipe.Lib/Text/MainNavigation.cs`
- `tests/RSipe.Lib.Tests/Text/MainNavigationTests.cs`, `tests/js/app-navigation.test.mjs`
