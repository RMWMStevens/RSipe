# Long press and links

Source: the features "Buttons: no text selection on long press", 2026-12-14, "App without browser toolbars", 2026-12-15, and "Seen nearby: app and client", 2026-12-22. Only Roel's decisions are here.

## 1. What does a long press on a button do?

**Decision:** nothing: no selected text, no Copy toolbar and no tap box over the button (Roel, 2026-12-14, from a note line; alternatives from Roel, 2026-12-18). This holds for every button and every link or label that looks like one. Text elsewhere (recipe text, ingredients, steps, notes) stays selectable.

**Alternatives**
- **Nothing on controls, text stays selectable (chosen).**
- **The browser's default:** no code, but each long press selects a word and shows Copy.
- **No selection anywhere:** a simpler rule, but recipe text cannot be copied.

**Why:** the selection and the box feel strange on a control. On the phones, Chrome and Firefox select the word under the finger, and Chrome first paints its tap box over the whole button (measured on an ASUS Zenfone 9). **Undo:** easy: remove one CSS rule in `app.css`.

**Replaced by** [record 6](#6-what-can-a-long-press-select) (2026-12-22), in part: on touch, only recipe text selects.

## 2. What does a long press on a link styled as a button do?

**Decision:** nothing: the browser's link menu is blocked on every control, for a finger and for a right-click (Roel, 2026-12-14, from the autopilot question). Text and links stay copyable another way.

**Alternatives**
- **Block it everywhere (chosen):** a small script stops the menu on controls, so "Open in new tab" and "Copy link" are gone there.
- Keep the link menu: CSS only, but the menu shows on New recipe, Edit, Back, account and the cards.
- Block it on touch only: right-click on a PC keeps the menu.

**Why:** the menu feels as strange as the selection. A link address that matters is copied another way (a recipe's address with Share → Copy), and text links keep their menu. **Undo:** easy: remove the `contextmenu` listener in `app.js`.

**Replaced by** [record 3](#3-which-links-lose-the-browsers-link-menu) (2026-12-15): text links lose their menu too.

## 3. Which links lose the browser's link menu?

**Decision:** every link in the app, for a finger and for a right-click (Roel, 2026-12-15, from the autopilot question). His words: "Opening in new tabs shouldn't be possible from a PWA imo".

**Alternatives**
- **Every link, finger and right-click (chosen):** one rule, as for [controls](#2-what-does-a-long-press-on-a-link-styled-as-a-button-do). "Open in new tab" and "Copy link" are gone on every link; the text of a link stays selectable, and Ctrl, Shift and middle click on a PC still work.
- The installed app only: a browser tab keeps the menu.
- Touch only: right-click on a PC keeps the menu.

**Why:** no press should open a new tab. **Undo:** easy: the `a[href]` part of the `contextmenu` listener in `app.js`.

**Replaces** [record 2](#2-what-does-a-long-press-on-a-link-styled-as-a-button-do), for text links.

**Replaced by** [record 7](#7-what-do-ctrl-and-shift-click-do) (2026-12-22), in part: Ctrl and Shift click.

## 4. What does a long press on a picture do?

**Decision:** nothing: no "Open image in new tab", "Save image" or "Copy image" (Roel, 2026-12-15, from the autopilot question). It holds for the dish photo, the box photo, the editor preview and the logo.

**Alternatives**
- **Block the menu (chosen):** the same `contextmenu` rule. Measured on an ASUS Zenfone 9: Chrome 158 and Firefox 162 both honour it on a picture.
- Keep the menu: a dish photo can be saved, and "Open image in new tab" stays.

**Why:** as for links; saving a dish photo this way goes. **Undo:** easy: the `img` part of the listener.

## 5. What does a tap on the recipe's source link do?

**Decision:** it keeps opening the source site in a new tab (Roel, 2026-12-15, from the autopilot question).

**Alternatives**
- **Keep the new tab (chosen):** the app stays open behind the site.
- The same window, with the browser's bar: an outside site cannot show inside the app, so Back would be needed to return.

**Why:** an outside site shows with the browser's own bar either way. **Undo:** easy: `target="_blank"` on the source badge.

## 6. What can a long press select?

**Decision:** only the text of a recipe (its name, description, ingredients, steps and notes) and what is typed in a field (Roel, 2026-12-22, from the autopilot question). It holds on a touch screen; a mouse still selects any text.

**Alternatives**
- **Only recipe text (chosen).**
- All text outside the controls.

**Why:** a press on a label opens Copy and a search bar. **Undo:** easy, CSS.

**Replaces** [record 1](#1-what-does-a-long-press-on-a-button-do), in part.

## 7. What do Ctrl and Shift click do?

**Decision:** on links the app handles itself they open in the same tab, and that is accepted (Roel, 2026-12-22, from the autopilot question). The links are listed in [Focus and long press](../features/focus-and-long-press.md#a-long-press-on-a-control), such as Back and the RSipe title.

**Alternatives**
- **Accept it (chosen, recommended):** no code, and it fits his words that a PWA should not open new tabs.
- Make them work: a small script gives the click to the browser, so it opens a new tab or window.

**Why:** few people use these clicks here. **Undo:** easy: a small script.

**Replaces** [record 3](#3-which-links-lose-the-browsers-link-menu), in part.
