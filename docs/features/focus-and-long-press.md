# Focus rings and long press

The keyboard focus ring and what a long press does on a button, a link and a picture are set in `css/app.css` and `js/app.js`, next to the palettes of the [Theme](theme.md).

## The focus ring

The ring is 3 px in `--focus`: 3 px outside a link or a button, 2 px outside a field or a radio button, and 1 px outside the shopping list button and the account button, which sit 4 px under the top of the window. On the update banner it sits 6 px inside, in `--on-accent`: the banner spans the full width, so a ring outside it would run off the window. The import banner's close button has a 3 px ring, 5 px inside, in `--on-accent`. The colours and their contrast are in [Theme](theme.md#the-palettes).

## A button that is off during its call

A button that is off only because its call runs (a Save, Add, Remove, Move, Send code) has `aria-disabled="true"`, not `disabled`: a disabled button drops the keyboard focus to the page, so the next Tab starts at the top ([record 30](../decisions/20261210-navigation.md#30-which-way-do-buttons-that-are-off-during-a-call-keep-their-focus)). It looks as `disabled` does (`[aria-disabled="true"]` next to `:disabled` in `css/page-top-and-buttons.css`, `account-shopping-and-groups.css` and `motion.css`). A tap, Enter or Space on it does nothing until the call ends: `app.js` stops the click in the capture phase of `window`, before Blazor's handlers and before a form submits. A button that is off for another reason (the first swap's Move up, "Send a new code" while its wait runs) stays `disabled`, with `aria-disabled` added when the call also turns it off. `UiTextTests.Buttons_DoNotSetDisabledFromTheBusyFlagAlone` fails on a `<button disabled="@_busy">`. `SaveButton` takes its `Disabled` parameter the same way.

## A long press on a control

A long press on a control selects nothing, paints no tap box and opens no browser menu ([record 1](../decisions/20261214-long-press.md#1-what-does-a-long-press-on-a-button-do), [record 2](../decisions/20261214-long-press.md#2-what-does-a-long-press-on-a-link-styled-as-a-button-do)). **A link or a picture** opens no browser menu either, anywhere in the app ([record 3](../decisions/20261214-long-press.md#3-which-links-lose-the-browsers-link-menu), [record 4](../decisions/20261214-long-press.md#4-what-does-a-long-press-on-a-picture-do)): no "Open in new tab" in the installed app. One rule in `app.css`, next to the focus rules, lists every control (`button`, the food rule block's `summary`, the tab and option roles, and the classes of links and labels that look like buttons) and sets `user-select: none`, `-webkit-tap-highlight-color: transparent`, `-webkit-touch-callout: none` and the custom property `--press-control`. CSS cannot stop the menu of Chrome and Firefox, so `app.js` calls `preventDefault()` on `contextmenu` when the target is, or is inside, an `a[href]` or an `img`, or when `--press-control` is set on it: the property inherits, so the text and icons inside a control count too (measured on an ASUS Zenfone 9: Chrome 158 and Firefox 162 both honour it for a link and for a picture). The page at `/` has its own stylesheet: its `.button` rule sets the same three properties (no `--press-control` and no script).

- A new class on a link, label or clickable element in a `.razor` file goes into that rule, or into the list of text links and content labels in `tests/js/press-controls.test.mjs`; the test fails on a class in neither.
- Text elsewhere stays selectable, also a shopping list line (a `summary` that holds an ingredient), and so does the text of a link: only its menu goes. A text field keeps the menu (Paste). A recipe's address is copied with [Share → Copy](share-links.md). The focus rings are not touched.

## Files

- `src/RSipe.Client/wwwroot/css/app.css` (the focus rules and the press rule), `src/RSipe.Client/wwwroot/js/app.js` (`contextmenu`, the click guard for `aria-disabled`)
- `src/RSipe.Client/wwwroot/css/page-top-and-buttons.css`, `account-shopping-and-groups.css`, `motion.css` (the look of `[aria-disabled="true"]`)
- `tests/js/press-controls.test.mjs`, `tests/js/app-history.test.mjs` (the click guard), `tests/RSipe.App.Tests/UiTextTests.cs`
