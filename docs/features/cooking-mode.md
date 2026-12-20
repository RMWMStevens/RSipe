# Cooking mode

"Start" on a recipe opens cooking mode: one screen at a time, in large text, for a cook at the stove. First the ingredients to tick off, then one screen per step with its timer, then an overview of all steps. The screen stays on while the cook uses it.

Cooking mode lives in the app on the device. It reads the recipe through the existing `GET` call, or, when that can't be reached, the copy kept on the device ([Offline recipes](offline-recipes.md)), so it has no API, no table and no migration.

How the timers, the screen lock, a variation, the food rules and the kept place work is in [Cooking mode details](cooking-mode-details.md).

## What the cook sees

```mermaid
stateDiagram-v2
    [*] --> Ingredients: Start
    Ingredients --> Step: Next, swipe left
    Step --> Step: Back or Next, swipe right or left
    Step --> Ingredients: Back on step 1, swipe right
    Step --> Overview: Next on the last step, swipe left
    Ingredients --> Overview: All steps
    Step --> Overview: All steps
    Overview --> Ingredients: the ingredients row, Close, Back (opened from the ingredients)
    Overview --> Step: a step row, Close, Back
    Overview --> [*]: Finish
    Ingredients --> [*]: Close
    Step --> [*]: Close
```

```mermaid
block-beta
    columns 6
    close["(x)"] name["Chicken satay with rice"]:3 full["(full screen)"] all["All steps"]
    bar["progress: step 4 of 7"]:6
    title["Cook · Step 4 of 7"]:6
    text["Fry the skewers for 10 minutes. Turn them now and then."]:6
    timer["7:42"]:3 ctl["(pause) (stop)"]:3
    back["Back · Step 3"]:3 next["Next · Step 5"]:3
```

- **Start:** a wide button on the recipe page, under the Variation picker, for a recipe with at least one step in the picked variation. The recipe page's servings carry over: cooking mode shows the amounts for them. To cook for another number of people, go back, change the servings and tap Start again.
- **Ingredients:** the diet and allergen row of the picked variation ([Diet and allergen icons](diet-and-allergen-icons.md)) is under the servings line, above the food rules block, and the [nutrition](nutrition.md) block of the picked variation follows it. The overview doesn't have it; a step screen has it only in the [wide layout's](wide-layout.md) side column. Then the lines as on the recipe page (same order, same section headings), scaled to the servings, with "Scaled from" when they differ. A recipe in pieces counts [batches](scaling.md#batches): the line above the list reads "2 batches (50 pieces)" and "Scaled from 1 batch". Each line is a checkbox of at least 48 px. A ticked line is struck through and muted, so its state shows by the box and the line, not by colour alone.
- **A step:** "Prep" or "Cook" (for a prep-first recipe) and "Step 4 of 7" above the text, a progress bar, and the text at 1.625 rem (26 px at 100%), with its line breaks. Where the step names an ingredient for the first time in the recipe, its amount follows the name in brackets and bold, scaled to the servings ([Amounts in steps](scaling.md#amounts-in-steps)); "first" is the recipe's first, not the first on the open screen, so a step looks the same here as on the recipe page. The numbers are those of the recipe page, where the prep steps come first. A step of 1 minute or more shows its [step timer](step-timers.md), larger. Back and Next are buttons of 56 px that name the step they go to. Back on step 1 goes to the ingredients, and Next on the last step opens the overview.
- **Swipe:** a swipe moves between screens. The buttons stay: they are the way without a gesture.
    - A swipe to the left on the ingredients or a step does the same as Next. A swipe to the right on a step does the same as Back. On the ingredients, which have no screen before them, a right swipe does nothing. The overview is not in the row of steps, so a swipe there does nothing.
    - A swipe is a mostly sideways move of at least 60 px (`CookingSwipe`). The sideways part must be at least twice the vertical part, so scrolling a long step never turns the page, and a tap does nothing.
    - Only one finger counts, so a pinch is not a swipe. While the page is pinched larger (`BrowserZoom`, `visualViewport.scale` above 1.01), a sideways drag moves the zoomed view and is not a swipe, so a cook who zooms in can still read along the text.
    - `overscroll-behavior-x: none` on the page (`html:has(.cook)`) stops a desktop browser from taking the sideways drag as its own Back swipe. A swipe that starts at the very edge of the screen may be the phone's own Back gesture: that leaves cooking mode and keeps the place (on All steps it goes back to the step).
    - The page listens with Blazor's `ontouchstart`, `ontouchend` and `ontouchcancel`, on `.cook`, which covers the whole page part of the window, edge to edge (see "Full height" below): a swipe works wherever it starts on the page under the app header and above the timers bar, also below, beside and on the buttons, and in the strips beside the column in landscape. The app header, the update and retry banners (above the page) and the timers bar do not take a swipe.
    - A swipe changes the screen and the kept place like a button, adds no history entry (but the one that opens All steps, below), and moves the focus to the new heading.
- **Full height:** the page is as high as the visible window (`100dvh`, with `100vh` where `dvh` is not known), also when the phone's address bar shows or hides, and Back and Next sit 1 rem above the bottom of the window, or above the timers bar when it shows. The app header stays on top.
    - `#app:has(.cook)` joins `#app:has(.timer-bar)` ([Step timers](step-timers.md)): a column of at least `100dvh`, with `main` taking the rest of the height. `.app-main:has(> .cook)` has no padding and no 40 rem limit, and `.cook` takes the height that is left. Its side padding is `max(1rem, (100% - 40rem) / 2)`: the text keeps a column of 40 rem in the middle of a wide window, with or without a timers bar, and on a phone it is 1 rem from each edge. From 840 x 480 px it is 72 rem, with the ingredients beside the step ([Wide layout](wide-layout.md)). On paper `print.css` makes the page a plain block again, with no side padding ([Printing](printing.md)).
    - `.cook-nav` is the last child of `.cook`, after the `.cook-screen` (`.cook-body` on a wide step) that takes the free height, and has `margin-top: auto`, so the buttons sit at the bottom of the screen whatever the text's height. A screen taller than the window makes the page scroll, and the buttons follow the content, 1 rem above the bottom of the page and, at the end of the scroll, above the timers bar. They are not pinned: Back and Next (56 px plus 1 rem) over a timers bar of up to 145 px would leave little room for the text on a phone in landscape.
- **Swipe hint:** a pulsing arrow on each side of the screen tells the cook that a swipe works. It is one cue next to the Back and Next buttons.
    - On every entry into cooking mode, when the recipe has loaded, a round arrow shows halfway down on each side: a "next" arrow on the right and a "back" arrow on the left. They pulse sideways three times and fade out at about 4 s. They stay gone until the next entry into cooking mode (the page is opened again, also after a reload). A move to another screen does not start the hint again.
    - The ingredients screen shows only the right arrow (nothing comes before it). The overview shows none, as a swipe does nothing there.
    - The arrows take no touch (`pointer-events: none`), so a tap or a swipe that starts under one reaches the page.
    - A device with a mouse (`hover: hover` and `pointer: fine`) shows no arrows, as a mouse cannot swipe. Under "reduce motion" the arrow does not move: it stays still and fades out in the same time.
    - A screen reader gets a sentence as hidden text (not on the overview; the arrows are `aria-hidden`): "Use the Back and Next buttons to move between screens. Without a screen reader you can also swipe left for the next screen and right for the one before." It leads with the buttons because a one-finger swipe moves a screen reader's own focus, so it does not reach the page.
    - The CSS animation does all the timing, so there is no timer or state in the page. The arrows stay in the markup on every screen, and `visibility` (not `display`) hides one where it does not apply, because `display` would start the animation again.
    - Each arrow is a 48 px disc in `--panel` with an `--edge` ring and a `--text` chevron. The contrast of these pairs is in [Theme](theme.md), and `ThemeTests` hold the pairs the arrow uses (`text` on `panel`, `edge` on `bg` and `panel`). The fade starts at 3 s, so the arrows keep their full contrast while they show.
- **Motion:** only the screen between the buttons moves. The progress bar and the Back and Next row stay in place, as the same elements ([record 11](../decisions/20261208-cooking-mode.md#11-do-the-back-and-next-buttons-slide-with-the-step)): they are drawn outside the keyed `cook-screen`, and so is the ingredients column of a wide screen (it keeps its scroll from step to step). A new screen slides in 24 px from the side it is on, with a fade, in 200 ms: from the end for a screen later in the row (Next, a swipe to the left, All steps), from the start for an earlier one (Back, a swipe to the right, a row of the overview). The first screen after the load does not slide, and the page itself fades in after a change of page (not when the app starts on cooking mode). Under "reduce motion" it is a 150 ms fade. See [Motion](motion.md).
- **All steps:** reached from a button on every screen and after the last step. It lists the ingredients with how many are ticked, then every step (under "Prep" and "Cook" when the recipe has them) with its number, its first line (plain, with no amounts), and its timer's time left, "Paused" or "Done". The step the cook is on has a filled number, bold text and `aria-current="step"`. A tap on a row opens that screen. "Finish" removes the kept place and returns to the recipe. Opening it (the button, Next or a swipe on the last step) adds one history entry at the same address, and the phone's Back and the X return to the step the cook was on ([record 12](../decisions/20261208-cooking-mode.md#12-what-do-back-and-the-x-do-on-all-steps), [record 13](../decisions/20261208-cooking-mode.md#13-do-next-and-a-swipe-on-the-last-step-behave-like-the-all-steps-button)); see "The phone's Back button".
- **Full screen:** a round button in the top row, before All steps (`Components/FullScreenButton.razor`, [record 14](../decisions/20261208-cooking-mode.md#14-can-a-cook-hide-the-browsers-bars-in-cooking-mode)). A tap calls `requestFullscreen()` on the page (`rsipe.fullscreen.toggle` in `js/app.js`), which hides the browser's bars: it is the one way a page can hide the address bar of a PC browser, and on a phone it also hides the status and navigation bars. A second tap, Esc or the phone's Back ends it; so does leaving cooking mode (the button calls `release` when it goes away).
    - The button has the label "Full screen", `aria-pressed` and a 44 px target, and follows the browser's `fullscreenchange` event, so an exit by Esc or Back shows in it.
    - It is not there when the browser has no Fullscreen API (`document.fullscreenEnabled`), or when the window is full screen already another way (F11, or an app that opens in full screen: `display-mode: fullscreen`).
    - On Android the first Back in full screen ends full screen and does not close cooking mode: that is the browser's own behaviour (seen in Chrome 158 and Firefox 162 on an Android phone). The swipe, the Back and Next buttons and the screen lock work as before.
    - It asks the browser after a `Task.Yield()`, as the update banner does, so it adds nothing to the start ([Fast start](../fast-start.md)). A refused request is a warning in the console.
- **Close (the X):** on the ingredients or a step it returns to the recipe page and keeps the place. After "Start" it does the same as the phone's Back button (below). A second tap before the page has gone does nothing, so it cannot go back twice. On All steps it returns to the step the cook was on (the ingredients when none).
- **The timers bar** stays at the bottom. While cooking mode is open (`CookingStore.IsOpen`), a tap on a bar row of the same recipe and the same variation does not navigate: `CookingStore.ShowStep` tells the page, which shows that step's screen. So the tap adds no history entry. A row of another recipe, or of another variation of it, opens its recipe page, as everywhere else.
- **The phone's Back button** leaves cooking mode and returns to the recipe page; on All steps it returns to the step the cook was on.
    - A move between screens (a button, a swipe, a row of the overview) changes the page's state only and adds no history entry: with one entry per step, leaving a 20-step recipe would take 20 presses. The one exception is All steps.
    - **All steps** pushes one more entry at the same address (`Navigation.NavigateTo` with the history state `CookingStore.OverviewFromRecipePage`, or `CookingStore.OverviewNotFromRecipePage` when the cook's entry is not `FromRecipePage`). The phone's Back pops it, and the page (`OnLocationChanged`) shows the step the cook was on. `CookingHistory` (`Services/CookingHistory.cs`) does the history work for the page: it pushes and pops the entries, replaces the cook's entry on Close and Finish, and tells the page which move the router made (`HistoryMove`). The X, a row of the overview and a tap on a timers bar row pop it with `history.back()` and show their screen at once. A kept All steps screen that opens from "Start" (the cook left through the header and started again) gets its entry at the load. After a reload Blazor has no history state until the first move, so `CookingHistory` reads the real state of the top entry from the browser (`BrowserHistory.EntryState`, `rsipe.history.entryState()` in `js/app.js`) and knows its entries as before the reload ([record 15](../decisions/20261208-cooking-mode.md#15-what-does-cooking-mode-do-after-a-reload-on-all-steps)). A reload on All steps still shows it, Back shows the step and the X and "Finish" leave as without a reload. An All steps entry under a kept screen that is not All steps is popped at start. Forward onto the entry shows All steps again. "Finish" leaves cooking mode: it goes back two entries (`history.go(-2)`) after "Start", so the recipe page is in the history once; for another entry state it pops "All steps" and then replaces the cook's entry with the recipe page, as Close does for a cook's entry that is not known to follow the recipe page.
    - "Start" opens `recipes/{id}/cook` (with `?variation=N` for a variation) as a new history entry on top of the recipe page, with the history state `CookingStore.FromRecipePage`. So Back lands on the recipe page.
    - Close then goes one step back too (`BrowserHistory.Back`, the browser's `history.back`), so the recipe page is in the history once, and Back from it leaves for the page before it, not for cooking mode. The same goes for a recipe without steps, which sends the cook back to the recipe page.
    - When the page does not know it was opened from the recipe page, Close replaces the address with the recipe page instead. That is the case for a typed address.
    - A recipe opened from the [Find page](find.md) (`?from=find`) opens cooking mode at `recipes/{id}/cook?from=find`, and the replaced address keeps it, also after a reload, so the recipe page's Back still goes to the Find page (its accessible name is "Back to Find recipes").
    - For a typed address, Back goes to the page that was open before it was typed.
    - The "‹ Back" [back button](navigation.md#the-back-button) above a recipe that is still loading, or that failed to load, goes back when the recipe page is the entry before it (after "Start"), and else opens the recipe page as a new entry ([History entries](navigation.md#history-entries)).
- **Focus:** each screen change moves the keyboard focus to the screen's heading, so a screen reader reads the new step.

## Words and access

All text is in both resource files. Real buttons, links and checkboxes. Targets are 44 to 56 px (44 for Close and All steps), with a visible keyboard focus. The labels hold the visible text: Back and Next are "Back" and "Step 3". The progress bar is a native `<progress>` with a label, with no inline style (the CSP allows none). Colours are palette variables, so contrast holds in both themes ([Theme](theme.md)). At 320 px wide and at 200% zoom nothing scrolls sideways.

## Translated recipes

Cooking mode shows the recipe in the reader's language when a machine translation exists, and follows the choice made on the recipe page ("Show original"). The ingredients screen has the same note and button. See [Translations](translations.md).

## Not here yet

Ticks on steps (the kept text and the overview's number circles leave room for them), reading steps aloud, a free kitchen timer, cooking mode shared between devices, and offline use of a recipe that has no copy on the device ([Offline recipes](offline-recipes.md)).

## Files

- Motion: `src/RSipe.Client/Pages/CookingPage.razor` (with `CookingPage.Loading.cs`; the `cook-screen` wrapper, keyed by the screen, and the side it slides from; the progress bar and `cook-nav` outside it), `src/RSipe.Client/Services/BrowserHistory.cs` (with `rsipe.history.entryState` in `src/RSipe.Client/wwwroot/js/app.js`), `src/RSipe.Client/Services/CookingStore.cs` (the history states), `src/RSipe.Lib/Cooking/CookingScreen.cs` (`IsAfter`), `src/RSipe.Client/wwwroot/css/motion.css` (`.cook-screen`) and `src/RSipe.Client/wwwroot/css/step-timers-and-cooking-mode.css` (`.cook`)
- Diet and allergen row: `src/RSipe.Client/Components/RecipeLabelRow.razor` (see [Diet and allergen icons](diet-and-allergen-icons.md))
- Variations: `src/RSipe.Client/Components/LineMark.razor`, `src/RSipe.Client/Components/VariationCodeIcon.razor` (the code's icon in the header), `src/RSipe.Lib/Recipes/RecipeVariations.cs`; the places and the stored text in `src/RSipe.Lib/Cooking/` carry the variation
- `src/RSipe.Lib/Cooking/` (`CookingScreen`, `CookingSwipe`, `CookingPlace`, `CookingPlaces`, `CookingText`, `CookingSteps`), `src/RSipe.Lib/Recipes/IngredientGroup.cs`, `src/RSipe.Lib/Recipes/ServingRules.cs`, `src/RSipe.Lib/Recipes/Scaling.cs`
- Full screen: `src/RSipe.Client/Components/FullScreenButton.razor`, `src/RSipe.Client/wwwroot/js/app.js` (`rsipe.fullscreen`), `tests/js/app-fullscreen-install.test.mjs`, `tests/RSipe.App.Tests/BrowserBarsTests.cs`
- `src/RSipe.Client/Pages/CookingPage.razor` (the screens and the swipe), `src/RSipe.Client/Pages/CookingPage.Loading.cs` (the load, the kept place and the translation switch), `src/RSipe.Client/Services/CookingHistory.cs` (the history entries; `ICookingBrowser` lets a test stand in for the browser), `src/RSipe.Client/Components/CookingTopBar.razor`, `CookingHints.razor`, `CookingStepBody.razor` and `CookingNav.razor` (the top bar, the swipe hint, a step with its timer, and the Back and Next row), `src/RSipe.Client/Components/CookingIngredients.razor`, `src/RSipe.Client/Components/CookingOverview.razor`, `src/RSipe.Client/Components/StepText.razor`, `src/RSipe.Lib/Recipes/StepAmounts.cs`, `src/RSipe.Client/Pages/RecipePage.razor` (with its `RecipePage.*.cs` files)
- `src/RSipe.Client/wwwroot/js/step-timers.js`, `src/RSipe.Client/wwwroot/css/step-timers-and-cooking-mode.css` (the "Cooking mode" block), `src/RSipe.Client/wwwroot/css/print.css` (cooking mode on paper), `src/RSipe.Client/Resources/Strings.resx`, `src/RSipe.Client/Resources/Strings.nl.resx`
- `tests/RSipe.Lib.Tests/Cooking/` (also `CookingSwipeTests`), `tests/RSipe.Lib.Tests/Recipes/IngredientGroupTests.cs`, `tests/RSipe.App.Tests/CookingHistoryTests.cs`, `tests/js/app-print.test.mjs` (`rsipe.zoomedIn`)
