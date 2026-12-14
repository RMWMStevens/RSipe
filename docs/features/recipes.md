# Recipes

Members keep their recipes in RSipe: a name, a description, types, a yield, a source, ingredient lines that point to a shared ingredient catalogue, and steps in the author's order. The start screen lists the member's own recipes and the ones they pinned, and a Find page lists the published recipes of other members. A recipe page scales the amounts to another yield. A three-page editor adds and changes recipes. A draft is seen only by its author; publishing shows it to every member. Every recipe call needs a signed-in member. While the [login](login.md) is off, the app says that sign-in is coming.

## What the user sees

### The start screen, `/app/`

```mermaid
block-beta
    columns 4
    space header["RSipe"]:2 account["List and account buttons"]
    title["Recipes"] search["(search icon)"] filters["(filters icon)"] new["+ New"]
    pinned["Pinned: (Thaise curry · 35 min) (Overnight oats · 10 min)"]:4
    sort["2 recipes"]:2 sortbutton["(sort icon) Newest"]:2
    card1["Chicken satay with rice · (clock) 40 min · Dinner"]:4
    card2["Lentil soup [Draft] · (clock) 45 min · Dinner"]:4
    find["(search icon) Find recipes"]:4
```

- "My recipes": the member's own recipes, published and drafts, and every recipe the member pinned, whoever wrote it. They show in the order the member picked in the sort button (newest first until they pick another): see [Pins and views](pins-and-views.md). A card shows the name and a "Draft" badge for a draft. Its second line starts with a clock and the ready-in time, then the types, then the author, only for another member's recipe: the member's own recipes and drafts show no name, and another member's recipe shows in the Pinned row, or in the list only during a search. A pinned recipe of another member shows its author in the Pinned row too. A recipe without a ready-in time starts with its types. A recipe that breaks the member's [food rules](food-rules.md) also gets a warning icon with "Breaks your food rules". An author who left shows as "former member". A recipe with a photo shows it as a 72 px square at the left of the card, see [Photos](photos.md).
- On the title's line, a search button and a Filters button narrow the list by words, type, ready-in time and ingredients: see [Search and filters](search.md). They cover only the recipes of this list. With no search the list is as above.
- "New" (accessible name "New recipe") sits on the title's line after the two buttons at 360 px; at 320 px the buttons may wrap under the title. A recipe from a link or from pasted text starts with "Import" on the editor's first page: see [Recipe import](import.md).
- **Find recipes** is a full-width filled primary button with a search icon under the list, at least 48 px high. It links to the [Find page](search.md#find-recipes), which lists the published recipes of other members. It shows once the list is known: also when the list is empty, and during a search. A search text typed on the start screen goes along, and the Find page opens its search field with it.
- With no recipes of its own, the page says "No recipes of your own yet. Add one with "New", or find recipes of other members." Without a signed-in member it is the [sign-in form](login.md#the-app), or, while the login is off, it says "Sign-in is coming soon. Until then, recipes stay closed."

### A recipe, `/app/recipes/{id}`

```mermaid
block-beta
    columns 4
    space header["RSipe"]:2 account["List and account buttons"]
    back["‹ Recipes"] edit["(pencil, author only)"] icons["(share) (printer) (pin)"]:2
    title["Chicken satay with rice"]:4
    badge["(globe) Satay Corner ↗"]:2 adapted["adapted by Test cook"]:2
    type["Type: Dinner"]:2 ready["Ready in: 40 min"]:2
    labels["(steak) Meat   (wheat) Gluten   (bean) Soybeans"]:4
    start["(play) Start"]:4
    serves["Serves"] minus["−"] amount["6"] plus["+ people"]
    scaled["Scaled from 4 people. Back to 4"]:4
    add["(list icon) Add to shopping list"]:4
    line1["900 g"] name1["chicken thighs, in cubes"]:3
    section["For the sauce"]:4
    line2["1½"] name2["onions, finely chopped"]:3
    written["The amounts in brackets are for 6 people. The rest is written for 4 people."]:4
    prep["Prep"]:4
    step1["① Mix the chicken thighs (900 g)… (play) 15 min"]:4
    cook["Cook"]:4
    step3["③ Cook the rice. (play) 12 min"]:4
```

- **Back** says "Recipes" and goes to the start screen. A recipe opened from a card of the [Find page](search.md#find-recipes) has `?from=find` in its address, and its Back says "Find recipes" and goes to the Find page: see [Navigation](navigation.md#the-back-button).
- **Source:** a website or a product shows a badge with a generic icon (a globe or a box) and the site's name or the brand, and "adapted by" the author. With a link, the badge opens it in a new tab, with `rel="noopener noreferrer"`. RSipe stores no logo and fetches no favicon. An own recipe shows "By" the author.
- **Photos:** the dish photo under the title, and a product recipe's box photo next to the badge. Neither prints. See [Photos](photos.md).
- **Ingredients** in the author's order, with a heading where the section changes.
- **Steps** under "Prep" and "Cook" in the prep-first layout, or as one list. A step with a duration of 1 minute or more has a start button for a timer, see [Step timers](step-timers.md); a step with 0 minutes shows "· 0 min". Where a step names an ingredient for the first time, its amount stands right after the name, in brackets and bold: [Amounts in steps](#amounts-in-steps).
- **Edit** is a round pencil button next to the back button, for the author only, named "Edit" or "Bewerken" (`aria-label` and `title`). It opens the editor. It has no text, so the top row (Back, Edit, More) fits on one line at 320, 360 and 390 px in both languages. It is not printed.
- **More** is a round button with three vertical dots at the right end of the top row, for every member, once the recipe has loaded. It opens a menu with Share, Print and Pin (or Unpin): see [The More menu](#the-more-menu). It is not printed.
- **Print** is a row of the More menu, for every member. It opens the browser's print dialog; the recipe prints without the app's chrome, see [Printing](printing.md). While the recipe is open, the page title is its name, so "Save as PDF" names the file after it; every other page is titled "RSipe".
- **Pin** is a row of the More menu, for every member, also on a draft. It pins the recipe to the member's start screen, or unpins it: see [Pins and views](pins-and-views.md). While the recipe is pinned, a small filled pin follows its name in the heading. It is not printed. Opening the page also counts a view there.
- **A draft** has the line "Only you see this draft. Publish shows it to everyone." under the title. It is not printed.
- **Share** is the first row of the More menu, for every member, on a published recipe only. It opens the panel that makes a read-only link to the recipe, see [Share links](share-links.md). It is not printed.
- **Food rules:** a member with food rules sees a collapsible warning block above the ingredients, a word and a strike-through on avoided lines and names in steps, and a quiet note on lines they don't like. The page opens a variation that fits the rules on its own. None of it is printed. See [Food rules](food-rules.md).
- **Diet and allergens:** a row under the tiles with one diet icon and word (Vegan, Vegetarian, Pescatarian, Meat), one chip per allergen, and a line naming the ingredients whose labels are not known. It follows the picked variation, is the same for every reader and is printed. See [Diet and allergen icons](diet-and-allergen-icons.md).
- **Add to shopping list** is an outline button under the servings, on a published recipe only. It puts the recipe on the [shopping list](shopping-list.md) at the servings shown, and a status line says what happened. It is not printed.
- **Start:** a wide button under the tiles, for a recipe with at least one step in the picked variation. It reads "Start" for every recipe, so it also fits a cake. It opens [Cooking mode](cooking-mode.md) at the servings picked on the page. It is not printed.
- **Scaling** (below): the stepper starts at the recipe's yield each time the page opens. A recipe in pieces counts [batches](#batches).

### The More menu

```mermaid
block-beta
    columns 3
    back["‹ Recipes"] edit["(pencil, author only)"] more["(⋮)"]
    space:2 menu["(share) Share · (printer) Print · (pin) Pin"]
```

`Components/RecipeMoreMenu.razor` is a disclosure: a button with `aria-expanded` and `aria-controls`, and a list of buttons under it. It is not an ARIA `menu`, so Tab moves through the rows and there are no arrow-key rules. It uses the sort menu's popover (`.popup-menu`, `.menu-backdrop`) and runs no script call, so it is in the first render.

- **Rows**, in this order: Share (a published recipe only), Print, and Pin or Unpin. Each is at least 44 px high, with its icon and its word (`ShareButton`, `Print`, `Pin` or `Unpin`). Share opens the [share panel](share-links.md), Print the [print dialog](printing.md), and Pin pins or unpins ([Pins and views](pins-and-views.md)). The menu closes after a pick. The notices "Can't print…" and "Can't pin or unpin…" stay under the top row.
- **Focus:** Enter or Space on the button opens the menu and puts the focus on its first row. Escape, a tap outside it or a pick closes it and puts the focus back on the button; Tab away closes it. A pick moves the focus to the button before it starts the action, so the share panel, a native `<dialog>`, gives the focus back to a button that exists.
- **Pinned:** the pin row says "Unpin" with a filled pin while the recipe is pinned, and "Pin" with an empty one when not. The state also shows without the menu: a small filled pin in the accent colour follows the recipe's name in the heading, with the accessible text "Pinned" ("Vastgemaakt"), and it is not printed.

### The editor

`/app/recipes/new`, then `/app/recipes/{id}/edit`, `…/edit/ingredients` and `…/edit/steps`.

```mermaid
block-beta
    columns 1
    p1["Page 1: ‹ Back · title · Import (new recipe) or bin (saved recipe), then name, description, types, yield (people, pieces or tins), source, Page 1 of 3, Next"]
    p2["Page 2: ‹ Back · Ingredients, then ingredient lines and sections, each line: amount, unit, ingredient, note, don't scale, Page 2 of 3, Next"]
    p3["Page 3: ‹ Back · Steps, then layout, steps with minutes, ready-in time, Page 3 of 3, Publish or Save as draft"]
    p1 --> p2
    p2 --> p3
```

- **Types** are toggle buttons, most common first: Dinner, Lunch, Breakfast, Dessert, Baking, Side, Snack, Basics, Drink. As many as fit on one line show first, then a "…" button. The rest sit on a second line that shows after "…", or at once when the recipe has one of them. The count follows the width of the line: `js/type-row.js` measures a hidden copy of the row (`ResizeObserver`), so a Dutch name or a wider window moves chips between the lines. A chip keeps room for its check mark, so picking a type moves no other one. The filters panel uses the same picker, see [Search and filters](search.md). `js/type-row.js` loads with `JSHost.ImportAsync` after the picker's first render, not at the start of the app (see [Fast start](../fast-start.md), rule 7). If it does not load, the picker keeps three types on its first line, and the warning "Type row script did not load…" is logged.
- **The top row** of each page is the [back button](navigation.md#the-back-button) and the page's title, which sits in the middle of the page from 360 px wide (see [Navigation](navigation.md#the-back-button)). The button says "Back": on page 1 it goes to the recipe, or to the start screen for a recipe never saved, dropping what was typed and not saved; on pages 2 and 3 it goes to the page before.
- **The page count** ("Page n of 3", "Pagina n van 3") is the first item of the block at the bottom of each page, centred, right above Next (pages 1 and 2) or above Publish or Save (page 3).
- **Next** saves a new recipe or a draft, so nothing typed is lost. After the first save of a new recipe, page 1's address becomes `/app/recipes/{id}/edit`, so the browser's Back from page 2 returns to it with what was typed. A published recipe saves only with "Save" on page 3, so others never see half an edit. Next, and Back on pages 2 and 3, keep what was typed: `RecipeEditor` holds the recipe while the editor is open; Back on page 1 drops it.
- **Page 2:** tap a line to change, move or remove it. "+ Section" starts a heading such as "For the sauce". A line moves past its neighbour, or into the next section at a section's edge. The ingredient field suggests catalogue names in either language that match the typed text, ignoring case and accents: the same name first, then names that start with it, then names that hold it. Page 2 loads the catalogue each time it opens, so ingredients that other members' published recipes use show up (what the catalogue holds for a member: [Who sees and changes what](#who-sees-and-changes-what)). "+ New ingredient" adds a new one to the catalogue when the recipe saves, in the app's language.
- **Page 3:** each step has a move control around its number: up above it, down below it. In the prep-first layout, moving the last prep step down makes it the first cook step, and back. "Ready in" shows the sum of the step durations until the author types another number. The [list of missing ingredients](#ingredient-coverage) sits above the buttons.
- **Photos:** page 1 has a "Dish photo" field, and a "Box photo" field for a product recipe. A picked photo is sent right after the recipe saves, see [Photos](photos.md#when-a-photo-is-saved).
- **Import:** a new recipe has a small "Import" button at the end of the top row, which opens the import page; the edit page of an existing recipe has the bin button there instead (see Delete below). In Dutch the button says "Import." (with the dot, as a short form of "Importeren"), so the title "Nieuw recept" fits on one line at 390 px (it wraps to two lines at 360 px).
- **After an import** the editor starts with the imported recipe, a banner at the top of page 1 with a summary and the advice to put the steps in the author's own words (it has a close button), and a "Check this line" mark under the lines the import could not read: see [Recipe import](import.md). A recipe typed by hand shows none of these.
- **Delete** is a round bin button at the end of the top row of page 1 of a saved recipe (draft or published), where Import sits on a new recipe. Its accessible name is "Delete recipe" ("Recept verwijderen"). A tap opens a modal dialog over the dimmed page (`DeleteRecipeDialog`, the look of the Share dialog): the heading `Delete "{name}"?`, the line "This can't be undone." and the buttons "Delete" and "Keep it". The focus starts on "Keep it", so Enter never deletes by accident. While the page saves or uploads a photo, the bin is dimmed. "Keep it", Escape or a tap on the dimmed page close the dialog and the focus goes back to the bin. "Delete" closes it, deletes the recipe, takes it out of the list kept on the device (`RecipeListStore.Remove`), and goes to the start screen (a 404 counts as deleted). While it deletes, "Next" is dimmed too. When the server refuses, the dialog is closed and the page shows "Couldn't delete the recipe. Try again." at the top; a signed-out answer ends the session. Pages 2 and 3 have no bin.
- **Space under an add button:** an add button ("+ Prep step", "+ Cook step", "+ Step") that a heading or a field follows on page 3 has 24 px below it (`#steps-panel > .button-outline:has(+ h2, + .field)` in `app.css`), the same as the space above page 2's "Variations".
- **Errors** show under their field, with an icon, before anything is sent: the editor runs the same rules as the server (`RecipeRules`). An error on another page shows at the top with a link to that page.
- **A save from an older version** gets 409: the editor says the recipe changed on another device, keeps what was typed, and offers to load the newest version.

### Ingredient coverage

A published recipe names every ingredient in at least one step. Page 3 of the editor lists the ones the steps still miss, right above the page count and the buttons, so the author can fix it before saving. When no ingredient is missing, nothing about it shows.

```mermaid
block-beta
    columns 1
    top["‹ Back · Steps"]
    layout["Layout: (•) Prep first ( ) One list"]
    prep["Prep"]
    step1["① Snijd de kippendij en de knoflook fijn."]
    missing["Not in a step yet:<br/>• ui<br/>• gember<br/>[Vegan: 1 not in a step yet] (one button per other tab that misses, only with variations)<br/>You can publish once every ingredient is in a step."]
    actions["Page 3 of 3<br/>[Publish] [Save as draft]"]
```

- **The list** has the open tab's missing ingredients, once each: two lines of the same catalogue ingredient give one name. The names keep the order of the ingredient list and are the names the list shows (the app's language, the plural where the list shows one). A new ingredient shows its typed name. It is plain text (a bold line that names the list, and a `<ul>`): no chip, no button, no danger colour, and not pinned. A long name wraps. Without ingredients, or when every one is in a step, there is no list.
- **It follows each key:** the step text binds to `oninput`, so a name leaves the list as soon as the author types it, and comes back when it is deleted. A variation's step fields tell the page through `OnChanged`, because the list is the page's.
- **The line** under the list is in the grey of a note: "You can publish once every ingredient is in a step." on a draft, "You can save once every ingredient is in a step." on a published recipe. It shows from the start, while any tab misses an ingredient.
- **Other tabs:** with variations there is one button for each other tab (the original included) that still misses ingredients: "{tab}: {n} not in a step yet". It opens that tab and moves the focus to it. The area shows also when the open tab is complete, so it always says what holds back the button. A tab that misses one keeps its " !" mark.
- **Publishing is blocked** while one is missing: "Publish" on a draft and "Save" on a published recipe stop and send nothing. The buttons stay enabled: a disabled button can't take focus and doesn't say why. After each refused press the page opens the first tab with an error, and the line is a new element with `role="alert"`, so a screen reader announces it every time. Typing in a step, or removing or replacing one, makes it a plain note again. "Save as draft" and "Next" still save.
- **The page of a contributed variation** ([Contributed variations](contributed-variations.md)) shows the same list for its one variation, above its Save button, with the "save" line. A change to its steps or its ingredients works out the list again and makes the line a plain note.

#### Matching

`IngredientMentions` in `RSipe.Lib` finds where a step names an ingredient. `IngredientCoverage.Missing` uses it to list the ingredients no step names, and the editor and the server both call that, so they agree. The [amounts in steps](#amounts-in-steps) use `IngredientMentions` too, so the list and the amounts never disagree about what a step names.

- A step names an ingredient when one of its names stands in the step text as whole words: the name or the plural, in Dutch or English, from the catalogue; one of the catalogue ingredient's [short words](#short-words) ("boter" for roomboter); or the typed name of a new ingredient.
- Case and accents don't count (`TextNormalizer`), and `’` counts as `'`.
- A word is letters and digits. A hyphen or an apostrophe between two of them belongs to the word: "ui" is not in "uit" or "lente-ui", and "paprika's" is one word.
- A name of several words matches as a phrase: "rode ui".
- Where names overlap the longest wins: "rode ui" in a step is not also a mention of "ui".
- Words that are neither a name nor a short word don't count. Staples (salt, oil) need a step too.
- A name with no letter or digit (an emoji) can't be matched, so that ingredient never counts as missing: otherwise its recipe could never be published.
- A mention has the start and length of its words in the step text as the author wrote it. `TextNormalizer` folds and drops characters ("ß" becomes "ss", a soft hyphen goes), so it hands back the original index of each normalized character, and a combining accent right after a word stays inside the mention.
- A name that two ingredients share gives a mention for each, at the same place.

#### Short words

The catalogue holds, for the ingredients that need them, the shorter words cooks write: "boter" for roomboter, "kaas" for geraspte kaas, "olie" for olijfolie, "kip" for kipfilet and kippendij, "knoflook" for teen knoflook. They are in the column `Ingredients.ShortNames` (one text, the words of both languages separated by `;`), come to the client in `IngredientName.ShortNames`, and `CoverageIngredient.Of` adds them to the names the matching reads. So the coverage check, the amounts in steps, the strike-through of avoided ingredients and a variation's swaps all count them, and a replaced line keeps the short words of both lines.

- A name beats a short word that is the same words: with "ui" and "rode ui" in a recipe, "ui" in a step is a mention of "ui" only.
- A short word that only short words have counts for each ingredient that has it: "kaas" covers geraspte kaas and parmezaanse kaas both. The list leaves out words that mean another food for that ingredient: no "kaas" for pindakaas, no "butter" for peanut butter. A short word that is also another ingredient's name ("paprika" for red pepper, "gember" for ground ginger) loses to that name when both are in the recipe.
- The list is `src/RSipe.DAL/Seed/20261213-short-names.csv` (`name_en,name_nl,short_names`), found by the normalized English name, and the migration `AddIngredientShortNames` adds the column and fills it from the file (`ShortNamesSeed`, as `GramsPerCupSeed`). Like the other seed files it never changes once shipped. `ShortNamesSeedTests` checks that every row names a catalogue ingredient by both names, that no short word is a name of the ingredient itself or twice on a row, and pins the file's SHA-256. The words are Claude's list, checked by Roel after the merge.
- A client or server of an older release ignores the field or sends none: the matching then reads the names only.

#### On the server

`RecipeRules.CheckCoverage` returns `steps.ingredients: NeedsIngredientsInSteps` when there is a step and an ingredient is named in none. It comes next to `CheckPublish`, because a save names a catalogue ingredient by id only: the caller brings the names. `RecipeOrchestrator` runs it for a publish (on the stored recipe) and for a save of a published recipe (after it resolves the lines, so a line that came by id has its catalogue names). A draft saves anyway. With no step, `NeedsStep` says it and this rule stays quiet.

```mermaid
sequenceDiagram
    actor Cook
    participant Page as Page 3
    participant List as Missing list
    participant Step as Step field
    participant API as /api/v1/recipes
    Cook->>Step: types "snijd de ui"
    Step->>Page: oninput
    Page->>List: names from MissingByTab (Missing(ingredients, steps))
    List-->>Cook: "ui" leaves the list
    Cook->>Page: Publish while "gember" is in the list
    Page-->>List: refused, nothing sent
    List-->>Cook: "You can publish once every ingredient is in a step." (an alert)
    Cook->>Step: types "gember"
    Step->>Page: oninput
    Page->>List: the list is gone
    Cook->>Page: Publish
    Page->>API: PUT, then POST /publish
    API->>API: CheckPublish and CheckCoverage
```

#### Scope

The check covers the recipe as a whole, and each variation as the cook reads it ([Variations](#variations)). A step's ingredients are found by matching names, and nothing about it is stored.

## Who sees and changes what

Every member sees every published recipe, and only its author changes it. The rules, with the test that holds each:

| What | Rule | Test |
|---|---|---|
| The list | Without `by`, every published recipe and the caller's own drafts (an app version cached on a phone asks this). `by=home`: the caller's own recipes and the ones they pinned. `by=others`: the published recipes of other members | `RecipeApiTests.List_ShowsPublishedRecipesAndOwnDraftsNewestFirst`, `SearchApiTests` |
| A recipe | Any published recipe; someone else's draft is 404 | `Get_PublishedRecipe_OthersSeeItButNotAsTheirs`, `Get_SomeoneElsesDraft_Returns404` |
| Save, publish, delete | Only the author: 403 for a published recipe of someone else, 404 for their draft | `OtherUser_CantSavePublishOrDeletePublishedRecipe`, `OtherUser_SomeoneElsesDraft_GetsNotFoundForEveryChange` |
| The catalogue | Ingredients with checked labels (the seed list counts as checked), the ingredients of any published recipe (also those a [contributed variation](contributed-variations.md#rules) brings in), and those of the caller's own recipes. A new ingredient typed in someone else's draft is hidden until a published recipe uses it, and a deleted draft takes it out of sight again. A new name that matches a hidden ingredient reuses its row: only the name is shared, never the draft. A save that names a hidden ingredient by id gets `UnknownValue`, the same as an id that does not exist | `Ingredients_NewOneInADraft_IsHiddenFromOthersUntilAPublishedRecipeUsesIt`, `Create_HiddenIngredientId_Returns400ForOthersButNotForTheAuthor` |
| Search engines | `noindex` on every path except `/` ([Security headers](security-headers.md)) | `LandingPageTests.OtherPath_HasNoIndex` |

These hold with the Development sign-in and with login sessions alike (`SessionTests`). A member who leaves keeps their published recipes and the variations they added as "former member" and loses their drafts ([Login](login.md)).

On a shared device the app also keeps nothing of the last member when the next one signs in: at every end of a session it forgets the recipe list (it holds drafts), drops the editor's working copy and removes the step timers, the places kept by cooking mode and the shopping list ([Login](login.md#the-app)); the browser's own cache of the [photos](photos.md#security-and-privacy) stays. Text typed in the editor and not saved is lost then; a session ends mid-edit only when it ends in another tab or window of the same browser ("Sign out" clears the one session cookie), on another device ("Sign out on all devices"), by a removal by the admin, or after 180 days without use.

## Data

The migration `AddRecipes` adds the tables, and later migrations add to them (`AddGramsPerCup`, `AddIngredientShortNames`, `AddRecipePhotos`, `AddRecipeViewsAndPins`; the rules every migration follows are in [Migrations](../migrations.md)). Each only adds, so the release before it keeps working on the new schema.

```mermaid
erDiagram
    Users ||--o{ Recipes : "is the author of"
    Recipes ||--o{ RecipeIngredients : has
    Recipes ||--o{ Steps : has
    Recipes ||--o{ RecipePhotos : "has at most two"
    Ingredients ||--o{ RecipeIngredients : "is used in"
    Users {
        int Id
        string DisplayName "empty: former member"
    }
    Recipes {
        int Id
        string Name
        string NameNormalized
        string Description
        int Types "flags"
        int YieldAmount
        int YieldUnit "people, pieces, tins"
        int ReadyInMinutes
        int StepLayout "prep first, one list"
        int SourceKind "own, website, product, copied"
        string SourceName
        string SourceBrand
        string SourceLink
        int AuthorId
        datetime CreatedAt
        datetime UpdatedAt
        datetime PublishedAt "empty: draft"
        int Version "concurrency token"
    }
    RecipeIngredients {
        int Position
        decimal Amount "empty: none"
        int Unit
        int IngredientId
        string Section
        string Note
        bool DontScale
    }
    Steps {
        int Position
        string Text
        int DurationMinutes
        bool IsPrep
    }
    Ingredients {
        int Id
        string NameNl
        string PluralNl
        string NameEn
        string PluralEn
        string NameNlNormalized "unique"
        string NameEnNormalized "unique"
        int Diet "empty: unknown"
        int Allergens "flags, empty: unknown"
        int DaysFresh
        int Section "supermarket section"
        bool IsStaple
        bool LabelsVerified
        int GramsPerCup "empty: unknown, only the import uses it"
        string ShortNames "words of both languages split by semicolon, empty: none"
    }
```

- **Normalized names:** lower case, accents removed, spaces trimmed and collapsed, by `TextNormalizer` in `RSipe.Lib`: "Crème fraîche" becomes "creme fraiche". Combining accents (an "e" plus a separate accent mark, as some pasted text has) and invisible characters (a zero-width space, a soft hyphen) are dropped. It uses a table of its own, not Unicode normalization, so the server and the browser (which has no culture data) give the same result. An ingredient's normalized names are unique per language.
- **Enums** are stored as numbers: a value keeps its number for good. The API writes them as names.
- **Units:** g, kg, ml, l, tablespoon, teaspoon, pieces, pinch, and no unit.

## API

Every call needs a signed-in member: without one it answers 401. Errors are JSON ProblemDetails.

| Call | Answer |
|---|---|
| `GET /api/v1/recipes` | The list, newest first, with only what the list shows, also when it was listed, its views, when the caller last opened it and when the caller pinned it ([Pins and views](pins-and-views.md)). Without `by` it holds every published recipe and the caller's drafts; `by=home` holds the caller's own recipes and the ones they pinned (the start screen), and `by=others` the published recipes of other members (the Find page). Optional parameters `q`, `by`, `types`, `ready`, `readymin`, `with`, `without` and `fits` search and filter it, see [Search and filters](search.md#api); a bad one gives 400. A summary has `breaksRules`, see [Food rules](food-rules.md#api) |
| `GET /api/v1/recipes/cooks` | The members the Cook filter of the [Find page](search.md#find-recipes) offers: id and name |
| `GET /api/v1/recipes/{id}` | The whole recipe, or 404 for someone else's draft |
| `POST /api/v1/recipes` | Creates a draft for the caller: 201 with the recipe |
| `PUT /api/v1/recipes/{id}` | Saves the whole recipe: 200 with it, its `version` one higher |
| `POST /api/v1/recipes/{id}/publish` | Publishes: 200 with the recipe; again on a published recipe changes nothing |
| `DELETE /api/v1/recipes/{id}` | Deletes: 204 |
| `GET /api/v1/ingredients` | The catalogue for the ingredient picker: id, names, short words, diet and allergens (`null` when not known), as [Who sees and changes what](#who-sees-and-changes-what) says |
| `POST /api/v1/recipes/{id}/views`, `PUT` and `DELETE /api/v1/recipes/{id}/pin` | Count a view, pin and unpin for the caller, see [Pins and views](pins-and-views.md#api). `GET /api/v1/recipes/{id}` has `isPinned` |
| `/api/v1/recipes/{id}/share` | The recipe's share link, see [Share links](share-links.md#api) |
| `/api/v1/recipes/{id}/variations`, `/api/v1/recipes/variations` | Variations other members add to a recipe, and a member's own list, see [Contributed variations](contributed-variations.md#api) |
| `/api/v1/recipes/{id}/photos/…` | The recipe's photos: `PUT` and `DELETE` on `…/photos/dish` and `…/photos/box`, `GET` on `…/photos/{name}`, see [Photos](photos.md#on-the-server). `GET /api/v1/recipes/{id}` has `dishPhoto` and `boxPhoto` (name and sizes, or `null`), and the list has `photoName` |
| `GET /api/v1/ingredients/grams-per-cup`, `POST /api/v1/import/link` | For the recipe import: see [Recipe import](import.md) |

- **Rights:** only the author saves, publishes or deletes (403 for others; 404 when it is someone else's draft). A group filter, `RequireMemberFilter`, answers 401 for every call in the group, so a new endpoint can't forget it. `JsonOnlyFilter` answers 415 to a body that is not JSON (see [Security headers](security-headers.md#calls-from-other-sites)); the photo upload is the one other body, with a content type of its own.
- **Layers:** `RecipeEndpoints` reads the body, calls `RecipeOrchestrator` (or `ContributionOrchestrator` for a contributed variation, see [Contributed variations](contributed-variations.md#api)) and turns its outcome into a status code. `RecipeOrchestrator` holds the rights, the rules, the stale check and the ingredient lookup, and reads and writes through `RSipeDbContext`. The body of a create or a save is limited to 1 MiB, by the app (`Program.cs`) and by Apache. The rules for the text of a recipe do not add up to that limit: a recipe with 10 variations that each hold 50 steps of 2000 characters is over it, and a save of it is refused with 413 before the rules run. Real recipes are a few KB, so the limit and the rules are left as they are.
- **A save** sends the whole recipe with the `version` it started from. An older version gets 409; two saves at once run one after the other (each opens a write transaction first), and the second gets 409 from the version check. A line names a catalogue ingredient by id, or a new one by name and language: the server reuses an ingredient with the same normalized name in either language.
- **Logging:** a refused or rejected call logs the recipe id, the action and the broken rules, never who called: a warning for 403 and 400, Information for 404 and 409. A call without a member logs its route template at Information, because every start of the app without a signed-in member makes one.
- **Rules** (`RecipeRules`, the same in the editor): name 1 to 120 characters on one line (a required name, source name, brand or new ingredient name that is empty after normalizing, such as one of only zero-width spaces, soft hyphens or loose accent marks, counts as empty); description at most 2000; at most 100 lines and 50 steps; step text 1 to 2000; amount above 0 and at most 100000; step duration 0 to 1440 minutes; ready-in 0 to 10080; yield 1 to 1000; a website source needs a name and a link, a product source a brand; a link is at most 500 characters and starts with `https://` or `http://`; section at most 60, note 200, a new ingredient's name 80, source name and brand 120. A 400 lists the broken rules per field, such as `{"errors": {"sourceLink": ["LinkNotWeb"]}}`; the client shows its own text for each.
- **Publishing** also needs at least one type, one ingredient and one step, and every ingredient named in a step (`steps.ingredients`, `NeedsIngredientsInSteps`: see [Ingredient coverage](#ingredient-coverage)). A published recipe keeps to that on every save.

```mermaid
sequenceDiagram
    actor Cook
    participant Editor as Editor (Blazor)
    participant API as /api/v1/recipes
    participant DB as SQLite
    Cook->>Editor: Next on page 1
    Editor->>Editor: RecipeRules.CheckSave
    Editor->>API: POST the recipe
    API->>DB: Insert, version 1
    API-->>Editor: 201, id and version
    Cook->>Editor: Publish on page 3
    Editor->>Editor: RecipeRules.CheckPublish and CheckCoverage
    Editor->>API: PUT the recipe, version 1
    API->>DB: Update where version = 1
    API-->>Editor: 200, version 2
    Editor->>API: POST /publish
    API-->>Editor: 200, published, version 3
```

## Development sign-in

Local runs and tests can sign in without a mail: the cookie `rsipe-dev-user` names a synthetic user, and every call with it acts as that user, who is added on first use. `GET /api/v1/dev/sign-in?name=Mia` sets the cookie (default name "Test cook") and opens the app; `GET /api/v1/dev/sign-out` clears it. The cookie is `HttpOnly`, `SameSite=Strict` and sent only to `/api`. Only the Development and Testing environments have it; with the [login](login.md#the-switch) on as well, a call with this cookie uses the Development sign-in and any other call the session. In Production neither the scheme nor these paths exist. The server's unit sets Production (`deploy/rsipe-com.service`). Tests sign in with `CreateClientFor(name)` (`Support/FactoryClients.cs`), on an `AppFactory` or a factory made from it.

## Scaling

The stepper (−, a number, +) works in the yield's own unit, from 1 to 1000, for people and tins; a recipe in pieces counts [batches](#batches). Each amount is multiplied by the new yield ÷ the recipe's yield and rounded by `Scaling` in `RSipe.Lib`:

| Unit | Rounded to |
|---|---|
| g, ml | 0.5 below 10; 1 from 10 to 100; 5 above 100 (150 g × 1.5 = 225 g) |
| kg, l | 0.05 |
| tablespoon, teaspoon, pinch, pieces, no unit | a quarter, shown as ¼ ½ ¾ (3 tbsp × 1.5 = 4½ tbsp) |

An amount above zero never rounds to zero: it shows the smallest step of its unit. Lines marked "don't scale" and lines without an amount stay as written. At the recipe's own yield the page shows the author's amounts. The steps keep their own text, except for the [amounts in brackets](#amounts-in-steps), which follow the servings. While scaled, a note above the steps says so. The ready-in time doesn't change.

### Batches

A recipe whose yield is in pieces ("25 pieces") counts batches instead: the yield the author wrote is one batch (`ServingRules.InBatches`, `RSipe.Lib`). The stepper on the recipe page and on the [shopping list](shopping-list.md) goes ½, 1, 2, 3 … batches, and the words after it show the pieces: "Makes − 2 + batches · 50 pieces", "Makes − ½ + batch · about 12 pieces". Recipes for people and for tins keep the stepper above. The editor, the database and the API don't change: the yield stays a whole number of pieces.

```mermaid
flowchart LR
    stepper["Stepper: ½, 1, 2 … batches"] --> servings["Servings in pieces: 12.5, 25, 50 …"]
    typed["Typed: ½, 0,5, 1.5, 26 …"] --> fit["ServingRules.Fit: the nearest batch value"]
    kept["A value kept on the phone"] --> fit
    fit --> servings
    servings --> scale["Scaling.Scale(line, yield, unit, servings)"]
    scale --> whole{"Whole batches, 2 or more?"}
    whole -- yes --> exact["The author's amount × batches, no rounding"]
    whole -- no --> round["Rounded per unit, as above"]
```

- **Batch values:** ½, then the whole numbers 1, 2, 3 … up to the largest n with n × yield ≤ 1000 pieces. A recipe of more than 500 pieces has ½ and 1 only. − at ½ and + at the largest value are disabled.
- **Whole batches are exact:** 113 g for 2 batches is 226 g, not the 225 g the rounding gives, so a pack of 8 g vanilla sugar becomes 16 g, then 24 g. Half a batch rounds per unit as above (8 g → 4 g, 113 g → 57 g, 1 egg → ½). "Don't scale" lines stay as written.
- **Servings** stay counted in pieces everywhere (`decimal`): 2 batches of 25 are 50, half a batch is 12.5. Half a batch of an odd yield shows "about 12 pieces" (rounded down), and no piece count when it is under 1 piece (half a batch of 1 piece).
- **Typing** in the field (a text field with a decimal keyboard) takes "½", "0,5", "0.5", "1½" or a whole number. A value between batch values goes to the nearest one, a half going up (1.5 → 2), and anything below 0.75 goes to ½; a value past the end goes to the end (`ServingRules.Fit`).
- **Kept values:** a shopping list entry or a cooking place from before batches may hold a value off the batch values (26 pieces for a yield of 25). It shows and sums as the nearest batch value (1 batch) and is written back at its next change.
- **Texts:** "Scaled from 1 batch. Back to 1 batch", "The amounts in brackets are for 2 batches. The rest is written for 1 batch.", print "For 2 batches (50 pieces), scaled from 1 batch (25 pieces)", and the shopping list's lines in batches. "Batch" is also the Dutch word ("1 batch · 25 stuks").

Amounts use the app's number format: "1,5" in Dutch, "1.5" in English (`AmountText`). The editor reads "1,5", "1.5", "½", "1½" and "1 1/2". Units show in the app's language (el and tl in Dutch, tbsp and tsp in English). An ingredient shows its name in the app's language, else the other one; with a plural in the catalogue it shows the plural for a counted amount other than 1 and for any weight or volume: "1 onion", "1½ onions", "500 g potatoes" (`IngredientText`).

## Amounts in steps

A cook who reads "Snijd de ui en de knoflook fijn" should not have to look back at the ingredient list. Where a step names an ingredient for the first time in the recipe, the step shows its amount right after the name: "snijd de ui (**1½**) en de knoflook (**3 + 1½**) fijn". Nothing is stored: the step text stays as the author wrote it, and the brackets are computed when a step shows. There is no migration and no API change.

```mermaid
sequenceDiagram
    participant Page as RecipePage or CookingPage
    participant Amounts as StepAmounts (RSipe.Lib)
    participant Mentions as IngredientMentions
    participant Text as StepText
    Page->>Amounts: Of(step texts in numbered order, ingredient lines), once per load and per pick of a variation
    Amounts->>Mentions: Find(step text), for each step
    Mentions-->>Amounts: mentions (start, length, ingredient key)
    Amounts-->>Page: pieces per step: text, then the lines whose amounts follow it
    Page->>Text: pieces, the recipe's yield, the servings
    Text->>Text: Scaling.Scale(line), RecipeText.Amount: "1½", "3 + 1½"
    Text-->>Page: text, " (", bold amount, ")"
```

- **First mention only.** The steps are read in the order the page numbers them (prep steps first in the prep-first layout, as `CookingSteps` orders them). The first step that names an ingredient shows its amount; later mentions, in the same step or a later one, show the text as written. So "the rest of the butter" is never read as a second full amount. An ingredient first named in a cook step shows its amount there.
- **Several lines.** An ingredient on several lines (one catalogue ingredient, such as garlic in two sections) shows the amount of each line in the ingredient list's order, joined by " + ": "(3 + 1½)", "(50 g + 1 el)". It is not added up: a total is wrong when the step uses one portion. A line without an amount adds nothing. An ingredient with no amount at all shows no brackets, and its first mention is used up.
- **Look.** The amount and unit are those of the ingredient list (`RecipeText.Amount`: the app's number format and units, also inside a step written in the other language), in bold (`strong.step-amount`, not the list's `amount` class, which is a column of fixed width), with the step's own colour for the brackets. The brackets are elements of their own: the step text is still encoded text with its line breaks (`white-space: pre-line`), and nothing in it becomes markup. Removing the brackets gives the step's text back exactly (`StepAmountsTests`): the stored text, or in a variation its swapped and cut text. A screen reader reads the amount in place.
- **Scaling.** The amounts follow the servings stepper on the recipe page, and the servings picked for cooking mode, through `Scaling.Scale(line, …)` (also in [batches](#batches)): a "don't scale" line stays as written. A change of servings scales the lines again; the matching runs once per load and per pick of a variation. While scaled, the note above the steps says "The amounts in brackets are for 6 people. The rest is written for 4 people.", or, when no step shows an amount, "The steps are written for 4 people."
- **Where.** The recipe page, the printed page (the same `StepList`) and the step screen of [cooking mode](cooking-mode.md). Not in the editor, which shows the raw text, and not in cooking mode's "All steps" rows, which are a label.
- **Where it can be wrong.** Names of both languages count, and a name that is also another word counts too: "butter the tin" shows the amount of the butter there, at its first mention. The author can reword the step. A number the author wrote before the name ("2 uien") is followed by the amount as well: "2 uien (2)".

## Seed list

The catalogue starts with 206 ingredients of everyday Dutch home cooking, from `src/RSipe.DAL/Seed/20261208-ingredients.csv`, which GitHub shows as a table: names and plurals in Dutch and English, diet (vegan, vegetarian, fish, meat), the 14 allergens of Regulation (EU) No 1169/2011 Annex II, the supermarket section and staple. Days fresh stays empty. The migration reads the file from the DAL assembly (`IngredientSeed`), so the bundle needs no extra file, and marks the labels as verified. The file never changes once it ships, because a new database runs the same migration: a later change comes as a new file and a new migration that never overwrites a label someone changed. `IngredientSeedTests` checks every value, both names on every row, no name twice after normalizing (across both columns, since the server matches a new name against both), and plurals in pairs. It also pins the file's SHA-256, so an edit fails with a message to add a new file instead. The file holds no commas or quotes inside a field: the reader splits on commas only and refuses a quote.

## Variations

An author adds named variations to a recipe, such as "Vegan": a set of changes to the ingredients, and steps of its own. A cook picks one at a time. The recipe page, cooking mode, print and the step timers follow the pick. A variation belongs to the author's recipe and has the recipe's rights: only the author changes it, and a draft's variations stay private. Other members can add variations of their own to a published recipe: see [Contributed variations](contributed-variations.md). The picker lists them after the author's.

### What the cook and the author see

- **A code, an icon and a colour:** a variation has a code from a fixed list besides its name: Other (the default), Vegan, Vegetarian, Spicy, Gluten free, Dairy free. Each code has an icon and a colour, drawn before the name by `VariationCodeIcon`: a leaf for Vegan and Vegetarian (both green), a pepper for Spicy (orange), a crossed ear of wheat for Gluten free (yellow), a crossed drop for Dairy free (purple), two arrows for Other (the muted text colour). The colour never carries the meaning alone: the icon's shape and the name are beside it, and a screen reader gets the code's word as hidden text (not for Other). The four colours are the palette tokens `--code-green`, `--code-orange`, `--code-yellow` and `--code-purple`, at least 4.5:1 on `--bg`, `--panel`, `--field` and `--selected` in both themes (`ThemeTests`; values and ratios in [theme](theme.md)). In print the icons are black, and dark grey for Other.
- **The original's icon:** when every ingredient of the recipe is vegan, "Original" has the Vegan icon too; when every one is vegan or vegetarian, the Vegetarian icon (`RecipeDiet.Of`, from the diet of each catalogue ingredient). An ingredient with no known diet (a new one) or a fish or meat ingredient gives no icon.
- **The picker** is on the recipe page under the tiles when the recipe has variations: a radio group with the legend "Variation", "Original" and one choice per variation, each with the icon of its code. A recipe with no variations shows none of it, whatever its diet: no group, no button, no icon (the [diet and allergen row](diet-and-allergen-icons.md) is a separate row, which every recipe has). The exception is a member who is not the author of a published recipe: they get the group with "+ Add your variation" ([Contributed variations](contributed-variations.md)). It starts at Original each time the page opens, unless the address names one (`/app/recipes/{id}?variation=2`; a number no variation has is Original), or the page opens one of the author's that fits the member's [food rules](food-rules.md#what-the-member-sees). A line under it sums up the changes: "tofu instead of chicken thighs, without fish sauce, plus lime". A pick replaces the history entry instead of adding one.
- **Ingredients and steps** follow the pick. A replacement stands where the line it replaces stood, with "instead of {name}" after it. A left-out line is gone. An added line goes at the end of the section its own section names (at the end of the list when no line left in the variation has that section), and says "added". In a step, a replaced ingredient's name is swapped for the new one, in the same language and number. A short word (such as "boter") takes the new name in the app's language, in the singular. It has the swap colour and a dotted underline, and a hidden "(instead of {name})" for a screen reader. A left-out ingredient's name is dropped, with the article before it and, when the name stands next to another ingredient name, the "and" or comma between them: "Add the fish sauce and the lime." becomes "Add the lime." A word that starts a sentence or a line after a cut gets a capital, a sentence that was only the name goes with the punctuation mark after it (a full stop, comma, colon and so on), and a line that has nothing left (such as a bullet) goes, as do blank lines at the start of the step. A comma before the "and" goes too ("the rice, the onion, and the lime" without the lime is "the rice, the onion"), and a line break ends a list, so a cut never joins two lines. A joining word stays when anything else stands between it and the other name: "Add the lime (or the fish sauce)." becomes "Add the lime (or)." A step with no word left is not shown. A step that only the variation has (its own or a replacement) shows the variation's name after it, on the recipe page, in print and in cooking mode. The words around a swapped name stay as written, so "an onion" can become "an lime". The author can replace a step that reads badly after a swap. [Amounts in steps](#amounts-in-steps) follow the variation's lines.
- **The editor, page 2:** a "Variations" part under the ingredients. A variation has a name, a code (a radio group of the six codes, each with its icon) and a list of changes: Replace (pick the base line, then fill in the new line with the line form and the catalogue picker), Leave out, Add. An added line takes the section picked above its form (a recipe with two or more sections). Renaming or removing a section moves the added lines in it too. Removing a variation asks first. Under the code choice a notice names the ingredients of the variation's result that the catalogue says do not fit the code; it only warns, the save still goes through ([Contributed variations](contributed-variations.md), "The app"). Removing a base line that a variation changes asks first too, names the variations, and removes those changes with it.
- **The editor, page 3:** with a variation, tabs "Original" and one per variation, each with its icon (`role="tablist"`: one tab in the tab order, the arrow keys, Home and End move between them). A variation's tab has the base steps as that variation reads them (swapped names marked, and a note on a step with nothing left) with "Replace step {n} for {name}", its own steps (an added step has "Comes after", which places it after a base step; in the prep-first layout the step takes the Prep or Cook group of the place it stands in, and a prep switch shows only where Prep meets Cook (after the last prep step, or before step 1 when no step is a prep step), where it decides the group and a prep step is listed before a cook step; steps after the same base step keep the order they were added in, and "Comes after" puts a step where it is chosen but does not reorder two steps after the same base step) and "Use the original" on a replacing step, which stands in the Prep or Cook group of the step it replaces. A tab whose variation misses an ingredient shows "!" with a hidden text. The [list of missing ingredients](#ingredient-coverage) above the buttons shows the open tab's missing names, and a button for each other tab that misses some. The author's variation name wraps on the recipe page and in the editor, and the cooking header cuts it with an ellipsis, so a long word never makes the page scroll sideways at 320 px. The "+ Step for {name} only" button adds a step that stays out of the original and the other variations.

```mermaid
flowchart LR
    Pick["Cook picks a variation"] --> Apply["RecipeVariations.Apply: lines, steps, swaps"]
    Apply --> Page["Recipe page"]
    Apply --> Cook["Cooking mode"]
    Apply --> Print["Print"]
    Pick --> Timers["Step timers: recipe, variation, step"]
```

### Rules

`RecipeRules` checks them, in the editor and on the server: a name of 1 to 60 characters on one line, unique in the recipe ignoring case and accents; a code that is in the list (`variations[0].code`); at most 10 variations; at most 30 changes in one; a replace or leave-out names a line of this recipe, and a line has at most one change per variation; a new line follows the line rules; a variation's step follows the step rules, and a cook sees at most 50 steps in any variation (a contributed variation that the author's steps push over it is marked and hidden from other members). To publish, each variation has at least one change or one step. A 400 names the field, such as `variations[0].name`.

**Coverage per variation** (`VariationCoverage`): publishing, and a save of a published recipe, are refused while a variation has an ingredient that none of the steps it shows names. A replacement counts as named where the original or the new ingredient is named, an added one needs a step that names it, a left-out one needs none, and the other base lines still need a step in the variation. The 400 names the variation (`variations[0].steps.ingredients`).

### Data

One migration, `AddVariations`, adds three tables and changes no existing one, so the release before it keeps working on the new schema.

```mermaid
erDiagram
    Recipes ||--o{ Variations : has
    Variations ||--o{ VariationChanges : has
    Variations ||--o{ VariationSteps : has
    Ingredients ||--o{ VariationChanges : "is brought in by"
```

- A save re-creates a recipe's lines and steps with new ids, so a change points at the base line, and a variation step at the base step, by position (a number from 0 in the author's order), not by id. The editor keeps the positions right when lines or steps move or go.
- A variation has a code (`VariationCode`; a number in the `Code` column, 0 for Other, so a code keeps its number: add new ones at the end). A catalogue ingredient (`IngredientName`) carries its `Diet`, which the recipe's own icon is computed from, and its `Allergens`, which the [food rules](food-rules.md) and the [code check](contributed-variations.md#the-app) of a contributed variation read. Each ingredient line of a recipe sends the catalogue ingredient's supermarket section (`ShopSection`, none for a typed ingredient) and staple flag (`IsStaple`), which the [shopping list](shopping-list.md) sorts and sums by.
- A change has a kind (Replace, LeaveOut, Add; stored as a number), the base line's position (Replace, LeaveOut) and the new line (Replace, Add). A variation step either replaces the base step at a position, or follows the base step at a position (-1 for before the first step).
- **API:** `GET /api/v1/recipes/{id}` returns `variations` in the author's order (each with its `code`, written as its name, such as `"Vegan"`), and a save carries them with the rest of the recipe. A save without the `variations` field for a recipe that has variations is refused with 400, so a client from before variations cannot drop them. A new ingredient typed in a variation follows the catalogue rule: hidden from others until a published recipe uses it.
- **After a revert** the release before ignores the three tables. A save in it re-creates the lines and leaves the variations as they are, so a Replace or LeaveOut keeps its line position, which may then point at another line, or at none (then it is ignored).
- **Not covered:** search and filters on a variation's ingredients (the list stays on the base recipe), and a ready-in time per variation.

## The start screen and fast start

The start screen follows [Fast start](../fast-start.md):

1. Before its first render, `RecipeListStore.ReadCache` reads the list kept on the device, `rsipe.recipes` in `localStorage`, as plain text (`RecipeListText`: one record per recipe, fields split by ASCII separators; its version `v4` has the card photo's name, then when the recipe was listed, its views, when the member last opened it and when they pinned it, and a list saved with another version is read as no list: a `v3` copy held every recipe, so the app asks the API once). The copy holds the start screen's recipes only: the member's own and the ones they pinned. The Find page keeps nothing on the device. The sort choice is kept in `rsipe.sort`, see [Pins and views](pins-and-views.md#sorting). No JSON, HTTP or `IJSRuntime`.
2. The first render shows the first 10 cards of that list (the Pinned row's cards count toward the 10), what a phone screen holds, or, when the last answer was 401, the sign-in form or "sign-in is coming" (from the member kept on the device, see [Login](login.md#the-app)). With all 30 cached recipes drawn at once, a cached start on a phone was 31 ms slower than the build before recipes; with 10 it was 5 ms slower, within the noise (median of 10 starts each, Zenfone 9, 8 Dec 2026).
3. After the first render, behind `Task.Yield()`, it draws the other cards, then fetches the list (`by=home`) and shows it. `data-list-state` on `.recipes` turns from `cached` to `fresh`.
4. It stores the fresh list for the next start. A 401 stores "signed out", and forgets the member kept on the device. When the fetch fails, the cached list stays, and the page tries again once the [retry banner](retry-banner.md)'s health check reaches the API.

## Files

- `src/RSipe.Lib/Recipes/`, `src/RSipe.Lib/Ingredients/`, `src/RSipe.Lib/Text/TextNormalizer.cs`, `src/RSipe.Lib/RSipeJsonContext.cs`
- `src/RSipe.DAL/Entities/`, `src/RSipe.DAL/RSipeDbContext.cs`, `src/RSipe.DAL/Seed/`, `src/RSipe.DAL/Migrations/20261208041948_AddRecipes.cs`
- `src/RSipe.App/Recipes/`, `src/RSipe.App/Security/DevelopmentSignIn.cs`, `src/RSipe.App/Security/DevelopmentSignInHandler.cs`, `src/RSipe.App/Security/Members.cs`, `src/RSipe.App/Security/RequireMemberFilter.cs`, `src/RSipe.App/Program.cs`
- The bin icon of the editor's delete buttons: `src/RSipe.Client/Components/BinIcon.razor`.
- The sort, pins and views have their own files, listed in [Pins and views](pins-and-views.md#files).
- The share links have their own files, listed in [Share links](share-links.md#files).
- The search and filters have their own files, listed in [Search and filters](search.md#files).
- The photos have their own files, listed in [Photos](photos.md#files).
- The food rules have their own files, listed in [Food rules](food-rules.md#files).
- The recipe import's files are in [Recipe import](import.md#files).
- `src/RSipe.Client/Pages/RecipeList.razor`, `src/RSipe.Client/Pages/RecipePage.razor`, `src/RSipe.Client/Pages/Editor/`, `src/RSipe.Client/Components/` (`RecipeMoreMenu.razor` is the More menu)
- The start screen's list and the Find page share `src/RSipe.Client/Pages/RecipeSearchPage.cs`, `src/RSipe.Client/Components/RecipeCardList.razor` and `RecipeListHead.razor`; the Find page's own files are listed in [Search and filters](search.md#files).
- `src/RSipe.Lib/Recipes/RecipeScope.cs`
- `src/RSipe.Client/Services/BrowserPrint.cs`, `src/RSipe.Client/Services/RecipeApi.cs`, `ApiOutcome.cs`, `ApiResult.cs`, `RecipeListStore.cs`, `RecipeEditor.cs`, `RecipeDraft.cs`, `LineDraft.cs`, `StepDraft.cs` and `MissingTab.cs` in `src/RSipe.Client/Services/`
- `src/RSipe.Client/Components/MissingIngredients.razor`, `src/RSipe.Client/wwwroot/css/app.css` (the "missing-ingredients" block)
- `src/RSipe.Client/Services/TypeRowScript.cs`, `src/RSipe.Client/wwwroot/js/type-row.js`, `src/RSipe.Client/Components/TypePicker.razor` (the types row)
- The matching and the amounts in steps: `src/RSipe.Lib/Recipes/IngredientMentions.cs`, `IngredientMention.cs`, `IngredientCoverage.cs`, `CoverageIngredient.cs`, `StepAmounts.cs`, `StepPiece.cs`; `src/RSipe.Client/Components/StepText.razor`, `StepList.razor`
- The short words: `src/RSipe.DAL/Seed/20261213-short-names.csv`, `ShortNamesSeed.cs`, `ShortNamesSeedRow.cs`, `src/RSipe.DAL/Migrations/20261213115942_AddIngredientShortNames.cs`; `tests/RSipe.App.Tests/ShortNamesSeedTests.cs`, `tests/RSipe.Lib.Tests/Recipes/ShortNamesTests.cs`
- The delete dialog: `src/RSipe.Client/Components/DeleteRecipeDialog.razor`, `src/RSipe.Client/Pages/Editor/EditBasics.razor`, `src/RSipe.Client/Services/BrowserShare.cs`, `src/RSipe.Client/wwwroot/js/app.js`
- `tests/RSipe.App.Tests/RecipeApiTests.cs`, `tests/RSipe.App.Tests/IngredientSeedTests.cs`, `tests/RSipe.App.Tests/LandingPageTests.cs`, `tests/RSipe.App.Tests/Support/AppFactory.cs`, `tests/RSipe.App.Tests/Support/FactoryClients.cs`
- `tests/RSipe.Lib.Tests/Recipes/` (`IngredientMentionsTests`, `StepAmountsTests`, `ScalingTests`, `ServingRulesTests`), `tests/RSipe.App.Tests/RecipeTextBatchTests.cs`, `tests/RSipe.Lib.Tests/Text/TextNormalizerTests.cs`, `tests/RSipe.App.Tests/VariationDraftTests.cs` (`MissingByTab`)
- Contributed variations have their own files, listed in [Contributed variations](contributed-variations.md#files).
- Variations: `src/RSipe.Lib/Recipes/` (`RecipeVariation*.cs`, `RecipeVariations.cs`, `Applied*.cs`, `StepSwap.cs`, `VariationText.cs`, `VariationCoverage.cs`, `CoverageChange.cs`, `VariationChangeKind.cs`, `VariationCode.cs`, `RecipeDiet.cs`), `src/RSipe.DAL/Entities/Variation*.cs`, `src/RSipe.DAL/Migrations/20261210052650_AddVariations.cs`; `src/RSipe.Client/Components/VariationPicker.razor`, `VariationCodeIcon.razor`, `VariationsEditor.razor`, `VariationSteps.razor`, `LineMark.razor`; `src/RSipe.Client/Services/VariationDraft.cs`, `ChangeDraft.cs`, `VariationStepDraft.cs`; `src/RSipe.Client/wwwroot/css/app.css` (the "Recipe variations" block, `--swap`, `--code-*`)
- `tests/RSipe.Lib.Tests/Recipes/` (`RecipeVariationsTests`, `VariationTextTests`, `VariationCoverageTests`, `VariationRulesTests`, `RecipeDietTests`), `tests/RSipe.App.Tests/VariationApiTests.cs`, `VariationDraftTests.cs`, `VariationMigrationTests.cs`, `ThemeTests.cs`
