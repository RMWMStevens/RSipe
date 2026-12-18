# Wide layout

On a window of at least 840 px wide and 480 px tall (a tablet, an unfolded foldable, a browser on a PC) three screens use the width: the recipe page puts the ingredients beside the steps, cooking mode puts the ingredients beside the current step, and Home and Find show the recipe cards in a grid. Below that size nothing changes. The decisions are in [Wide layout](../decisions/20261218-wide-layout.md).

It is plain CSS in `css/wide-layout.css`: no script, so it adds nothing to the start, and it follows the window live (resize, rotate, fold, unfold) without a reload. Three small pieces of markup carry it: a class on the recipe page's top row, a wrapper around the recipe page's two sections, and a side column and a wrapper in cooking mode's step screen.

## When it applies

```mermaid
flowchart TD
    Window["Window size"] --> Wide{"At least 840 px wide<br/>and 480 px tall,<br/>on a screen?"}
    Wide -->|yes| Pages{"Which page?"}
    Wide -->|"no: a phone, a phone turned sideways,<br/>a portrait tablet, paper"| Phone["The phone layout, unchanged"]
    Pages -->|"recipe page, Home, Find, cooking mode"| Layout["Wide layout, up to 72rem (1152 px), centred"]
    Pages -->|"every other page"| Column["The 40rem (640 px) column"]
```

The rules sit in `@media screen and (min-width: 840px) and (min-height: 480px)`. `screen` keeps paper as it is ([Printing](printing.md)): `print.css` gives the wrapper `display: contents`, so its floats work as before. A window under 480 px tall, such as a phone in landscape, keeps the phone layout. A folded foldable gets the phone layout and an unfolded one gets what its size gets.

The pages that change are marked in markup: `.app-main:has(> .recipe-top)` (the recipe page's top row, also while the recipe loads, so the page does not jump when it arrives) and `.app-main:has(> .recipes)` (Home and Find; the sign-in form on Home has no `.recipes`, so it keeps its column). They get `max-width: 72rem`. The [timers bar](step-timers.md) lines up with them. The top bar does not change.

## Recipe page

```mermaid
block-beta
    columns 3
    head["Name, description, tiles, diet and allergen labels"]:3
    start["Start (as wide as the ingredients)"]:1 space:2
    ing["Ingredients (a third, stays in view)"]:1 steps["Steps (two thirds)"]:2
```

- The head, the tiles, the labels and "Start" sit across the top. The description keeps 48rem, and each tile is at most 12rem wide. "Start" is as wide as the ingredients column under it.
- `.recipe-columns` is a grid of 1fr and 2fr with a gap of 2.5rem. It wraps the ingredients section and the steps section, which are in this order in the page, so the reading and Tab order is the screen order. A recipe with no steps keeps one column.
- The ingredients column is sticky (`top: 1rem`): it stays in view while the steps scroll. When the list is taller than the window it is `100dvh - 2rem` high and scrolls inside; while the timers bar shows, it is 145 px shorter, so the bar never covers its end.
- The loading shapes keep their phone layout (two sections one under the other); the tiles of the loading page use the wide tile size, so they do not jump when the recipe arrives.

## Cooking mode

```mermaid
block-beta
    columns 3
    top["Close, recipe name, Full screen, All steps, progress bar"]:3
    side["Ingredients with tick boxes (a third)"]:1 step["Step n of m, the step at 2rem, its timer (two thirds)"]:2
    space:1 nav["Back and Next"]:2
```

- Only the step screens have the side column: a `<section class="cook-side">` before the step, with a heading "Ingredients" and the same `CookingIngredients` as the ingredients screen, so ticks, the diet and allergen row, food rules and swaps are the same (its section names are level 3, and the "not loaded" alert is left out, so a screen reader does not hear it on every step). It is `display: none` below the breakpoint, so a phone neither shows nor reads it. A tick made there is the tick of the ingredients screen.
- The column is as high as the free height of the screen and scrolls inside (`contain: size`), so a long list never pushes Back and Next out of the window.
- The step (heading, text, tips, timer) is wrapped in `.cook-step`, which is `display: contents` on a phone, so its layout is unchanged.
- `.cook` takes 72rem. The step text is 2rem (1.625rem on a phone). Lines in the side column are 44 px high (48 px on a phone).
- Back and Next sit under the step column. The ingredients screen and "All steps", and their row, stay a 40rem column in the middle.
- Swipe, the buttons, the timers bar and Full screen work as before; the swipe listener is still on `.cook`. The swipe hint's arrows show for 4 s on a device with touch and can sit over the ingredients column.
- The amount in cooking mode's ingredient lines keeps 0.5rem from the name also when its text is wider than the 4.5rem minimum (`.cook-lines .amount`, on every size).

## Home and Find

The recipe cards are a grid of at least 18rem a card (`repeat(auto-fill, minmax(18rem, 1fr))`, 3 across at 1152 px) with a gap of 0.75rem. The Pinned row, the chips and the top row stay as they are. "Find recipes" is a button of 24rem in the middle under the grid. The loading shapes keep their phone layout.

## Files

- `src/RSipe.Client/wwwroot/css/wide-layout.css`, `src/RSipe.Client/wwwroot/index.html` (the link), `src/RSipe.Client/wwwroot/css/print.css` (`.recipe-columns`), `src/RSipe.Client/wwwroot/css/step-timers-and-cooking-mode.css` (`.cook-lines .amount`, `--timer-bar-max`)
- `src/RSipe.Client/Pages/RecipePage.razor` (`.recipe-columns`), `src/RSipe.Client/Components/RecipeTopRow.razor` (`.recipe-top`), `src/RSipe.Client/Pages/CookingPage.razor` (`.cook-side`, `.cook-step`), `src/RSipe.Client/Components/CookingIngredients.razor` (`InSideColumn`)
