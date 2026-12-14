# Cooking mode

"Start" on a recipe opens cooking mode: one screen at a time, in large text, for a cook at the stove. First the ingredients to tick off, then one screen per step with its timer, then an overview of all steps. The screen stays on while the cook uses it.

Cooking mode lives in the app on the device. It reads the recipe through the existing `GET` call, so it has no API, no table and no migration.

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
    Overview --> Ingredients: the ingredients row
    Overview --> Step: a step row
    Overview --> [*]: Finish
    Ingredients --> [*]: Close
    Step --> [*]: Close
    Overview --> [*]: Close
```

```mermaid
block-beta
    columns 4
    close["(x)"] name["Chicken satay with rice"]:2 all["All steps"]
    bar["progress: step 4 of 7"]:4
    title["Cook · Step 4 of 7"]:4
    text["Fry the skewers for 10 minutes. Turn them now and then."]:4
    timer["7:42"]:2 ctl["(pause) (stop)"]:2
    back["Back · Step 3"]:2 next["Next · Step 5"]:2
```

- **Start:** a wide button on the recipe page, under the tiles, for a recipe with at least one step in the picked variation. The recipe page's servings carry over: cooking mode shows the amounts for them. To cook for another number of people, go back, change the servings and tap Start again.
- **Ingredients:** the diet and allergen row of the picked variation ([Diet and allergen icons](diet-and-allergen-icons.md)) is under the servings line, above the food rules block. The step screens and the overview don't have it. Then the lines as on the recipe page (same order, same section headings), scaled to the servings, with "Scaled from" when they differ. A recipe in pieces counts [batches](recipes.md#batches): the line above the list reads "2 batches (50 pieces)" and "Scaled from 1 batch". Each line is a checkbox of at least 48 px. A ticked line is struck through and muted, so its state shows by the box and the line, not by colour alone.
- **A step:** "Prep" or "Cook" (for a prep-first recipe) and "Step 4 of 7" above the text, a progress bar, and the text at 1.625 rem (26 px at 100%), with its line breaks. Where the step names an ingredient for the first time in the recipe, its amount follows the name in brackets and bold, scaled to the servings ([Amounts in steps](recipes.md#amounts-in-steps)); "first" is the recipe's first, not the first on the open screen, so a step looks the same here as on the recipe page. The numbers are those of the recipe page, where the prep steps come first. A step of 1 minute or more shows its [step timer](step-timers.md), larger. Back and Next are buttons of 56 px that name the step they go to. Back on step 1 goes to the ingredients, and Next on the last step opens the overview.
- **Swipe:** a swipe moves between screens. The buttons stay: they are the way without a gesture.
    - A swipe to the left on the ingredients or a step does the same as Next. A swipe to the right on a step does the same as Back. On the ingredients, which have no screen before them, a right swipe does nothing. The overview is not in the row of steps, so a swipe there does nothing.
    - A swipe is a mostly sideways move of at least 60 px (`CookingSwipe`). The sideways part must be at least twice the vertical part, so scrolling a long step never turns the page, and a tap does nothing.
    - Only one finger counts, so a pinch is not a swipe. While the page is pinched larger (`BrowserZoom`, `visualViewport.scale` above 1.01), a sideways drag moves the zoomed view and is not a swipe, so a cook who zooms in can still read along the text.
    - `overscroll-behavior-x: none` on the page (`html:has(.cook)`) stops a desktop browser from taking the sideways drag as its own Back swipe. A swipe that starts at the very edge of the screen may be the phone's own Back gesture (Android gesture navigation, Safari's left edge): that leaves cooking mode and keeps the place.
    - The page listens with Blazor's `ontouchstart`, `ontouchend` and `ontouchcancel`, on `.cook`, which covers the whole page part of the window, edge to edge (see "Full height" below): a swipe works wherever it starts on the page under the app header and above the timers bar, also below, beside and on the buttons, and in the strips beside the column in landscape. The app header, the update and retry banners (above the page) and the timers bar do not take a swipe.
    - A swipe changes the screen and the kept place like a button, adds no history entry, and moves the focus to the new heading.
- **Full height:** the page is as high as the visible window (`100dvh`, with `100vh` where `dvh` is not known), also when the phone's address bar shows or hides, and Back and Next sit 1 rem above the bottom of the window, or above the timers bar when it shows. The app header stays on top.
    - `#app:has(.cook)` joins `#app:has(.timer-bar)` ([Step timers](step-timers.md)): a column of at least `100dvh`, with `main` taking the rest of the height. `.app-main:has(> .cook)` has no padding and no 40 rem limit, and `.cook` takes the height that is left. Its side padding is `max(1rem, (100% - 40rem) / 2)`: the text keeps a column of 40 rem in the middle of a wide window, with or without a timers bar, and on a phone it is 1 rem from each edge. On paper `print.css` makes the page a plain block again, with no side padding ([Printing](printing.md)).
    - `.cook-nav` has `margin-top: auto`, so the buttons sit at the bottom of the screen whatever the text's height. A screen taller than the window makes the page scroll, and the buttons follow the content, 1 rem above the bottom of the page and, at the end of the scroll, above the timers bar. They are not pinned: Back and Next (56 px plus 1 rem) over a timers bar of up to 145 px would leave little room for the text on a phone in landscape.
    - A desktop window gets the same layout.
- **Swipe hint:** a pulsing arrow on each side of the screen tells the cook that a swipe works. It is one cue next to the Back and Next buttons.
    - On every entry into cooking mode, when the recipe has loaded, a round arrow shows halfway down on each side: a "next" arrow on the right and a "back" arrow on the left. They pulse sideways three times and fade out at about 4 s. They stay gone until the next entry into cooking mode (the page is opened again, also after a reload). A move to another screen does not start the hint again.
    - The ingredients screen shows only the right arrow (nothing comes before it). The overview shows none, as a swipe does nothing there.
    - The arrows take no touch (`pointer-events: none`), so a tap or a swipe that starts under one reaches the page.
    - A device with a mouse (`hover: hover` and `pointer: fine`) shows no arrows, as a mouse cannot swipe. Under "reduce motion" the arrow does not move: it stays still and fades out in the same time.
    - A screen reader gets a sentence as hidden text (not on the overview, where the arrows are hidden too; the arrows are `aria-hidden`): "Use the Back and Next buttons to move between screens. Without a screen reader you can also swipe left for the next screen and right for the one before." It leads with the buttons because a one-finger swipe moves a screen reader's own focus, so it does not reach the page.
    - The CSS animation does all the timing, so there is no timer or state in the page. The arrows stay in the markup on every screen, and `visibility` (not `display`) hides one where it does not apply, because `display` would start the animation again.
    - Each arrow is a 48 px disc in `--panel` with an `--edge` ring and a `--text` chevron. The contrast of these pairs is in [Theme](theme.md), and `ThemeTests` hold the pairs the arrow uses (`text` on `panel`, `edge` on `bg` and `panel`). The fade starts at 3 s, so the arrows keep their full contrast while they show.
- **Motion:** a new screen slides in 24 px from the side it is on, with a fade, in 200 ms: from the end for a screen later in the row (the ingredients, then the steps in order, then the overview: Next, a swipe to the left, All steps), from the start for an earlier one (Back, a swipe to the right, a row of the overview). The first screen after the load does not slide, and the page itself fades in after a change of page (not when the app starts on cooking mode). Under "reduce motion" it is a 150 ms fade. See [Motion](motion.md).
- **All steps:** reached from a button on every screen and after the last step. It lists the ingredients with how many are ticked, then every step (under "Prep" and "Cook" when the recipe has them) with its number, its first line (plain, with no amounts), and its timer's time left, "Paused" or "Done". The step the cook is on has a filled number, bold text and `aria-current="step"`. A tap on a row opens that screen. "Finish" removes the kept place and returns to the recipe.
- **Close (the X):** returns to the recipe page and keeps the place. After "Start" it does the same as the phone's Back button (below). A second tap before the page has gone does nothing, so it cannot go back twice.
- **The timers bar** stays at the bottom. While cooking mode is open (`CookingStore.IsOpen`), a tap on a bar row of the same recipe and the same variation does not navigate: `CookingStore.ShowStep` tells the page, which shows that step's screen. So the tap adds no history entry. A row of another recipe, or of another variation of it, opens its recipe page, as everywhere else.
- **The phone's Back button** leaves cooking mode and returns to the recipe page.
    - A move between screens (a button, a swipe, a row of the overview) changes the page's state only and adds no history entry: with one entry per step, leaving a 20-step recipe would take 20 presses.
    - "Start" opens `recipes/{id}/cook` (with `?variation=N` for a variation) as a new history entry on top of the recipe page, with the history state `CookingStore.FromRecipePage`. So Back lands on the recipe page.
    - Close then goes one step back too (`BrowserHistory.Back`, the browser's `history.back`), so the recipe page is in the history once, and Back from it leaves for the page before it, not for cooking mode. The same goes for a recipe without steps, which sends the cook back to the recipe page.
    - When the page does not know it was opened from the recipe page, Close replaces the address with the recipe page instead. That is the case for a tab the browser restored (the page starts again and the history state is not read) and for a typed address.
    - For a restored tab the browser still has the recipe page's entry before it, so the phone's Back works, and the recipe page is in the history twice after Close. For a typed address, Back goes to the page that was open before it was typed.
    - The "‹ Back" [back button](navigation.md#the-back-button) above a recipe that is still loading, or that failed to load, is a plain link to the recipe page: it adds an entry, which is accepted for a rare case.
- **Focus:** each screen change moves the keyboard focus to the screen's heading, so a screen reader reads the new step.

## The timers are the same timers

`StepTimerControl` takes the recipe and the step's number on the recipe page, and the timer's key is `TimerKey(RecipeId, step number, variation)`, so the step numbers are per variation. Cooking mode uses the same control and the same numbers, so a timer started in cooking mode runs on after the cook leaves it and shows on the recipe page and in the bar, and the other way round.

## The screen stays on

```mermaid
sequenceDiagram
    participant Cook
    participant App as App (.NET)
    participant Script as step-timers.js
    participant Browser
    Cook->>App: tap Start
    App->>Script: cooking(true), inside the tap
    Script->>Browser: wakeLock.request('screen')
    Note over Script: idle timer: 30 minutes
    Cook->>Script: touch or key press
    Note over Script: the 30 minutes start again
    Note over Script: 30 minutes pass without a touch
    Script->>Browser: release the lock
    Cook->>Script: touch
    Script->>Browser: wakeLock.request('screen')
    Cook->>App: Close
    App->>Script: cooking(false)
    Script->>Browser: release the lock
```

The screen wake lock is shared with the step timers, which hold it while a running timer ends within the hour. The script has two reasons and keeps the lock while either one wants it:

- **Cooking mode is open and not idle.** The script sees touches and key presses on the whole page (`pointerdown`, `pointerup`, `pointercancel`, `keydown`). After 30 minutes without one it lets the lock go, so a phone left on the counter after dinner locks again. The next touch takes the lock again. The start of a touch only moves the 30 minutes on (a mouse press asks at once). The request waits for the end of the touch: `pointerup`, or `pointercancel` when the touch became a scroll. Safari counts a tap only at its end, and a request still pending from the start would make the request inside the tap skip.
- **A timer that ends within the hour is running** (the timers' reason, `holdScreen`). A running timer keeps the lock after cooking mode closes or goes idle, and cooking mode keeps it after the last timer is gone.

The first request comes inside the tap on "Start", because Safari only grants the first wake lock after a tap. So a recipe page loads the script for every recipe with a step, not only one with a timer. The script asks again when the app is visible again (the browser drops the lock when the page is hidden), and at the next touch when a request was refused. When cooking mode is closed, by the X or the phone's Back button, it lets the lock go.

An iPhone home-screen app gets the wake lock from iOS 18.4. On an older iOS the screen dims as usual.

## A variation

"Start" opens cooking mode in the variation picked on the recipe page ([Variations](recipes.md#variations)): the address is `recipes/{id}/cook?variation=2`, and no query is the original. The ingredients, the steps (with their swapped and dropped names), the amounts and the overview are those of that variation (`RecipeVariations.Apply`), and the header shows its icon and name after the recipe's. An ingredient says "(instead of {name})" or "(added)". A timer started here belongs to the variation. Close returns to the recipe page at the same variation. An address with a number no variation has opens the original. A variation that another member added ([Contributed variations](contributed-variations.md)) has a negative number, such as `?variation=-12`, and works the same.

## Food rules

For a member with [food rules](food-rules.md), the ingredients screen has the same collapsible block as the recipe page above the lines (open while a line is avoided), and each line has its word: "avoid" with a strike-through, "check" or "don't like". A step screen strikes the name of an avoided ingredient in the step text, and shows "Leave out {name}" above the text. Ticking a struck line works as for any line. The rules come from `FoodRulesStore`: the page does not wait for them, and draws the marks when they arrive.

## The place is kept

The current screen, the ticked ingredients and the servings are kept on the device per recipe, as plain text in `localStorage` (`rsipe.cooking`, `CookingText`): a version, then one record per recipe with the recipe id, the recipe's `Version`, the time of the last change, the servings (a whole number, or a half with a full stop: `12.5` for half a batch of 25), the screen, the ticked ingredient positions and, in `v2`, the variation (0 for the original, a negative number for a [contributed variation](contributed-variations.md)). A place belongs to the recipe, its version and the variation; a recipe keeps one place, so cooking another variation of it replaces the place. A `v1` text, from before variations, reads as the original. The release before variations drops a `v2` text, so after a revert the kept places are lost, not misread. The release before batches skips a record with a half (`12.5`) and keeps the others. A place kept before batches may hold a value off the batch values (26 pieces for a yield of 25): the cooking page shows the nearest batch value (`ServingRules.Fit`). The ticked positions count the picked variation's ingredient lines. So a reload, a restart or a tab that the phone closed comes back to the same screen.

- Close keeps the place. "Finish" removes it.
- A place is dropped when the recipe's `Version` changed (the steps may have moved), after 24 hours without a change, and when the text is damaged (a damaged record never takes the others along). At most 10 recipes keep a place.
- Every end of a session removes every place (`CookingStore.Clear`, called by `AccountStore.SignedOutAsync` with the step timers' `ClearAsync`): signing out, leaving RSipe, and a 401 on any page. A place says which recipe the member cooked, and that recipe may be a draft.
- A tap on Start opens the kept place of that recipe, with the servings picked now. The recipe page's servings start at the recipe's yield each time it opens, so after Close a new tap on Start shows the amounts for the yield, with the kept screen and ticks. An address typed or restored by the browser (`recipes/{id}/cook`) opens the kept place with its own servings. The cooking page loads the recipe again, so when the recipe is saved between the recipe page's load and the tap, its `Version` has changed and the place is not found: cooking mode then starts on the ingredients at the recipe's yield.

The text starts with a version so a later version can add fields, such as ticked steps, and still read this one. The rules (24 hours, the version, 10 recipes) are in `CookingPlaces`.

The places belong to one window, as the timers do: each window of the app keeps its own list and writes the whole list, so with the app open in two windows at once (the installed app and a browser tab), a window overwrites the places the other one kept at its next write. A place holds a recipe id and ticks, no names. Use one window while cooking.

## Fast start

Cooking mode follows [Fast start](../fast-start.md):

1. Before the first render, `CookingStore` is only resolved and subscribed to (by `AccountStore`, the timers bar and the page that injects it, with an empty constructor); nothing is read from storage. The cooking page loads its recipe, reads its kept place and loads the timer script after its first render, behind `Task.Yield()`, as `RecipePage` does. The app can start on `recipes/{id}/cook`, for a tab the browser restored.
2. The kept places are read the first time a place is asked for, plain text with no JSON.
3. The timer script also loads on a recipe page with a step, so the tap on Start needs no wait, and on the cooking page itself.

## Words and access

All text is in both resource files. Real buttons, links and checkboxes. Targets are 44 to 56 px (44 for Close and All steps), with a visible keyboard focus. The labels hold the visible text: Back and Next are "Back" and "Step 3". The progress bar is a native `<progress>` with a label, with no inline style (the CSP allows none). Colours are palette variables, so contrast holds in both themes ([Theme](theme.md)). At 320 px wide and at 200% zoom nothing scrolls sideways.

## Not here yet

Ticks on steps (the kept text and the overview's number circles leave room for them), reading steps aloud, a free kitchen timer, cooking mode shared between devices, and offline use of a recipe that was not loaded.

## Files

- Motion: `src/RSipe.Client/Pages/CookingPage.razor` (the `cook-screen` wrapper, keyed by the screen, and the side it slides from), `src/RSipe.Lib/Cooking/CookingScreen.cs` (`IsAfter`), `src/RSipe.Client/wwwroot/css/app.css` (`.cook-screen`, `.cook`)
- Variations: `src/RSipe.Client/Components/LineMark.razor`, `src/RSipe.Client/Components/VariationCodeIcon.razor` (the code's icon in the header), `src/RSipe.Lib/Recipes/RecipeVariations.cs`; the places and the stored text in `src/RSipe.Lib/Cooking/` carry the variation
- `src/RSipe.Lib/Cooking/` (`CookingScreen`, `CookingSwipe`, `CookingPlace`, `CookingPlaces`, `CookingText`, `CookingSteps`), `src/RSipe.Lib/Recipes/IngredientGroup.cs`, `src/RSipe.Lib/Recipes/ServingRules.cs`, `src/RSipe.Lib/Recipes/Scaling.cs`
- `src/RSipe.Client/Pages/CookingPage.razor`, `src/RSipe.Client/Components/CookingIngredients.razor`, `src/RSipe.Client/Components/CookingOverview.razor`, `src/RSipe.Client/Components/StepText.razor`, `src/RSipe.Lib/Recipes/StepAmounts.cs`, `src/RSipe.Client/Pages/RecipePage.razor`
- `src/RSipe.Client/Services/CookingStore.cs`, `src/RSipe.Client/Services/BrowserHistory.cs`, `src/RSipe.Client/Services/BrowserZoom.cs`, `src/RSipe.Client/wwwroot/js/app.js` (`rsipe.zoomedIn`), `src/RSipe.Client/Services/StepTimerService.cs`, `src/RSipe.Client/Services/StepTimerScript.cs`, `src/RSipe.Client/Layout/StepTimerBar.razor`, `src/RSipe.Client/Components/RecipeText.cs` (`TimerRowState`)
- Diet and allergen row: `src/RSipe.Client/Components/RecipeLabelRow.razor` (see [Diet and allergen icons](diet-and-allergen-icons.md))
- Food rules: `src/RSipe.Client/Components/FoodRuleBlock.razor`, `RuleLine.razor`, `src/RSipe.Client/Services/FoodRulesStore.cs`, `src/RSipe.Lib/Food/`
- `src/RSipe.Client/Services/AccountStore.cs` (clears the places at a session end), `tests/RSipe.App.Tests/SessionEndTests.cs`
- `src/RSipe.Client/wwwroot/js/step-timers.js`, `src/RSipe.Client/wwwroot/css/app.css` (the "Cooking mode" block), `src/RSipe.Client/wwwroot/css/print.css` (cooking mode on paper), `src/RSipe.Client/Resources/Strings.resx`, `src/RSipe.Client/Resources/Strings.nl.resx`
- `tests/RSipe.Lib.Tests/Cooking/` (also `CookingSwipeTests`), `tests/RSipe.Lib.Tests/Recipes/IngredientGroupTests.cs`, `tests/js/step-timers.test.mjs`, `tests/js/app-print.test.mjs` (`rsipe.zoomedIn`), `tests/RSipe.App.Tests/RecipeTextTimerTests.cs` (`TimerRowState`; uses `Support/EnglishWords.cs`)
