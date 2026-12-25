# Cooking mode details

What stands behind the screens of [cooking mode](cooking-mode.md): the step timers, the screen that stays on, a variation, the food rules, the kept place and the fast start.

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

"Start" opens cooking mode in the variation picked on the recipe page ([Variations](variations.md)): the address is `recipes/{id}/cook?variation=2`, and no query is the original. The ingredients, the steps (with their swapped and dropped names), the amounts and the overview are those of that variation, with the member's [swaps](swaps.md) on top (`SwapView.Apply`), and the header shows its icon and name after the recipe's. An ingredient says "(instead of {name})" or "(added)". A timer started here belongs to the variation. Close returns to the recipe page at the same variation. An address with a number no variation has opens the original. A variation that another member added ([Contributed variations](contributed-variations.md)) has a negative number, such as `?variation=-12`, and works the same.

## Food rules

For a member with [food rules](food-rules.md), the ingredients screen (and, in the [wide layout](wide-layout.md), a step screen's side column) has the same collapsible block as the recipe page above the lines (it starts open in the same cases), and each line has its word: "avoid" with a strike-through, "check" or "don't like". A step screen strikes the name of an avoided ingredient in the step text, and shows "Leave out {name}" above the text. Ticking a struck line works as for any line. The rules come from `FoodRulesStore`: the page does not wait for them, and draws the marks when they arrive. With others eating ([Who's eating](whos-eating.md); without a pick, the [default group](group-food-rules.md)) the marks use the member's rules and theirs together (`FoodStore.Checked`), and a line that only others avoid names the person or the group ("milk: Anna", "rule of group {name}"). Above the [spice limit](highest-spice-level.md) the block also says who it is too spicy for. The block ends with the "Not checked" lines for a person who has not accepted or does not share.

## The place is kept

The current screen, the ticked ingredients and the servings are kept on the device per recipe, as plain text in `localStorage` (`rsipe.cooking`, `CookingText`): a version, then one record per recipe with the recipe id, the recipe's `Version`, the time of the last change, the servings (a whole number, or a half with a full stop: `12.5` for half a batch of 25), the screen, the ticked ingredient positions and, in `v2`, the variation (0 for the original, a negative number for a [contributed variation](contributed-variations.md)). A place belongs to the recipe, its version and the variation; a recipe keeps one place, so cooking another variation of it replaces the place. A `v1` text, from before variations, reads as the original. A place kept before batches may hold a value off the batch values (26 pieces for a yield of 25): the cooking page shows the nearest batch value (`ServingRules.Fit`). The ticked positions count the picked variation's ingredient lines. So a reload, a restart or a tab that the phone closed comes back to the same screen.

- Close keeps the place. "Finish" removes it, and so does a saved Cooked in cooking mode when it finishes: the answer arrives with the cook still on "All steps" and no newer sheet open ([Cooked meals](cooked-meals.md)).
- A place is dropped when the recipe's `Version` changed (the steps may have moved), at a save of the recipe in the editor on this device (a save that [waits](offline-drafts.md#a-change-that-waits) keeps the version), after 24 hours without a change, and when the text is damaged (a damaged record never takes the others along). At most 10 recipes keep a place.
- Every end of a session removes every place (`CookingStore.Clear`, called by `AccountStore.SignedOutAsync` with the step timers' `ClearAsync`): signing out, leaving RSipe, and a 401 that ends the session ([Accounts](accounts.md#the-app)). A place says which recipe the member cooked, and that recipe may be a draft.
- A tap on Start opens the kept place of that recipe, with the servings picked now. The recipe page's servings start at the recipe's yield each time it opens, so after Close a new tap on Start shows the amounts for the yield, with the kept screen and ticks. An address typed or restored by the browser (`recipes/{id}/cook`) opens the kept place with its own servings. The cooking page loads the recipe again, so when the recipe is saved between the recipe page's load and the tap, its `Version` has changed and the place is not found: cooking mode then starts on the ingredients at the recipe's yield.

The text starts with a version so a later version can add fields, such as ticked steps, and still read this one. The rules (24 hours, the version, 10 recipes) are in `CookingPlaces`.

The places belong to one window, as the timers do: each window of the app keeps its own list and writes the whole list, so with the app open in two windows at once (the installed app and a browser tab), a window overwrites the places the other one kept at its next write. A place holds a recipe id and ticks, no names. Use one window while cooking.

## Fast start

Cooking mode follows [Fast start](../fast-start.md):

1. Before the first render, `CookingStore` is only resolved and subscribed to (by `AccountStore`, the timers bar and the page that injects it, with an empty constructor); nothing is read from storage. The cooking page loads its recipe, reads its kept place and loads the timer script after its first render, behind `Task.Yield()`, as `RecipePage` does. A recipe in `RecipeMemory` opens in `OnInitialized`; the memory is empty at a start ([Loading](loading.md#recipes-kept-for-the-session)). The app can start on `recipes/{id}/cook`, for a tab the browser restored.
2. The kept places are read the first time a place is asked for, plain text with no JSON.
3. The timer script also loads on a recipe page with a step, so the tap on Start needs no wait, and on the cooking page itself.

## Files

- `src/RSipe.Client/Services/CookingStore.cs`, `src/RSipe.Client/Services/StepTimerService.cs`, `src/RSipe.Client/Services/StepTimerScript.cs`, `src/RSipe.Client/Layout/StepTimerBar.razor`, `src/RSipe.Client/Components/RecipeText.cs` (`TimerRowState`)
- Food rules: `src/RSipe.Client/Components/FoodRuleBlock.razor`, `RuleLine.razor`, `src/RSipe.Client/Services/FoodRulesStore.cs`, `src/RSipe.Lib/Food/`
- `src/RSipe.Client/Services/AccountStore.cs` (clears the places at a session end), `tests/RSipe.App.Tests/SessionEndTests.cs`
- `src/RSipe.Client/wwwroot/js/step-timers.js`, `src/RSipe.Lib/Cooking/` (`CookingPlace`, `CookingPlaces`, `CookingText`)
- `tests/js/step-timers.test.mjs`, `tests/RSipe.App.Tests/RecipeTextTimerTests.cs` (`TimerRowState`; uses `Support/EnglishWords.cs`)
