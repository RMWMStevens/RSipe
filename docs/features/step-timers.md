# Step timers

A step on the recipe page that has a duration of 1 minute or more has a start button. A tap starts a countdown, and the cook can run several timers at once, also across recipes. A bar at the bottom of every app page lists the timers, so they stay in view after the cook leaves the recipe. When a timer ends, the app chimes and vibrates until the cook taps Stop.

Timers live in the app on the device. There is no API, no table and no migration.

## What the cook sees

```mermaid
block-beta
    columns 4
    header["RSipe"]:4
    cook["Cook"]:4
    step3["③ Cook the rice."]:3 start3["(play) 12 min"]
    step4["④ Grill the skewers."]:2 left4["7:42"] ctl4["(pause) (stop)"]
    step5["⑤ Let the meat rest."]:2 done5["(bell) Done"] stop5["Stop"]
    space:4
    bar1["Chicken satay · step 4 · 7:42"]:3 barstop1["(stop)"]
    bar2["Chicken satay · step 5 · (bell) Done"]:3 barstop2["Stop"]
```

- **A step with a timer:** the start button takes the place of " · 12 min" and shows the duration. A step with no duration, or with 0 minutes, has no button. On paper the button is hidden and the step ends with " · 12 min" as text (see [Printing](printing.md)).
- **A running timer:** the time left (`m:ss`, `h:mm:ss` from an hour), a Pause button that becomes Resume, and Stop. Start, Pause and Resume are one `<button>` that changes its look, label and action by state, so the keyboard focus stays on it from Start to Pause. After Stop the Stop button is gone, so the focus goes to the start button. A timer that ends while the focus is on Pause, and Stop in the timers bar or on a scanned product, hand the focus on as [Focus](focus-and-long-press.md#focus-after-a-control-goes-away) says.
- **A done timer:** a bell icon and "Done", with Stop. From a minute after the end it says how long ago: "Done, 5 min ago".
- **The timers bar:** at the bottom of the window on every app page while a timer runs, is paused or is done. One row per timer: a link with the recipe's name and the step number, and beside it the time left or "Done". The time is not in the link's name, so the name is not read again each second ([record 3](../decisions/20261208-step-timers.md#3-is-the-time-left-part-of-a-timer-links-name)). A tap on a row, also on the time, opens that recipe at that step: for the open recipe Blazor's link handling scrolls the step to the top of the window, for another recipe the page loads it and scrolls the step to the middle. While that recipe's [cooking mode](cooking-mode.md) is open, the row shows that step's screen there instead. Stop is on each row, so a ringing timer can be stopped from any page. Above three rows the bar scrolls inside itself. A focused button or link scrolls clear of the bar (`scroll-padding-bottom` on `html`). The bar grows up from its bottom edge (200 ms) when a tap on Start brings the first timer; a bar read from the device at the start of the app, and a new row in a bar that is there already, do not move ([Motion](motion.md)).
- **One timer per step.** A step with a timer shows Pause and Stop, not Start.

Pages without timers or a [short message](short-messages.md) keep their normal layout, except [cooking mode](cooking-mode.md), which is a column as high as the window with or without a bar. With a bar or a message, `#app:has(.timer-bar)` and `#app:has(.message)` make the page a column as high as the window. The bar and the [bottom bar](main-navigation.md) under it are in `.bottom-bars`, which is `position: sticky; bottom: var(--error-bar, 0px)`: it sits at the bottom of a short page, stays at the bottom of the window on a long one (above the [error bar](client-errors.md#the-error-bar) while that shows), and never covers content.

## A timer

```mermaid
stateDiagram-v2
    [*] --> Running: tap Start
    Running --> Paused: Pause
    Paused --> Running: Resume
    Running --> Done: end time reached
    Done --> [*]: Stop
    Running --> [*]: Stop
    Paused --> [*]: Stop
```

A timer is `Running` (it has an end time), `Paused` (it has the time left) or `Done` (it has the end time, and whether the app has sounded the alert for it). The rules are in `TimerSet`, which takes the time as a parameter, so a unit test moves the clock by hand.

A timer belongs to a step by its number (`TimerKey`), so the "Prep ahead" tab of the recipe page, which shows steps with their own numbers, shows the same timers as "All steps". A tap on a bar row scrolls to a step in that list, and a row of another variation opens "All steps" ([Prep ahead](prep-ahead.md)).

**The time left always comes from the end time and the clock,** never from counted ticks. After the app was hidden, the phone was locked, or the browser slowed the page's timers, the next look at the clock is right.

`StepTimerService` ticks once a second while a timer runs, and once in 30 seconds when only done timers are left (to keep "Done, 5 min ago" right). The tick only decides when to look at the clock. `StepTimerBar` draws again on each tick, but the recipe page does not, so typing in the servings field stays smooth. `StepTimerControl` (one per step) draws again only when its own text changes.

## The app in the background

```mermaid
sequenceDiagram
    participant Cook
    participant App as App (.NET)
    participant Script as step-timers.js
    participant Browser
    Cook->>App: tap Start (12 min)
    App->>Script: arm: wake the audio
    App->>Script: holdScreen(true)
    Script->>Browser: wakeLock.request('screen')
    Note over App: end time = now + 12 min, kept in localStorage
    Cook->>Browser: switches to another app
    Browser-->>Script: lock released, page hidden
    Note over App,Browser: the page may stop for a while: no tick runs
    Browser-->>Script: page visible again (visibilitychange)
    Script->>Browser: wakeLock.request('screen')
    Script->>App: onVisible
    App->>App: Settle(now): the end time has passed
    App->>Script: ring(key, end time)
    Script->>Cook: chime and vibration, every 4 s until Stop or 1 minute after the end
```

What a web app can and cannot do on a locked phone:

- **No alert while the page is hidden or the phone is locked.** A browser stops a hidden page's timers after a while (Chrome freezes a background page after 5 minutes, in some versions after 1; an iPhone stops JavaScript soon after the app leaves the screen), and a web page cannot schedule a notification ahead of time. An alert from the background needs a push from the server. RSipe sends push for [freezer reminders](freezer-reminders.md) and [group invitations](group-invitation-notices.md), not for timers ([record 1 of Step timers](../decisions/20261208-step-timers.md#1-what-does-a-step-timer-do-on-a-locked-phone)).
- **So the app keeps the screen on** while a running timer ends within 60 minutes (`TimerSet.ScreenOnWithin`): the phone does not lock by itself. The wake lock is asked for first inside the tap that starts a timer (Safari only allows the first request after a tap), and again each time the app becomes visible, because the browser drops it when the page is hidden. It is let go when no such timer is left. A 2-hour timer alone holds no lock, to spare the battery. [Cooking mode](cooking-mode-details.md#the-screen-stays-on) is a second reason for the same lock: the script keeps it while either reason wants it, so a timer that is running keeps the screen on after cooking mode closes, and cooking mode keeps it on after the last timer is gone.
- **A timer that ended while the app was hidden or the phone was locked** sounds as soon as the browser runs the app again, at the latest when it is visible, and shows how long ago it ended.

The wake lock needs no header change: `Permissions-Policy` does not name `screen-wake-lock`, so it keeps its default, allowed for the page's own origin ([Security headers](security-headers.md)).

## At the end of a timer

`js/step-timers.js` plays the alert:

- **Sound:** two notes made with Web Audio, no audio file. The tap that starts a timer wakes the `AudioContext` (a browser only plays after a tap, except in an installed app), and sets `navigator.audioSession.type = 'playback'` where it exists, so an iPhone's silent switch does not mute the timer.
- **Vibration:** a short buzz with each chime, where the device can: Chrome on Android, while the app is visible. Safari has no vibration API.
- **Repeat:** a chime every 4 seconds until Stop is tapped on the step or in the bar, and quiet 1 minute after the timer ended. The timer then stays "Done" until it is stopped. Timers that end together share one chime. A timer that ended more than a minute ago chimes once.
- **Screen reader:** the bar has a hidden status region that says once "Timer for step 4 of Chicken satay is done." The countdown itself is not read out each second.

## Keeping timers across a restart

The timers are kept as plain text in `localStorage` (`rsipe.timers`, `TimerText`): a version, then one record per timer with the recipe id, the step number, the state, the end time or the time left, whether the alert sounded, the recipe's name and, in `v2`, the variation's number. `v3` adds the box's barcode and is written only while a [box timer](#box-timers) exists: with none, the text stays `v2`. A damaged record is dropped and the others stay, until the end of a session replaces the whole text (below).

The timers belong to one window. Each window of the app keeps its own list and writes the whole list, so with the app open in two windows at once (the installed app and a browser tab), a timer stopped in one comes back at the next write of the other, and rings there. Use one window while a timer runs.

When the app opens again, a timer that ended while it was closed shows "Done, 5 min ago" and sounds once, because its alert was not marked as sounded. A timer that was already done, and had sounded, does not sound again.

Every end of a session removes every timer and silences it, as it forgets the recipe list kept on the device: signing out, signing out on all devices, leaving RSipe, and a 401 that ends the session ([Accounts](accounts.md#the-app)). A timer holds its recipe's name, and that recipe may be a draft that only its author sees. The stored text is replaced also when no timer was readable, so a damaged record's name goes too. Another open window of the app reloads at that moment and writes nothing back ([Accounts](accounts.md#the-app)). Cooking mode's kept places and the shopping list go at the same moments (`AccountStore.SignedOutAsync`).

A timer belongs to a box's barcode (see [Box timers](#box-timers)), or to a recipe id, a variation (0 for the original recipe, a negative number for a [contributed variation](contributed-variations.md)) and a step number: step 2 of the vegan version is not step 2 of the original. A timer started in a variation shows the recipe's name and the variation's in the bar, and its row opens the recipe at that variation (`recipes/{id}?variation=2`, with [guest rules](guest-rules.md) only when it was last opened with them; while cooking mode is open on it, the row jumps to the step there). The stored text is `v2`, which has the variation as an eighth field (`v3` while a [box timer](#box-timers) exists); the reader still reads `v1`, which has none, as the original. When the author reorders the steps after a timer started, the timer keeps its number. The same holds for the variation's number: when the author removes or reorders variations, a running timer points at the variation that now has its number. A contributed variation keeps its number until it is removed.

## Box timers

The page of a scanned box ([Barcode scan](barcode-scan.md)) has a timer for the box's shared cooking time. It is a step timer with another key: `TimerKey.Product(barcode)` has recipe 0, step 1, variation 0 and the box's stored barcode. `TimerSet`, the chime, the screen lock and the stored text treat it as any other timer. Its row in the timers bar is drawn by `Scanning/ProductTimerRow.razor` (the bar loads nothing of it unless a box timer exists), links the box's name to `products/{barcode}`, and shows the time left beside it. The announcement at its end comes from `ScanStrings`. A record whose key does not fit is damaged and dropped: a barcode with a recipe, a step other than 1 or a variation, a barcode that is not in its stored form, or no barcode with recipe 0.

## Fast start

Timers follow [Fast start](../fast-start.md):

1. `StepTimerBar` is in `MainLayout` and draws nothing in the first render.
2. After the first render, behind `Task.Yield()`, `StepTimerService.StartupAsync` reads the stored text (plain text, no JSON). With no timers it stops there: nothing loads.
3. The script `js/step-timers.js` loads with `JSHost.ImportAsync`, once, when a timer exists, when a recipe page shows a step (so the tap on a timer's Start, or on the recipe page's Start, needs no wait), when a recipe is opened at a `#step-` address, when a scanned box's page shows its timer, or when [cooking mode](cooking-mode.md) opens (also on a restored tab).
4. If the script cannot load (offline before its first load, blocked), the timers still count; there is no sound and no screen lock, and the console says why.

## Words and access

All text is in both resource files. Buttons are at least 44 px, with labels that name the step and end with the words the button shows ("Start timer for step 3, 12 min"), so the accessible name holds the visible text. Done is shown by an icon and text, not by colour. The colours are palette variables whose contrast `ThemeTests` holds in every [palette](palettes.md).

## Not here yet

A free kitchen timer, a change of a running timer's length, a choice of sound, timers shared between devices, and an alert on a locked phone, which needs a server push.

## Files

- `src/RSipe.Lib/Timers/` (`StepTimer`, `TimerState`, `TimerKey`, `TimerSet`, `TimerText`, `TimerFormat`, `AgoUnit`)
- `src/RSipe.Client/Services/StepTimerService.cs`, `src/RSipe.Client/Services/StepTimerScript.cs`, `src/RSipe.Client/Services/AccountStore.cs` (clears the timers at a session end)
- `src/RSipe.Client/Components/StepTimerControl.razor` (the `Variation` parameter), `src/RSipe.Client/Components/RecipeText.cs`, `src/RSipe.Client/Components/StepList.razor`
- `src/RSipe.Client/Layout/StepTimerBar.razor`, `src/RSipe.Client/Layout/MainLayout.razor`, `src/RSipe.Client/Pages/RecipePage.razor`, `src/RSipe.Client/Pages/RecipePage.State.cs` (`PrepareTimersAsync`), `src/RSipe.Client/Components/CookingStepBody.razor` (a step with its timer in cooking mode)
- `src/RSipe.Client/Scanning/ProductTimerControl.razor`, `src/RSipe.Client/Scanning/ProductTimerRow.razor` (the box timer)
- `src/RSipe.Client/wwwroot/js/step-timers.js`, `src/RSipe.Client/wwwroot/css/step-timers-and-cooking-mode.css` (the "Step timers" block), `src/RSipe.Client/wwwroot/css/navigation.css` (`.bottom-bars`)
- `tests/RSipe.Lib.Tests/Timers/`, `tests/js/step-timers.test.mjs`, `tests/RSipe.App.Tests/SessionEndTests.cs` (`ClearAsync`), `tests/RSipe.App.Tests/RecipeTextTimerTests.cs` (the timer row texts), `tests/RSipe.App.Tests/ScreenReaderTests.cs` (the link name)
