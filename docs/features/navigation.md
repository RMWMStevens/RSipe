# Navigation

Every page that goes back has the same back button at the top, with the page's title beside it. "RSipe" in the top bar is a link to the start screen from every page. A page that is still loading shows "Loading…" in the middle of the free space. Requirements: the navigation feature's R1 to R7.

## The back button

A rounded outline button with a chevron and a word, such as "‹ Recipes" or "‹ Back". `BackLink` draws it, on every page in the table. The word is short: "Back" where the place has no short name of its own, "Account" and "New" instead of "Your account" and "New recipe". It is a link to a fixed address, not the browser's last page: a page opened from a link or after a restart has no page before it.

```mermaid
block-beta
    columns 4
    back["‹ Back"] title["New recipe"]:2 count["Page 1 of 3"]
    import["Import (new recipe only)"]:4
    name["Name …"]:4
```

| Screen | Button says | Goes to | Title in the row |
|---|---|---|---|
| Editor page 1 (new or saved recipe) | Back | the recipe, or the start screen for a recipe never saved | New recipe or Edit recipe, then "Page 1 of 3" |
| Editor page 2 | Back | page 1 | Ingredients, then "Page 2 of 3" |
| Editor page 3 | Back | page 2 | Steps, then "Page 3 of 3" |
| Delete account | Cancel | Your account | Delete your account? |
| Start times, Not found | Recipes | the start screen | the page's title |
| Your account, Shopping list | Recipes | the start screen | the page's title |
| Food rules, People | Account | Your account | the page's title |
| About this version | Account, or Recipes when signed out | the account page, or the start screen | About this version |
| Import | New | New recipe | Import a recipe |
| Contributed variation | Back | the recipe page, in that variation | the page's title |
| Recipe page | Recipes | the start screen | none: the title stays under the photo; the row keeps Share, Print and Edit |
| Cooking mode, while the recipe loads | Back | the recipe page | none |

- **One component:** `src/RSipe.Client/Components/BackLink.razor` draws every button, so no page has a plain back link. The visible word is also the name a screen reader reads.
- **Look:** at least 44 px high, a 1 px edge in `--edge`, text in `--text`, no underline, and the keyboard focus ring of every link. The edge has at least 3:1 and the text at least 4.5:1 on `--bg` in both themes ([Theme](theme.md)).
- **The title beside it:** on the pages with a title in the row, the `h1` grows to fill the row and wraps within its own space. "Page n of 3" is the first to wrap to the next line, and then sits at the right. A title whose longest word is wider than the space beside the button (320 px, "Boodschappenlijst") goes to the next line, rather than running out of the window.
- **Back on page 1** drops what was typed and not saved (`RecipeEditor.Close`). `BackLink` runs its `OnClick` before the link opens its address, and the [import](import.md) banner's close button puts the focus on it (`BackLink.FocusAsync`).
- **Not back buttons:** the Cancel buttons inside forms and dialogs, the "Cancel" button at the bottom of a contributed variation, "Keep my account", the cooking page's step "Back" and the recipe page's "Back to 4" (servings) are other controls, styled on their own.
- **"Recipe not found":** a page that fails to load shows its own back button at the top; `LoadState` has no extra "Back" link.

## The "RSipe" link

`Layout/AppTitle.razor` draws "RSipe" in the top bar as a link to the start screen (`href=""`, so `/app/`). It looks like a plain title: the accent colour, no underline, semibold. It is 44 px high and has the focus ring. On the start screen it has `aria-current="page"`. `index.html` has the same link in the static shell, so the header does not move when .NET takes over; a click before .NET starts loads `/app/`.

It is a plain link, so a recipe being edited stays held, as with the other top bar buttons: opening New recipe again shows what was typed. Only "Back" on page 1 drops it.

## "Loading…"

`Components/Loading.razor` is the text for a whole page that is loading: `<p class="loading" role="status">`. It is fixed from 8 rem down to the bottom of the window and centres its text both ways, so it sits in the middle of the free space under the top row, and content above it (the Food rules introduction) does not push it down or make the page scroll. `LoadState` (editor, recipe page, cooking mode, shopping list, contributed variation), `SignedOutNotice`, the start screen and the Food rules page use it. The "Loading…" texts inside a panel or a section (the filter panel, the share panel, a section of Food rules, the open invites of People) stay where they are.

## Files

- `src/RSipe.Client/Components/BackLink.razor`, `src/RSipe.Client/Components/Loading.razor`, `src/RSipe.Client/Components/LoadState.razor`, `src/RSipe.Client/Components/SignedOutNotice.razor`
- `src/RSipe.Client/Layout/AppTitle.razor`, `src/RSipe.Client/Layout/MainLayout.razor`, `src/RSipe.Client/wwwroot/index.html`
- `src/RSipe.Client/wwwroot/css/app.css` (`.back-link`, `.page-top`, `.page-count`, `.loading`, `.app-title`)
- `src/RSipe.Client/Pages/About.razor`, `AccountPage.razor`, `ContributedVariationPage.razor`, `CookingPage.razor`, `DeleteAccount.razor`, `FoodRulesPage.razor`, `ImportPage.razor`, `NotFound.razor`, `People.razor`, `RecipeList.razor`, `RecipePage.razor`, `ShoppingPage.razor`, `StartTimes.razor`
- `src/RSipe.Client/Pages/Editor/EditBasics.razor`, `EditIngredients.razor`, `EditSteps.razor`
- `tests/RSipe.App.Tests/ThemeTests.cs` (the contrast of the edge and the text)
