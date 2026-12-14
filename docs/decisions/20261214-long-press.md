# Long press on a control

Source: the feature "Buttons: no text selection on long press", 2026-12-14. Only Roel's decisions are here.

## 1. What does a long press on a button do?

**Decision:** nothing: no selected text, no Copy toolbar and no grey box over the button (Roel, 2026-12-14, from a note line). This holds for every button and every link or label that looks like one. Text elsewhere (recipe text, ingredients, steps, notes) stays selectable.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** the selection and the box feel strange on a control. On the phones, Chrome and Firefox select the word under the finger, and Chrome first paints a grey box over the whole button (measured on an ASUS Zenfone 9). **Undo:** easy: remove one CSS rule in `app.css`.

## 2. What does a long press on a link styled as a button do?

**Decision:** nothing: the browser's link menu is blocked on every control, for a finger and for a right-click (Roel, 2026-12-14, from the autopilot question). Text and links stay copyable another way.

**Alternatives**
- **Block it everywhere (chosen):** a small script stops the menu on controls, so "Open in new tab" and "Copy link" are gone there.
- Keep the link menu: CSS only, but the menu shows on New recipe, Edit, Back, account and the cards.
- Block it on touch only: right-click on a PC keeps the menu.

**Why:** the menu feels as strange as the selection. A link address that matters is copied another way (a recipe's address with Share → Copy), and text links keep their menu. **Undo:** easy: remove the `contextmenu` listener in `app.js`.
