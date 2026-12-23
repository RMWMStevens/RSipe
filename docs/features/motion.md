# Motion

Short, calm motion shows that something changed or where it came from: a new page comes in from the side with a fade, a cooking step slides in from the side it is on, the search field drops in, a sheet slides up, a menu grows, a button gives when pressed. It is CSS only: no script, no library and no work at start. Nothing moves at the first render after start, and a panel that closes goes at once.

## Where it moves

| Place | Motion | Time |
|---|---|---|
| A new page, going forward (a link, a save, Forward) | comes 24 px from the right, with a fade | 200 ms |
| The page before (the back button, "RSipe", the phone's Back) | comes 24 px from the left, with a fade | 200 ms |
| A place of the [bottom bar](main-navigation.md) | fades in | 200 ms |
| The recipe's name in the bar at the top (bottom bar) | fades in and out as the large title scrolls | 100 ms |
| Cooking mode as a page | fades in | 200 ms |
| A cooking screen (Next, Back, swipe, All steps, a row of the overview) | slides in 24 px from the side it is on, with a fade; the progress bar and the Back and Next row stay still | 200 ms |
| The search field | drops in 8 px, with a fade, when it opens (also when one left open comes back with its list page after Back: it drops in as the page fades in) | 150 ms |
| A [sheet](sheets.md) on a phone, and its backdrop | slides up from the bottom; the backdrop fades | 200 ms |
| A sheet from 600 px, and every popup menu ("+", More, Make it, offline) | grows from 96%, with a fade (a menu from its top right corner, Make it and offline from the top left); the backdrop fades | 200 ms |
| The update, install and "Not connected" banners | fade in | 200 ms |
| A [short message](short-messages.md) | rises 8 px, with a fade | 200 ms |
| The timers bar | grows up from its bottom edge (from half its height, with a fade), when a tap on Start brings the first timer | 200 ms |
| The loading shapes | a light band sweeps over each shape, again and again, until the content arrives | 1600 ms a sweep |
| The pills of the recipe page that lead to "Make it …" options | a ring grows 15% from the pill's edge and fades, twice, when the pill is inserted (each load of the page), then stops | 750 ms a pulse |
| A button, a tab, a card or a menu row, while pressed | shrinks to 97% | 100 ms |

It stays still for: the start (the static shell and the first render), the recipe list and the search results while typing or filtering, ingredient suggestions, ticking off ingredients, the shopping list, the editor's lists, a done timer's alert, print and the landing page. Closing a panel, a dialog or a menu plays nothing.

## How it works

```mermaid
flowchart TD
    A[First render after start] -->|MainLayout reads the path| B[main has no page-motion class]
    B --> C[Nothing animates]
    D[A change of path] -->|router sets the body again| E[MainLayout sets page-motion on main for 450 ms]
    W[js/app.js sets data-way at the change of path] --> E
    E --> F[Each child of main plays the enter motion of that way]
    G[A cooking screen changes] -->|Go sets the side| H[New key gives a new cook-screen element]
    H --> I[motion-slide-from-end or from-start plays]
```

- **One set of values.** `css/motion.css` has a `:root` block of its own (`--motion-*`): the times (100, 150 and 200 ms, the 1600 ms loading sweep and the 750 ms pill pulse), one easing, the distances (8 px and 24 px), and the scales (0.96 for a sheet as a card and a menu, 0.5 for the timers bar, 0.97 for a press). It is not in the palette blocks, which `ThemeTests` compares. Every `motion-*` keyframe and every transition changes only `transform` and `opacity`, so the browser runs it apart from layout. `MotionCssTests` reads every stylesheet that `index.html` links (it joins them in the order the page loads them) and fails when one of these rules breaks.
- **A rule plays when its element is inserted.** The search field, a popup menu, a banner and the timers bar are inserted by `@if`, so their animation plays when they open and nothing plays when they close. The timers bar plays it only when a tap on Start brings the first timer: `StepTimerBar` adds the class `timer-bar-enter` then, not when it reads the timers kept on the device after the first render, so a start with a kept timer shows the bar at once. An element in the page does not slide in from below the window: its transform adds to the page's scroll height, so on a short page a scroll bar appeared for 200 ms and the page was 15 px narrower (measured in Edge on Windows, 2026-12-13). A native `<dialog>` plays its animation when it gets the `open` attribute. A [sheet](sheets.md) on a phone does slide up: a modal dialog does not make the page taller.
- **A page change.** `MainLayout` sets the class `page-motion` on `main` at each change of the path after the first render, and takes it off 450 ms after the render that brought it (the animation is 200 ms, so a section that arrives up to 250 ms into the time still plays it whole). Before the first change the layout only remembers the path, which it reads after the first render, behind `Task.Yield()` ([Fast start](../fast-start.md), rule 5), so the start has no new work. `.app-main.page-motion > :not(.cook, dialog, .loading, .no-enter, .recipe-body, .page-halves, .shopping-columns)` (the loading shapes show at once and stay still while the page enters; the recipe page's loaded head and facts carry `no-enter` after the known parts showed, so they do not blink, see [Loading](loading.md#known-first-on-the-recipe-page)) plays the animation in `--page-enter` on each child of `main`, and on each child of the recipe page's `.recipe-body` and of a server-only page's `.offline-gate` ([Connection state](connection.md#server-only-pages)), which move one by one, not the wrapper, so a section that arrives in that time (a recipe from the server) enters the same way. The wide pages' column wrappers (`.page-halves`, `.shopping-columns`) are left out of these rules and their children play instead, the same elements as before the wrappers existed ([Wide layout](wide-layout.md#the-other-pages)). A section a page adds later on a tap (an editor form, the shopping list's empty text) does not move, because the class is gone by then. A section that arrives between 250 and 450 ms is cut off when the class goes: it jumps to its end. With a 250 ms time, the recipe page was cut off at 104 ms of its 200 ms (Edge on Windows, a local server, the Playwright check of 2026-12-13), so the time is 450 ms. A page that stays for a new path (the recipe page between two recipes, the editor after a failed photo upload moves from `/recipes/new` to its edit address) keeps its elements, and they play the animation again, because the class is new to them. A change of the query or the hash on the same path (`?variation=2`, `#step-3`) keeps the page still. The motion does not touch the focus; `FocusAfterStart` moves it for another page or record.
- **The side.** `js/app.js` sets `data-way` on `<html>` at each change of path, before Blazor draws the new page, and `--page-enter` follows it: `forward` (also when nothing is set) is `motion-slide-from-end`, `back` is `motion-slide-from-start`, and `switch` is `motion-fade-in`. A tap in the bottom bar gives `switch`. A tap on a back button or "RSipe" gives `back`, also when it pushes the address. The phone's Back and Forward are told apart by Blazor's count of the entry in the history state (`_index`). Any other push or replace to another path is `forward`. `main` with `page-motion` clips what is wider (`overflow-x: clip`), so a slide never makes the page scroll sideways.
- **Why cooking mode only fades.** Its swipe arrows are `position: fixed`. A transform on their parent would make that parent their anchor until the animation ends, and the arrows would jump. The dialog is in the top layer, and the loading shapes are left out of the page animation, for the same reason.
- **Cooking screens.** `CookingPage` wraps the screen between the progress bar and the Back and Next row in `<div class="cook-screen" @key="_screen">`. A new key gives a new element, so the slide plays on each change. The progress bar and the row (`.cook-nav`) are outside the wrapper, so Blazor patches the same elements and they do not animate, and nor does the wide screen's ingredients column, which sits beside the wrapper in `.cook-body` ([record 11 of Cooking mode](../decisions/20261208-cooking-mode.md#11-do-the-back-and-next-buttons-slide-with-the-step)). `Go` sets the side: `CookingScreen.IsAfter` says whether the new screen comes after the old one (the ingredients, then the steps in order, then the overview), and an earlier screen slides in from the start. The first screen after a load has no side and does not slide. `.cook` is as wide as the window ([Cooking mode gestures](cooking-mode-gestures.md), "Full height") and clips what is wider (`overflow-x: clip`), so a slide never makes the page scroll sideways. The text is at least 1 rem from the edge, so a focus ring (6 px) still shows. An old browser that lacks `overflow: clip` may scroll sideways for those 200 ms.
- **The loading shapes** ([Loading](loading.md)) show at once, with no delay, and stand where the content comes. The sweep is a `::after` band that moves with `transform: translateX` (`loading-sweep`, `--motion-sweep`), so it runs apart from layout.
- **The pill pulse.** `.label-button::after` (`Components/MakeItPill.razor`) is a ring with the accent edge that plays `motion-pulse-ring` (`--motion-pulse`, twice) when the pill is inserted, so it plays at each load of the recipe page and not at a re-render. It changes only `opacity` and `transform`, and its growth is 15% so it stays inside the page's side margin and adds no sideways scroll. Under "reduce motion" the pulse is off; the chevron and the accent edge show that the pill is a button ([Swaps](swaps.md#what-a-member-sees)).
- **A press.** `button`, `.button`, `.back-link`, a tab of the bottom bar, the header's week, shopping list and account buttons, a recipe card, a pinned card, a `.nav-card`, a row of the More menu and a choice of the sort or the Who's eating sheet (not a disabled one, a `.link-button` or a banner) get a transition of `transform`; while `:active` they scale to 97%. It is the only sign of a tap: the browser's tap box is off ([Focus rings and long press](focus-and-long-press.md#a-long-press-on-a-control)). Hover colours of links, cards, photo tiles and menu rows apply only with a mouse (`hover: hover`), so none stays after a tap.

## Reduce motion

With "reduce motion" set in the system (`prefers-reduced-motion: reduce`), a `:root` block under that media query sets the distances to 0, the scales to 1 and the base time to 150 ms. So every animation above becomes a plain fade of at most 150 ms (a sheet's slide has no distance to set to 0, so its rule changes to a fade), and a press does not shrink the button. The sweep of the loading shapes does not run: they stay still. The pulse of the tappable pills does not run either. No rule is written twice.

## Accessibility

- Nothing flashes: each change is one fade of at most 200 ms, from opacity 0, except the loading sweep and the pill's two pulses of 750 ms.
- Motion is never the only sign of a change: a new page has a new heading, a new cooking screen has a new heading with the step number, the search field has its button's `aria-expanded`, a sheet has its own title, and the timers bar has its rows.
- The motion does not move the focus: it goes to the page's `h1` after a change of page, also one that comes with its data ([Focus](focus-and-long-press.md#the-pages-title-and-the-tabs-name)), and to the new screen's heading in cooking mode.
- Every press target keeps its size: the scale is only on `:active`.

## Files

- `src/RSipe.Client/wwwroot/css/motion.css` (all the motion rules, at the end of the cascade) and `src/RSipe.Client/wwwroot/css/step-timers-and-cooking-mode.css` (`.cook`)
- `src/RSipe.Client/Layout/MainLayout.razor`
- `src/RSipe.Client/wwwroot/js/app.js` (`data-way`), `src/RSipe.Client/wwwroot/css/navigation.css` (the name in the bar), `tests/js/app-navigation.test.mjs`
- `src/RSipe.Client/Layout/StepTimerBar.razor` (`timer-bar-enter`)
- `src/RSipe.Client/Pages/CookingPage.razor`, `src/RSipe.Client/Components/CookingNav.razor` (the `.cook-nav` row)
- `src/RSipe.Lib/Cooking/CookingScreen.cs` (`IsAfter`)
- `tests/RSipe.App.Tests/MotionCssTests.cs`, `tests/RSipe.Lib.Tests/Cooking/CookingScreenTests.cs`
