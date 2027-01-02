# Recipes

Members keep their recipes in RSipe: a name, a description, types, [seasons](seasons.md), a yield, a source, ingredient lines that point to a shared ingredient catalogue, and steps in the author's order. The start screen lists the member's own recipes, the ones they pinned or added and those of the people in their [groups](groups.md), and a [Find page](find.md) lists the published recipes of everyone else. A recipe page scales the amounts to another yield. A three-page editor adds and changes recipes. A draft is seen only by its author; publishing shows it to every member. Every recipe call needs a signed-in member. While the [login](login.md) is off, the app says that sign-in is coming.

The recipe page, the editor, the data, the API, scaling and the variations have pages of their own: [Recipe page](recipe-page.md), [Recipe editor](recipe-editor.md), [Recipe data](recipe-data.md), [Recipe API](recipe-api.md), [Scaling and amounts in steps](scaling.md) and [Variations](variations.md).

## What the user sees

### The start screen, `/app/`

```mermaid
block-beta
    columns 5
    space header["RSipe"]:3 account["List and account buttons"]
    title["Recipes (4)"] people["(who's eating icon)"] filters["(filters icon)"] search["(search icon)"] new["+ New"]
    owner["All (3 dots)"]:3 sortbutton["(sort icon) Newest"]:2
    pinned["Pinned: (Thaise curry · 35 min) (Overnight oats · 10 min)"]:5
    card1["Chicken satay with rice · (clock) 40 min · Dinner"]:5
    card2["Lentil soup [Draft] · (clock) 45 min · Dinner"]:5
    find["(search icon) Find recipes"]:5
```

- "My recipes": the member's own recipes, published and drafts, every recipe the member pinned or [added](added-recipes.md), whoever wrote it, and the published recipes of the people who share a [group](groups.md#the-lists) with the member (`by=home`). They show in the order the member picked in the sort button (newest first until they pick another), and the button "All, Mine, Others" beside it narrows them to the member's own recipes or to the others: see [Pins and views](pins-and-views.md). Once the server has the [offers](offers.md) feature on, the bar also shows an "Offers" ("Acties") button that opens the offers page; the start screen itself shows no price, number or mark about offers. A card shows the name and a "Draft" badge for a draft. Its second line starts with a clock and the ready-in time, then the types, then the author, only for another member's recipe: the member's own recipes and drafts show no name, and another member's recipe shows in the Pinned row, or in the list when the author shares a group with the member or the member added it. A pinned recipe of another member shows its author in the Pinned row too. A recipe without a ready-in time starts with its types. A recipe that breaks the member's [food rules](food-rules.md) also gets a warning icon with "Breaks your food rules", or two arrows with "Fits with a variation" or "Fits with swaps" when it fits that way ([Food rules](food-rules.md#what-the-member-sees)). An author who left shows as "former member". A recipe with a photo shows it as a square on the card: at the left in Calm, at the right in Ink and yellow (see [Photos](photos.md)).
- On the title's line, a Filters button and a search button narrow the list by words, type, season, ready-in time, draft or published and ingredients: see [Search and filters](search.md). They cover only the recipes of this list. With no search the list is as above.
- An import that is being read, is ready or failed is a card above the list: see [Photo import](photo-import.md#what-the-user-sees).
- With the [bottom bar](main-navigation.md), the title line is the bar at the top, with the logo, and "New" is the bar's tab instead. With the top bar, "New" (accessible name "New recipe"; below 26 rem only its plus) sits on the title's line after the three round buttons at 360 px; at 320 px the buttons may wrap under the title. A recipe from a link, from pasted text or from a photo starts with "Import" on the editor's first page: see [Recipe import](import.md).
- **Find recipes** is a full-width filled primary button with a search icon under the list, at least 48 px high. It links to the [Find page](find.md), which lists the published recipes of members who share no group with the member. It shows once the list is known or failed to load: also when the list is empty, and during a search. A search text typed on the start screen goes along, and the Find page opens its search field with it.
- With an empty list, and no new recipe that is not sent yet, the page shows an icon, "No recipes of your own yet. Add one, or find recipes from other people." and a "New recipe" button. Without a signed-in member it is the [sign-in form](accounts.md#the-app), or, while the login is off, it says "Sign-in is coming soon. Until then, recipes stay closed."
- A card opens the [recipe page](recipe-page.md).
- A new recipe that is [not sent yet](offline-drafts.md) shows first, above the list, with a "Not sent yet" badge, in All and Mine. With a search or a filter on, it shows above the results when it [matches on the device](search-on-device.md#recipes-that-only-this-device-has), and counts in the title. A recipe on the list with a save that waits has the same badge.
- On a window of 840 x 480 px or more the page is up to 72rem wide. The title row holds Offers, New recipe and Find recipes. A sidebar holds the search field, owner and sort controls, Who's eating, quick filters and More filters. The recipes are written-out rows in one list, with Pinned first and the other groups after it. A row shows the photo, name and marks, rating, time, type and source, then Start, Cooked and the other direct actions. The phone keeps its cards and Pinned row ([Wide layout](wide-layout.md#home-find-and-offers)).

## The start screen and fast start

The start screen follows [Fast start](../fast-start.md):

1. Before its first render, `RecipeListStore.ReadCache` reads the list kept on the device, `rsipe.recipes` in `localStorage`, as plain text (`RecipeListText`: one record per recipe, fields split by ASCII separators; its version `v9` has the card photo's name, then when the recipe was listed, its views, when the member last opened it, when they pinned it, the recipe's language and the machine translation of its name (the card shows that name to a reader in the other language, see [Translations](translations.md)), and the dish photo's name and size, which the recipe page draws before the recipe arrives ([Loading](loading.md)), then its [seasons](seasons.md), then the [rating](ratings.md) average and count, then the style, the spice level and the source ([More filters](more-filters.md)), and a list saved with another version is read as no list: a `v3` copy held every recipe, so the app asks the API once). The copy holds the start screen's recipes only: the member's own, the ones they pinned or added and the published ones of their groupmates. The Find page keeps nothing on the device. The sort choice is kept in `rsipe.sort` and the "All, Mine, Others" pick in `rsipe.owner`, see [Sorting](sorting.md). No JSON, HTTP or `IJSRuntime`.
2. The first render shows the first 10 cards of that list (the Pinned row's cards count toward the 10), what a phone screen holds, or, when the last answer was 401, the sign-in form or "sign-in is coming" (from the member kept on the device, see [Accounts](accounts.md#the-app)). With all 30 cached recipes drawn at once, a cached start on a phone was 31 ms slower than the build before recipes; with 10 it was 5 ms slower, within the noise (median of 10 starts each, Zenfone 9, 8 Dec 2026).
3. After the first render, behind `Task.Yield()`, it draws the other cards, then fetches the list (`by=home`) and shows it; the import cards ask for their list after the first render too. `data-list-state` on `.recipes` turns from `cached` to `fresh`.
4. It stores the fresh list for the next start. A 401 stores "signed out", and forgets the member kept on the device. When the fetch fails, the cached list stays, and the page loads it again after 2, 5, 15 and 30 seconds, then every 60 (`RetryLoop`, also in a tab that stays visible; no Try again button), until it works. The loop pauses while the API is unreachable, and the [connection state](connection.md)'s health check that reaches the API loads the list at once. A start where the list loads has no timer and no second call.
5. After a fresh list it starts the sync of the [offline copies](offline-recipes.md): a full copy of each recipe on the list, and then its photos, for use without a connection. The recipe page reads the copy when its call fails; the service worker answers the photos from the kept files.

## Daily limits

What one member may add in any 24 hours (`DailyLimits`, counted in memory by `RequestLimits`, so a restart empties the counts):

| Added | In 24 hours | What counts |
|---|---|---|
| New recipes | 100 | A create that passes the checks, not a create sent again |
| Contributed variations | 50 | A new one that passes the checks, not a save of one |
| Groups | 20 | A new group with a valid name |
| Group invitations | 50 | A new one, not for a person invited or in the group already |
| Photos | 60, next to 30 an hour | An upload or a box photo download ([Photos on the server](photos-server.md#on-the-server)) |
| Translation corrections | 100 | A save that changes a text and breaks no rule ([Translation corrections](translation-corrections.md)) |

Over a limit the server answers 429 with `Retry-After`. For recipes, variations, groups and invitations the app says there were too many and when to try again. A new recipe stays on the device and is sent later ([Offline drafts](offline-drafts.md#a-save)).

## Files

- `src/RSipe.App/Hosting/DailyLimits.cs`, `src/RSipe.App/Hosting/RequestLimits.cs`, `tests/RSipe.App.Tests/DailyLimitApiTests.cs`
- `src/RSipe.Lib/Recipes/`, `src/RSipe.Lib/Ingredients/`, `src/RSipe.Lib/Text/TextNormalizer.cs`, `src/RSipe.Lib/RSipeJsonContext.cs`
- The start screen's list retries on the schedule in `src/RSipe.Client/Services/RetryLoop.cs`, started from `src/RSipe.Client/Pages/RecipeSearchPage.cs`.
- The sort, pins and views have their own files, listed in [Pins and views](pins-and-views.md#files).
- The share links have their own files, listed in [Share links](share-links.md#files).
- What a recipe's texts may not hold (links, email addresses, phone numbers) is in [Recipe API](recipe-api.md#links-contact-details-and-invisible-characters).
- The search and filters have their own files, listed in [Search and filters](search.md#files); the Find page's in [Find recipes](find.md#files).
- The photos have their own files, listed in [Photos](photos.md#files).
- The food rules have their own files, listed in [Food rules](food-rules.md#files).
- The recipe import's files are in [Recipe import](import.md#files) and [Recipe import: reading text](import-text.md#files).
- `src/RSipe.Client/Pages/RecipeList.razor`, `src/RSipe.Client/Components/RecipeSearchSidebar.razor`, `RecipeSearchField.razor`, `RecipeQuickFilters.razor`, `RecipeActionRow.cs`, `RecipeActionRowFactory.cs`, `RecipeActionRows.razor`, `RecipeActionColumn.razor`, `RecipeCookActions.razor`, `src/RSipe.Client/Pages/Editor/`; the recipe page's files are in [Recipe page](recipe-page.md#files)
- `RecipeApi.cs`, `ApiOutcome.cs`, `ApiResult.cs`, `RecipeListStore.cs`, `RecipeEditor.cs`, `RecipeDraft.cs`, `LineDraft.cs`, `StepDraft.cs` and `MissingTab.cs` in `src/RSipe.Client/Services/`

- The editor has its own files, listed in [Recipe editor](recipe-editor.md#files); the data in [Recipe data](recipe-data.md#files) and the API in [Recipe API](recipe-api.md#files); the scaling in [Scaling and amounts in steps](scaling.md#files); the variations in [Variations](variations.md#files); the "Prep ahead" tabs in [Prep ahead](prep-ahead.md#files).
