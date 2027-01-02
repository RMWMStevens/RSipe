# Loading

While content comes from the server, the app shows what it already has and grey shapes for the rest. It never shows a bare "Loading…" text or an empty page. Requirements: the loading states feature's R1 to R11. Roel's choices are in [Loading](../decisions/20261215-loading.md).

```mermaid
flowchart TD
    Open["Recipe page or cooking mode opens"] --> Memory{"Opened earlier<br/>in this session?"}
    Memory -->|"yes"| Full["Show the recipe at once<br/>(RecipeMemory)"]
    Memory -->|"no"| Copy{"Offline copy that matches<br/>the fresh list's version and stamp?"}
    Copy -->|"yes"| Full
    Copy -->|"no"| Card{"Recipe page, and card summary known?<br/>(list, or Find)"}
    Card -->|"yes"| Known["Title, tiles, Edit and the small photo,<br/>then shapes (RecipeLoading)"]
    Card -->|"no"| Shapes["Shapes only (Loading)"]
    Full --> Get["GET /api/v1/recipes/id still goes out<br/>(not offline with a copy)"]
    Known --> Get
    Shapes --> Get
    Get -->|"the same recipe"| Keep["Keep what is shown"]
    Get -->|"different, or not shown yet"| Draw["Draw the answer"]
```

## The shared look

`Components/Loading.razor` is the one loading component. It draws grey shapes in a `.loading` block, and every wait in the app uses it. Its shape (`LoadingShape`) fits what is coming:

| Shape | Used for |
|---|---|
| `Page` (default) | a page of text: a title and five lines (sign-in wait, Food rules, the page-level wait of a group, the box page, and every page with `LoadState`, such as cooking mode, the editor, the shopping list and the week plan) |
| `Recipe` | the Variation picker, the left column (pills, nutrition, ingredients) and the steps, plus the wide head's action column: shapes in the loaded page's wrappers, so the wide grid places them |
| `Cards` | six recipe cards on a phone, or the wide sidebar and written-out rows: Home, Find and Offers |
| `Lines` | three lines in a panel or a section, such as the filter panel, the Share dialog, the groups and people lists |

- **Words for a screen reader.** The block has `aria-busy="true"`. The shapes are in a `div` with `aria-hidden="true"`, and one `<p class="visually-hidden" role="status">` holds the words ("Loading the recipe…", "Loading the recipes…", or "Loading…" for a section). The words sit next to the busy block, not in it, because a screen reader may hold back changes inside a busy block. A page passes its own words with `Label`, `LoadState` with `LoadingLabel`. The words are inserted together with the shapes, not before them as the [status region pattern](navigation.md#status-regions) says: a screen reader may skip them. ⚠️ UNCERTAIN: not tested with a screen reader (requires human review).
- **No flash.** The shapes show at once, with no 400 ms delay, and stand where the content comes, so a quick answer swaps them in place. `LoadingTests` fails when a `["Loading"]` text appears outside `Loading.razor`.
- **The list rows hold their place.** On a wide screen, `Cards` uses the loaded list's `ul` and `li` wrappers. Its cards have the loaded rows' box sizing, padding, border, gap and minimum height in Calm and Ink, including the narrower wide layout, so the next row keeps its position.
- **The width holds while a page loads.** The account, groups, one group, food rules, settings, week plan and shopping list pages mark their title row `wide-page` while a member is signed in, so on a wide window their 72rem width is there from the first render: loading, a failed load, offline and an empty page keep it, and the title row does not jump ([Wide layout](wide-layout.md#the-other-pages)).
- **The sweep.** A light band crosses each shape in `--motion-sweep` (1600 ms), from `transform: translateX`. Under `prefers-reduced-motion: reduce` it does not run (`display: none` on `.loading-shape::after`). `MotionCssTests` checks both.
- **Colour.** A shape is `--border` on `--bg`, or on a card's `--panel`. It carries no meaning, so it has no contrast requirement.
- **Not covered.** A short wait that changes one list on the account page (the member's contributed variations, "Your variations") shows nothing until the answer: a shape there would flash and vanish for most members. The invitation count has no wait of its own on that page: it comes with `/api/v1/me`, and until then it is the [count kept on the device](group-invitation-notices.md#the-count-and-the-line).

## Known first on the recipe page

A card of the start screen or of Find holds the recipe's name, types, time and pin state; its summary also the seasons. `RecipePage` reads that summary (`RecipeListStore`, then `FindSearchState.All`) and, until the recipe arrives, `RecipeLoading` draws:

1. the title (`RecipeTitle`), on a phone the Edit link of a recipe that is the member's own and round placeholders where the "+" (a published recipe) and More buttons come; on a wide screen the top row keeps Back and the head's action column holds four action shapes;
2. a grey pill where Rate comes for a published recipe (`loading-rating`, 2.75rem high, in the same title row);
3. the dish photo's place, from the width and height in the list text, with the small photo blurred (`RecipePhoto Blur`, `Full="false"`); the full photo is in the same grid cell and covers it once it is drawn, and the blurred one is then removed;
4. a grey line where the source line ("By Anna") comes;
5. the type, time and [season](seasons.md) tiles (`RecipeTiles`);
6. `Loading Shape="Recipe"` for the rest.

The loaded page uses the same components in the same order, so the title row, the photo and the tiles stay in place when the recipe arrives. The description comes between the source line and the tiles and its length is not known in advance, so a recipe with a description pushes the tiles down by its height. A source badge (a website or a product, 44 px high) is taller than the grey line, so its tiles move by the difference.

The loaded head and facts replace the known parts as new elements. They carry `no-enter`, so the page-change animation ([Motion](motion.md)) does not play on them again: the known parts would blink when the recipe arrives within 450 ms of the tap. A layout-shift entry cannot see this swap (new elements are not shifts), so the check reads the tiles' position and the head's opacity.

Measured on the published build in Edge with the recipe call held (2026-12-15), at 390 px and 1280 px: for a recipe without a description the tiles stayed in place (±1 px) and the head's lowest opacity was 1 with the answer after 300 ms; the photo place kept its height (269 px and 480 px); the layout shift entries were 0.0000.

The list text carries `DishPhotoName`, `DishPhotoWidth` and `DishPhotoHeight` of the recipe's dish photo (`RecipeSummary`, version `v9` of `RecipeListText`), which `RecipeOrchestrator.ListAsync` reads from the photo rows. A recipe with no dish photo has no place, as on the loaded page. For a recipe whose card shows the box photo of a product, the small dish photo may not be in the cache yet, and the place is a plain panel until the full photo arrives.

## Recipes kept for the session

`RecipeMemory` holds the last 20 recipes the app got in this session, as `RecipeDetails`, in memory only. It is empty at the start of the app, so it adds no work to a start ([Fast start](../fast-start.md)).

- `RecipeCopies.GetAsync` puts each answer in it, with the generation it read before the call: a call that started before a change cannot put the old recipe back.
- `RecipeApi` drops a recipe's entry after each change to it (save, publish, delete, restore, pin, unpin, a photo, a variation, a [note](personal-notes.md), a [rating](ratings.md)), `RecipeCopies.RemoveAsync` when the recipe leaves the device, `GetAsync` when the API says not found or forbidden, and `AccountStore.ForgetAsync` empties it at sign-out.
- `RecipePage` (`RecipePage.State.cs`) and `CookingPage` read it in `OnInitialized`, so the first render already has the recipe. Back from cooking mode, and Back from the editor, show the recipe page complete at once.
- Next to it, `RecipeCopies.CurrentCopyAsync` gives the offline copy ([Offline recipes](offline-recipes.md)) when the fresh list's version, content stamp, [notes stamp](personal-notes.md#how-the-device-keeps-up) and rating average and count match the copy's, so a recipe the app has kept shows at once in a new session.

The recipe call goes out first, before the copy is read (`RecipeCopies.GetAsync`), but not while the API is marked unreachable and there is a copy, nor for a recipe that only the device has.

A page keeps what it shows when the answer has the same version, content stamp, translation, number of replaced-ingredient notes and ["Based on" line](copy-a-recipe.md), or when the call failed (`RecipeCopies.KeepsShown`), so a second draw never flickers; a different answer replaces it. A kept page takes the answer's [personal notes](personal-notes.md) and [ratings](ratings.md) all the same. A translation text that the sweep changes without a new version shows at the next visit, not at this one.

The recipe page loads the timer script as soon as it shows a recipe, so a tap on Start works before the answer.

## The import wait

While an import runs, `ImportPage` shows `StirringPan`, the start screen's stirring pan, with the words "Reading the recipe…" in a `role="status"` region that is always in the page. A test compares the pan's markup with `index.html`. Under reduce motion the pan's spoon stands still, as on the start screen.

## The photo pick wait

While the editor makes a picked photo ready (read, decode and shrink, in `js/photo.js`), the field shows a grey block in the photo's place: `.loading-shape`, with its fill and sweep, plus `.photo-busy`, 16:9 like the preview, the words "Getting the photo ready…" and a round stop button named "Stop". The words reach a screen reader from a `role="status"` region that is in the page before the pick; the visible words in the block are `aria-hidden`, so they are not read twice. Under reduce motion the sweep is off, as for every shape. What holds the buttons, what happens to a late answer and the "Sending the photo…" line are in [Photos](photos.md#while-a-picked-photo-is-made-ready).

## Checks

`LoadingTests`, `WideScreensMarkupTests`, `UiTextTests`, `MotionCssTests`, `RecipeMemoryTests`, `RecipeApiMemoryTests`, `RecipeCopiesTests`, `SessionEndTests`, `PhotoFieldMarkupTests`, `EditorPhotoBusyMarkupTests` and `PhotoSlotTests` run these rules. The Edge check of 2026-12-15 (Development sign-in, the recipe call held for 2 s) showed, at 390 px and 1280 px: title, tiles and Edit at 100 ms, shapes for the rest, no "Loading" text, `aria-busy` and one status text; cooking mode, Close and Back from the editor complete from memory; a kept copy that matches the list complete at 250 ms; no frame of a recipe page without title or shapes.

## Files

- `src/RSipe.Client/Components/Loading.razor`, `LoadingShape.cs`, `LoadState.razor`, `RecipeLoading.razor`, `RecipeTitle.razor`, `RecipeTiles.razor`, `RecipePhoto.razor`, `StirringPan.razor`, `PhotoField.razor` (the pick wait)
- `src/RSipe.Client/Pages/RecipePage.razor`, `RecipePage.State.cs` (the load), `CookingPage.razor`, `CookingPage.Loading.cs` (the load), `ImportPage.razor`, `RecipeList.razor`, `FindPage.razor`, `OffersPage.razor`, `src/RSipe.Client/Components/RecipeActionColumn.razor`, `RecipeSearchSidebar.razor`
- `src/RSipe.Client/Services/RecipeMemory.cs`, `RecipeCopies.cs`, `RecipeApi.cs`, `AccountStore.cs`
- `src/RSipe.Client/wwwroot/css/page-top-and-buttons.css` (the loading look, `.recipe-photo-frame`, `.import-wait`), `wide-layout.css` (the wide title row and recipe grid), `share-dialog-and-recipe-list.css` (`.photo-busy`), `editor-fields-and-notices.css` (`.photo-line`)
- `src/RSipe.Lib/Recipes/RecipeSummary.cs`, `RecipeListText.cs`, `src/RSipe.App/Recipes/RecipeOrchestrator.List.cs` (`ListAsync`)
- `tests/RSipe.App.Tests/LoadingTests.cs`, `RecipeMemoryTests.cs`, `RecipeApiMemoryTests.cs`, `RecipeCopiesTests.cs`, `MotionCssTests.cs`, `SessionEndTests.cs`
