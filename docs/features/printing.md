# Printing

A recipe prints as a clean page: dark text on white, in the ingredients-beside-the-steps layout, without the app's top bar, banners or buttons. The recipe page's Print action opens the browser's print dialog, where "Save as PDF" makes the PDF. It is a More menu row on a phone and a direct button on a wide screen. The PDF is named after the recipe.

There is no API, no table and no migration. The print layout is a stylesheet, and the Print action calls the browser.

## What the member sees

```mermaid
block-beta
    columns 4
    back["‹ Back"]:2 edit["(pencil, author, admin)"] more["(⋮ More)"]
    menu["Share (published only) · Print · Pin"]:4
    notice["Printing doesn't work in this app. Open rsipe.com in Safari. … (only there)"]:4
```

- **Print** is in the phone's More menu and as a [direct button on a wide screen](recipe-page.md#direct-actions-on-a-wide-screen), for every signed-in member, not only the author: printing reads the recipe, it does not change it. The action is at least 44 px high, with a printer icon and the word "Print" or "Afdrukken". The phone's top row holds the [back button](navigation.md#the-back-button), then the "+" button (a published recipe), then, for the author and the admin, Edit, then the round More button, which opens [the menu](recipe-page.md#the-more-menu) of Share (a published recipe), Print and [Pin](pins-and-views.md). On a phone the menu closes after the pick, and the focus is back on the More button when the print dialog opens. The phone row is one line at 320, 360 and 390 px ([Recipe page](recipe-page.md)).
- **On paper:** the name (with "Draft" for a draft), the source as text without the address, a [copy](copy-a-recipe.md)'s "Based on" line as text with the author, the description, the [personal notes](personal-notes.md) (the member's own headed "Note"), a row with the type, "Ready in", the [season](seasons.md), the style and spice tiles when set, and the servings, the ingredient column, and the steps.
- **The diet and allergen row prints** under the rule below that row: the chips with their icons and words in black, no background (a pill that is a button on screen prints as a plain pill: `print.css` shows it again over the rule that hides buttons), and the "Not known yet" line. It is not food rule data, so it is not cancelled like the rules ([Diet and allergen icons](diet-and-allergen-icons.md)).
- **The nutrition block prints open** under the diet and allergen row: its title as text ("Nutrition per person · about 540 kcal", the button is not printed), then protein, carbohydrate and fat, what was not counted, the note "Rough values from ingredient tables, not advice." and the source line ([Nutrition](nutrition.md)). The values do not follow the servings on screen: a portion stays a portion.
- **The servings are the ones on screen.** A recipe scaled to 6 prints "For 6 people, scaled from 4 people", with the scaled amounts and the note above the steps: "The amounts in brackets are for 6 people. The rest is written for 4 people." (or "The steps are written for 4 people." when no step shows an amount, see [Amounts in steps](scaling.md#amounts-in-steps)). A recipe in pieces prints batches ([Batches](scaling.md#batches)): "For 2 batches (50 pieces), scaled from 1 batch (25 pieces)".
- **The amounts in steps** print too: `StepList` is the same component, so the bold amount in brackets after a step's first mention of an ingredient is on paper at the servings on screen ([Amounts in steps](scaling.md#amounts-in-steps)). A step with no amount prints as written.
- **The "Prep ahead" tabs are not printed, and the full steps always are.** The tabs have `no-print`. With "Prep ahead" open, the full steps stay in the page and only the screen hides them (`.steps-panel-off` in an `@media screen` block), and the prep-only list has `no-print`: the paper shows every step whichever tab is open ([Prep ahead](prep-ahead.md)).
- **A variation prints as picked.** With a variation picked ([Variations](variations.md)), the icon of its code (black, dark grey for Other) and the name show under the title ("Variation: Vegan", the name in a span with its own language when that is not the app's, `NameInSentence`), and the ingredients and steps are the variation's, with the swapped names underlined and "(instead of …)" after a replacement. The picker is not printed.
- **Food rules are not printed.** The warning block, the words "avoid", "check" and "don't like", a cooking step's "Leave out" line and the "Shown as" line are hidden, and the strike-throughs are cancelled (`.food-avoid`, `.food-strike`), in the Print row's print and in the browser's own (Ctrl+P): the rules can hold health data, and a printed page is often handed on. A variation the page opened for the rules prints as a manual pick does ([Food rules](food-rules.md)).
- **The offer block is not printed.** A recipe opened from the [offers page](offers.md) shows its offer block on screen only: the section has `no-print`, so paper has the recipe without the prices and the check-the-store note.
- **[Swaps](swaps.md):** the Print row prints the recipe as written: the page is drawn without swaps until the print call returns (`PrintAsync`). The browser's own print (Ctrl+P) keeps the swaps on screen, without the star, so it can show what the member avoids; after "Show without swaps" it prints without them. In cooking mode it prints the open screen.
- **A step with a duration** ends with "· 30 min" on paper, with or without a timer: the timer control is hidden.
- **The page title** is the recipe's name while the recipe page is open, and every other page is [named after itself](focus-and-long-press.md#the-pages-title-and-the-tabs-name). Chrome and Edge suggest it as the file name in "Save as PDF". A browser may keep the title in its history, which the app cannot clear when a session ends (not tested).
- **The browser's own header and footer** (date, title, address, page number) stay. The print dialog has a switch for them. The paper size is the dialog's.

## The layout

```mermaid
flowchart LR
    subgraph p1["Page 1"]
        head["Name, source, description, facts"]
        col["Ingredients: a column on the left, 30% wide"]
        s1["All steps in one block beside the column"]
    end
    subgraph p2["Page 2"]
        col2["The column carries on at the top left, while it lasts"]
        s2["Steps beside it; with no column, at full width"]
    end
    head --> col
    head --> s1
    col --> col2
    s1 --> s2
```

Each group of ingredient lines (the lines under one section heading, or all of them when there are no sections) is a float on the left, 30% wide with a gap of 1.25 rem, stacked under the group before it (`.ingredient-lines`; the section itself and the [wide layout's](wide-layout.md) `.recipe-body`, `.recipe-actions` and `.recipe-side` wrappers are `display: contents`). All the steps are one block (`.print-steps`, `display: flow-root`). A block with a formatting context of its own does not wrap around a float: it sits beside the column at one width, to its end. So no step runs under the ingredients, also below the column's last line. On a page where the column has ended, there is no float to sit beside and the steps get the full width. That last part is how Edge and Firefox 163 lay out a block that continues on a later page; no specification says it, so the print check tests it ([Checks](#checks)). Each group is a float of its own because Chrome moves a float that does not fit the rest of a page, but would fit a page of its own, to the next page whole: that is one group, not the whole column. A group longer than a page breaks across pages, so a column longer than a page carries on at the top of the next page and the steps stay beside it on that page. The limit: a group that fits a page but not the rest of page 1 moves to page 2 whole in Chrome, which leaves the foot of the column on page 1 empty. The check kit's recipes B, D, E and F do not hit it.

A step and an ingredient line never break over two pages (`break-inside: avoid`). Firefox and Safari ignore `break-after: avoid`, so a heading is kept with its first line another way: the print-only copy of each heading ("Ingredients", an ingredient section, "Prep", "Cook", "Steps") sits inside the first item of its list, and the on-screen headings are hidden in print. `RecipePage.razor`, `RecipeIngredientList.razor` and `StepList.razor` write both, `.print-only` and `.print-heading` show the copy on paper only.

## The print stylesheet

`css/print.css` loads from `index.html` with `media="print"`, so the browser does not wait for it when it draws the screen, and the service worker caches it next to the other stylesheets (in a published build, the joined `css/app.css`), so printing works offline. It does six things:

1. **A print palette** sets every variable of `css/app.css` to ink on white: text `#161616`, muted text `#5c5c5c`, rules `#8a8a8a`. `:root, :root[data-theme]` are listed together, so it has the same specificity as both theme blocks and wins by coming later. Dark, Light and Device all print the same. Nothing needs a background colour, because browsers drop backgrounds when printing. `ThemeTests` checks that it sets the same variables as the dark palette and that each text colour has at least 4.5:1 on white.
2. **The chrome is hidden:** `.app-header`, `.banner`, `.timer-bar`, `.message-place` (the [short message](short-messages.md)), `#blazor-error-ui`, `.stepper`, `.step-timer`, `.cook-hints` (the swipe hint of [cooking mode](cooking-mode-gestures.md#what-the-cook-sees)), `.cook-progress` (its progress bar), `.recipe-photo` and `.source-photo` (the [photos](photos.md): they stay off paper) and `.no-print`. Every `button`, `.button` (a link that looks like one), `input`, `select` and `textarea` is hidden by its element or class, so a button a later feature adds is hidden too. Two exceptions print as plain again over that rule: the diet pills (above) and the Open Food Facts credit, which is a button on screen and prints as the plain link it was, because the Open Food Facts terms ask for the credit on every page that shows the data, on paper too. It holds on every app page, so a print from another page is not a screenshot of the app either.
3. **No focus ring.**
4. **Paper's own sizes** where the screen's differ: headings, labels, line height and gaps, and the Back link as an outline. The Ink and yellow look's corners and heading weight are for the screen only, so both looks print the same.
5. **The layout** above (a page that is a column as high as the window on screen, with a timers bar, a message or in [cooking mode](cooking-mode.md), is a plain block on paper, and cooking mode's side padding is gone, so its text uses the full width), at 10 pt (every font size in the stylesheets is in `rem`), with tighter spacing than the screen: less space between ingredient lines (a line height of 1.3), between steps (1.35, 0.375 rem apart), under the name and the facts row, and 20 px step numbers. `@page { margin: 10mm }` sets the page margins (Edge's PDF export takes it: the text starts 28.5 pt from the edge, measured 2026-12-13). The size lets a recipe of 12 ingredients and 20 steps fit one page ([record 5 of Printing](../decisions/20261208-printing.md#5-how-big-is-the-text-on-a-printed-recipe-and-how-tight-is-the-spacing)).
6. **The recipe's facts in one row,** with the "scaled from" line and the "Back to 4" link hidden.

## The Print action

`BrowserPrint.StartAsync()` calls `rsipe.print.start()` in `js/app.js`, which is loaded already, so printing adds no script to the start. The print call runs on a tap. The title is set while a recipe loads (the name on its card, else "RSipe") and when it shows.

```mermaid
sequenceDiagram
    participant M as Member
    participant P as RecipePage
    participant J as js/app.js
    participant B as Browser
    M->>P: Tap Print (phone: More, then Print)
    P->>J: print.start()
    alt not an iPhone or iPad Home Screen app
        J->>B: window.print()
        J-->>P: true
    else Home Screen app (navigator.standalone)
        J->>B: window.print()
        J->>J: wait 1 s for beforeprint
        J-->>P: whether it fired
        P->>M: false: a notice under the top row
    end
```

- **iPhone and iPad:** since iOS 27, `window.print()` does nothing in a Home Screen app and fires no `beforeprint` (WebKit bug 327504). Only when `navigator.standalone === true`, which only an iOS or iPadOS Home Screen app has, a tap that brings no `beforeprint` within 1 second shows "Printing doesn't work in this app. Open rsipe.com in Safari." It shows nothing when print starts and never in another browser or app, so it stops by itself once Apple fixes it. Print works from Safari. Server-side PDF is a later step.
- **Android:** a tap opens Android's print dialog, also in the installed app. "Save as PDF" is one of its destinations.
- **A translated recipe** prints as the page shows it: the translation, or the original after "Show original". The title is the shown name. The "Show original" button, the "Improve" link and their dots have the `no-print` class, so only the line "Machine translated", with the names of who [improved it](translation-corrections.md), is printed ([Translations](translations.md)).
- **The title:** `BrowserPrint.SetTitle` sets `document.title` each time the page shows a recipe (a remembered one before the server answers) or switches its translation, and the recipe page's title is the recipe's name and nothing more, as it names the PDF. `RecipePage.Dispose` (in `RecipePage.State.cs`) calls `SetTitle(null)`, and the next page names the tab itself ([Focus](focus-and-long-press.md#the-pages-title-and-the-tabs-name)).

## Checks

- `tests/js/app-print.test.mjs` runs `print.start` and `print.setTitle` with a stubbed `window.print`, and the iOS rule (the notice only when `navigator.standalone` and no `beforeprint`).
- `tests/RSipe.App.Tests/ThemeTests.cs` checks the print palette and that `index.html` links `print.css` for print only.
- `ResourceFileTests` checks that every text, the print texts too, is in both languages.
- The print check (outside this repo, with the feature's notes) prints 23 synthetic recipes from Edge and from Firefox's own print pipeline on A4 and Letter: six of different shapes (A to F), a matrix of 2, 4, 6 and 12 ingredients with 3, 8, 12 and 20 steps, and one with long steps. It reads the PDFs with pdf.js, and checks the page count, that every field and step is there once, that no step or line splits, that no page ends with a heading, that the column has no gap, and where each line starts: on a page with the ingredient column every step starts right of it, and on a page without it every step starts at the left margin. Run on a build of `main` first, it saves the page counts, and a run on a branch then checks that no recipe takes more pages than on `main`.

## Files

- `src/RSipe.Client/wwwroot/css/print.css`, `src/RSipe.Client/wwwroot/css/page-top-and-buttons.css` (`.more-row`), `src/RSipe.Client/wwwroot/css/share-dialog-and-recipe-list.css` (`.print-only`), `src/RSipe.Client/wwwroot/index.html`, `src/RSipe.Client/wwwroot/js/app.js`
- `src/RSipe.Client/Components/RecipeLabelRow.razor` (the diet and allergen row; its print rules are in `print.css`), `src/RSipe.Client/Components/NutritionBlock.razor` (the nutrition block; its print rules are in `print.css`)
- `src/RSipe.Client/Components/FoodRuleBlock.razor`, `src/RSipe.Client/Components/RuleLine.razor`, `src/RSipe.Client/Components/CookingStepBody.razor`, `src/RSipe.Client/Pages/RecipePage.razor` (the offer block) (the `no-print` class)
- `src/RSipe.Client/Pages/RecipePage.razor`, `src/RSipe.Client/Pages/RecipePage.Actions.cs` (`PrintAsync`), `src/RSipe.Client/Pages/RecipePage.State.cs`, `src/RSipe.Client/Components/RecipeIngredientList.razor`, `src/RSipe.Client/Components/RecipeMoreMenu.razor`, `src/RSipe.Client/Components/StepList.razor`, `src/RSipe.Client/Components/Tabs.razor`, `src/RSipe.Client/Components/NameInSentence.razor`, `src/RSipe.Client/Components/StepText.razor`, `src/RSipe.Client/Components/RecipeText.cs` (the servings line), `src/RSipe.Client/Components/VariationCodeIcon.razor`, `src/RSipe.Client/Services/BrowserPrint.cs`
- `src/RSipe.Client/Resources/Strings.resx`, `src/RSipe.Client/Resources/Strings.nl.resx` (`Print`, `PrintFailed`, `PrintServes`, `PrintServesScaled`, `VariationPrint`)
- `tests/js/app-print.test.mjs`, `tests/RSipe.App.Tests/ThemeTests.cs`
