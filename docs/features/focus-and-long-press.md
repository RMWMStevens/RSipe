# Focus rings and long press

The keyboard focus ring and what a long press does on a button, a link and a picture are set in `css/app.css` and `js/app.js`, next to the palettes of the [Theme](theme.md).

## The focus ring

A text field, a text box and a select show a 2 px outline in `--accent`, 1 px inside their edge: they show it after a tap too. Everywhere else the ring is 3 px in `--focus`: 3 px outside a link, a button, a `summary`, a chip, a part of a pill, a photo tile or a slider's handle, 2 px outside a tick box, a radio button or a switch, 3 px inside a row of the sort sheet and of the account page's card of places, 1 px outside "RSipe" and the top bar's buttons, which sit 4 px under the top of the window, and 3 px inside a pinned card and a tab of the [bottom bar](main-navigation.md). On the update banner it sits 6 px inside, in `--on-accent`: the banner spans the full width, so a ring outside it would run off the window. A banner's close button has the ring 5 px inside, in `--on-accent`, or in `--warning` on the "Not connected" notice. The Install button has it 2 px outside, in `--on-accent`. The colours are in [Looks and palettes](palettes.md). A page's heading shows no ring, except the list title of the start screen and of Find after "Show n recipes" or a removed chip puts the focus on it (`.title-ring`).

## A control that is off during its call

A control that is off only because its call runs (a Save, Add, Remove, Move, Send code, the week's Earlier and Later, the Settings switches and time pick, the Share dialog's author switch, the editor's photo field) has `aria-disabled="true"`, not `disabled`: a disabled control drops the keyboard focus to the page, so the next Tab starts at the top ([record 7 of Buttons and focus](../decisions/20261213-buttons-and-focus.md#7-which-way-do-buttons-that-are-off-during-a-call-keep-their-focus), [record 9 of Buttons and focus](../decisions/20261213-buttons-and-focus.md#9-how-do-the-settings-tick-boxes-and-the-time-pick-behave-while-their-call-runs)). It looks as `disabled` does (`[aria-disabled="true"]` next to `:disabled` in `css/page-top-and-buttons.css`, `account-shopping-and-groups.css` and `motion.css`, `.set-switch input[aria-disabled="true"]` in `menus-and-settings.css`, `.input[aria-disabled="true"]` in `editor-fields-and-notices.css`, and `.share-switch input[aria-disabled="true"]`, `.photo-pick` and `.photo-tile` with such an input in `share-dialog-and-recipe-list.css`). A tap, Enter or Space on it does nothing until the call ends: `app.js` stops the click in the capture phase of `window`, before Blazor's handlers and before a form submits. A prevented click on a tick box leaves it as it was, with no change event; a click on its label reaches the box as a click and is stopped too. A pick on a select that is off is undone as well: a change cannot be cancelled, so `app.js` puts the value back from the option Blazor marked `selected` and stops the event, so Blazor never sees the pick (also a pick from a phone's picker). A control that is off for another reason (the first swap's Move up, "Send a new code" while its wait runs) stays `disabled`, with `aria-disabled` added when the call also turns it off. `UiTextTests.Controls_DoNotSetDisabledFromTheBusyFlagAlone` fails on a `<button disabled="@_busy">`, and on an `input` or `select` with one. `SaveButton` takes its `Disabled` parameter the same way. While the server is unreachable, the controls that need it (share, pin, sign out, delete account, the editor's delete and Publish, the box photo and the like) have only `aria-disabled`, not `disabled`, so a lost connection does not drop the focus.

## The page's title and the tab's name

`Layout/FocusAfterStart.razor` runs after the first render and after each page change:

- **The tab's name** is "{page} - RSipe" in the app's language. A page named after a record gets a general word (a group is "Group", a product "Product"), because the record is not loaded yet. The recipe page names the tab after its recipe alone ([Printing](printing.md)). `UiTextTests.EveryPageWithARoute_HasABrowserTitle` fails on a new page without a name.
- **The focus** goes to the page's `h1` (`rsipe.pageFocus.open` in `app.js`), without a scroll, also after a sign-in. It does so for another page, or another record on the same page: not for a new query or a step in the history (a menu, the variation picker, a step's place), where a menu or a field has the focus, and, when a new recipe gets its Id from the server, only if nothing has the focus (`FocusAfterStart.MovesFocus`). It waits for a title that comes with its data, and follows a loading title to the page's own. It never moves the focus once the user pressed a key or tapped, nor away from a control that took it itself.

## Focus after a control goes away

A control that takes itself off the page, or is drawn anew, would drop the focus. It carries `data-focus-next="selector, …"`: the first selector that shows anything takes the focus (`app.js`, `follow`). Of several matches that is the one in the control's old place, else the last. Nothing moves when the focus or a tap went elsewhere.

| Control | The focus goes to |
|---|---|
| Stop in the timers bar or on a scanned product | the next Stop, else the last one, else the page's title, else Back |
| Pause or Start of a timer that ends | that timer's Stop |
| "Back to 4" (servings) | the number of people |
| "Try again" | what the page shows instead, down to its title |
| "Load the newest version" | the page's `h1` |
| A week meal moved to another day | its pencil button |
| "Sign in" | the page's title |

## Focus after a refused save

A form that refuses a save or a send puts the focus on the first wrong field, on every press (`PageFocus.FirstInvalid`): the first shown `[aria-invalid="true"]`, else the first error message (`.field-error`). Where a page can have several forms open (the admin's Ingredients page), it looks only in the refused one. The field's `aria-describedby` has the screen reader read the reason. A field that had the focus already is left first, so it is read again.

## A question before a removal

A question that deletes or removes puts the focus on its safe button ("Keep it"), and `aria-describedby` ties the button to the question's text, so the screen reader reads both (`UiTextTests.QuestionsThatDeleteOrRemove_AreReadWithTheirSafeButton`).

## Focus when a control is replaced

The photo field's empty tile, preview and busy block replace each other. After a pick the focus goes to the stop button of the wait, and when the wait ends (an answer, an error or the stop button) back to the field's file input; after "Remove photo" to the input of the "Add photo" tile ([record 11 of Buttons and focus](../decisions/20261213-buttons-and-focus.md#11-is-the-photo-fields-focus-fixed-too-also-after-a-pick-and-a-remove)). `rsipe.focusIfLost` in `app.js` does it without a scroll, and only when nothing has the focus: a user who typed on in another field while the photo was prepared stays there.

The buttons of the editor's pages 2 and 3 that go away hand the focus on too: see [Recipe editor](recipe-editor.md#keyboard-focus).

## A long press on a control

No tap shows the browser's tap box: `html` sets `-webkit-tap-highlight-color: transparent`, and a pressed control shrinks instead ([Motion](motion.md)). A long press on a control selects nothing and opens no browser menu ([record 1](../decisions/20261214-long-press.md#1-what-does-a-long-press-on-a-button-do), [record 2](../decisions/20261214-long-press.md#2-what-does-a-long-press-on-a-link-styled-as-a-button-do)). **A link or a picture** opens no browser menu either, anywhere in the app ([record 3](../decisions/20261214-long-press.md#3-which-links-lose-the-browsers-link-menu), [record 4](../decisions/20261214-long-press.md#4-what-does-a-long-press-on-a-picture-do)): no "Open in new tab" in the installed app. One rule in `app.css`, next to the focus rules, lists every control (`button`, the food rule block's `summary`, the tab and option roles, and the classes of links and labels that look like buttons) and sets `user-select: none`, `-webkit-touch-callout: none` and the custom property `--press-control`. CSS cannot stop the menu of Chrome and Firefox, so `app.js` calls `preventDefault()` on `contextmenu` when the target is, or is inside, an `a[href]` or an `img`, or when `--press-control` is set on it: the property inherits, so the text and icons inside a control count too (measured on an ASUS Zenfone 9: Chrome 158 and Firefox 162 both honour it for a link and for a picture). The page at `/` has its own stylesheet: its `.button` rule sets the same two and the tap highlight (no `--press-control` and no script).

**Ctrl+click and Shift+click** open in the same tab on the links whose click the app handles itself ([record 7](../decisions/20261214-long-press.md#7-what-do-ctrl-and-shift-click-do)): `BackLink`, `AppTitle`, `TabBar`, `WeekButton`, `ShoppingButton`, `AccountButton`, `LoadState`, `NotFound`, `MakeItPill`, `RecipeAddMenu`, `RecipeMoreMenu`, `StepTimerBar` (only while cooking mode has that recipe open), `ContributedVariationPage`, `DeleteAccount`, `ShoppingPage` and `RecipeVersionPage`. Other links keep the browser's own handling.

- A new class on a link, label or clickable element in a `.razor` file goes into that rule, or into the list of text links and content labels in `tests/js/press-controls.test.mjs`; the test fails on a class in neither.
- **On a touch screen** (`pointer: coarse`) a long press selects only in a text field and in recipe text: the name on the recipe page and in cooking mode (`.recipe-text`), the step text (also `.recipe-text`), the description, the section names, the ingredient lines and cooking mode's lines ([record 6](../decisions/20261214-long-press.md#6-what-can-a-long-press-select)). With a mouse, all text outside the controls stays selectable. A text field keeps the menu (Paste). A recipe's address is copied with [Share → Copy](share-links.md).

## Files

- `src/RSipe.Client/wwwroot/css/app.css` (the focus rules, the press rule and the selection rule), `src/RSipe.Client/Components/RecipeTitle.razor`, `CookingTopBar.razor`, `StepText.razor` (`.recipe-text`), `src/RSipe.Client/wwwroot/js/app.js` (`contextmenu`, the click and change guards for `aria-disabled`, `rsipe.focusIfLost`, `rsipe.pageFocus`, `data-focus-next`)
- `src/RSipe.Client/Layout/FocusAfterStart.razor`, `src/RSipe.Client/Services/PageFocus.cs`, `tests/js/app-focus.test.mjs`, `tests/RSipe.App.Tests/EditorFocusTests.cs`, `tests/RSipe.App.Tests/FocusAfterStartTests.cs`
- `src/RSipe.Client/Components/PhotoField.razor`, `src/RSipe.Client/Pages/RecipeSearchPage.cs` (`FocusTitleAfterRender`, the title's ring)
- `src/RSipe.Client/wwwroot/css/page-top-and-buttons.css`, `account-shopping-and-groups.css`, `motion.css`, `menus-and-settings.css`, `editor-fields-and-notices.css`, `share-dialog-and-recipe-list.css` (the look of `[aria-disabled="true"]`; the title's ring)
- `tests/js/press-controls.test.mjs`, `tests/js/app-history.test.mjs` (the click and change guards), `tests/js/app-connection.test.mjs` (`rsipe.focusIfLost`), `tests/RSipe.App.Tests/UiTextTests.cs`
