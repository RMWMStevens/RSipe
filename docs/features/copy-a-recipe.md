# Copy a recipe

A member who wants to change another member's recipe makes a version of their own: the editor opens with the recipe filled in. The copy says which recipe it is based on, with a link to it. Roel's decisions are in [the decision records](../decisions/20261222-copy-a-recipe.md).

## What the user sees

- **The row** "Make my own version" ("Maak mijn eigen versie") is on a published recipe of another member, not on the member's own recipe or on a draft. On a phone it is a row of the ["+" menu](recipe-page.md#the-plus-menu); a wide screen shows it as a [direct action button](recipe-page.md#direct-actions-on-a-wide-screen).
- **The variations question.** When the recipe's author added [variations](variations.md), a modal dialog first asks "Take {name}'s variations too?", with a tick box per variation, none ticked, and "Next" and "Close". Without such variations there is no question.
- **The editor** opens at `/app/recipes/new` with the recipe filled in. Nothing is saved until "Next". "Back" on page 1 returns to the original and leaves nothing behind. The phone's or browser's Back to the original drops a copy nobody changed too; a copy with a change or a picked photo is kept as a typed new recipe, as any new recipe is. A translated text over a save rule's length limit is cut, with "…": the draft saves, and publishing asks to fill in that spot.
- **The line** "Based on {name} by {author}" ("Gebaseerd op {name} van {author}") is on the copy: on the recipe page under the source line, as a pill that opens the original, and as text at the top of page 1 of the editor and on paper. The member can't change or remove it.

```mermaid
flowchart TD
    Row["Make my own version (phone '+', wide button)"] --> Has{"Variations of the author?"}
    Has -->|yes| Sheet["Dialog: tick the ones to take, Next"]
    Has -->|no| Editor["New recipe page, filled in"]
    Sheet --> Editor
    Editor -->|"Next"| Draft["A draft of the member, with the line"]
    Editor -->|"Back"| Back["The original"]
```

## What comes along

| Comes along | Does not |
|---|---|
| Name, description, types, season, yield, ready-in, layout | The dish photo and the box photo |
| Ingredients, sections, steps | Variations that other members [contributed](contributed-variations.md) |
| Source: kind, name, brand, link, barcode | The member's swaps, servings and picked variation |
| The ticked variations of the author | Pins, the share link |

- **The text is the text on screen.** A reader of a [translation](translations.md) gets the translated text, and the copy's language is the app's. After "Show original" the copy takes the original text and its language.
- **A product recipe** keeps its barcode, and takes the box photo from Open Food Facts after the save, as after a [scan](barcode-scan.md#the-box-photo).
- The copy is then a normal recipe of the member: a draft first, then published with the same checks. It follows no later change of the original, also no new variation. Only the name in the line does.

## How it works

The copy is made in the editor, not by a server call, so it works without a connection. `RecipeEditor.StartCopy` fills a new draft, and the save carries `basedOn`, the original's id.

```mermaid
sequenceDiagram
    participant Page as Recipe page
    participant Editor as RecipeEditor
    participant API as /api/v1/recipes
    participant DB as SQLite
    Page->>Editor: StartCopy(recipe on screen, ticked variations)
    Editor->>API: POST with basedOn
    API->>DB: Recipes row, and a RecipeOrigins row
    API-->>Editor: the recipe, with basedOn {recipeId, name, authorName}
```

- **The server sets the original only at the create,** and only from a published recipe of another member. Any other id is dropped and the recipe is still saved. A later save ignores the field, so it can't change or remove the line. A [create that is sent again](recipe-api.md#a-create-or-save-that-is-sent-again) makes no second copy.
- **The line is read with the recipe** (`RecipeOrigins.ReadAsync`): the original's name and language as they are now, and its author's name. A member who [left](accounts.md#leaving) shows as "former member".
- **A deleted original** leaves the line as text without a link, with its last name. The delete stores that name in the rows of its copies.
- **On the device** the form and the unsent save keep the line, so a copy that waits for a connection keeps its original through a reload and the send ([Offline drafts](offline-drafts.md)).
- **On the share page** the line is "Based on {name}" without the other member's name, whatever the link's author switch says. The pill opens `/app/recipes/{id}` in the same tab, where a visitor without a session gets the sign-in form ([Share links](share-links.md#the-shared-page-rcode)).

## Data

The migration `AddRecipeOrigins` adds one table. It changes no existing table, so the release before it runs on the new schema.

```mermaid
erDiagram
    Recipes ||--o| RecipeOrigins : "is a copy"
    RecipeOrigins {
        int RecipeId "key, the copy, cascade"
        int OriginalId "no foreign key"
        string Name "the original's name at the copy, or its last one"
        string Language "of the name"
        int AuthorId "the original's author, no foreign key"
    }
```

Recipe ids are never used again, so the id of a deleted original finds no other recipe.

**After a revert** the rows stay and nothing shows them. The older release stores no name when an original is deleted, so such a line shows the name from when the copy was made.

## Files

- `src/RSipe.Client/Components/RecipeAddMenu.razor`, `RecipeTopRow.razor`, `CopyVariationsDialog.razor`, `BasedOnLine.razor`
- `src/RSipe.Client/Pages/RecipePage.razor` (with `RecipePage.State.cs` and `.Actions.cs`), `Pages/Editor/EditBasics.razor`, `EditorPage.cs`
- `src/RSipe.Client/Services/RecipeEditor.Copy.cs`, `RecipeEditor.cs`, `RecipeDraft.cs`, `StoredForm.cs`, `DeviceView.cs`
- `src/RSipe.Client/wwwroot/css/search-and-recipe-page.css` (`.based-on`), `src/RSipe.Client/Resources/Strings.resx`, `Strings.nl.resx` (`MakeOwnVersion`, `BasedOn`, `CopyVariationsTitle`)
- `src/RSipe.Lib/Recipes/RecipeBasedOn.cs`, `RecipeDetails.cs`, `RecipeSave.cs`
- `src/RSipe.App/Recipes/RecipeOrigins.cs`, `RecipeOrchestrator.cs`, `RecipeOrchestrator.Save.cs`, `RecipeMapping.cs`
- `src/RSipe.App/Sharing/ShareOrchestrator.cs`, `SharePageRenderer.cs`, `SharePageText.cs` (`ShareBasedOn`), `src/RSipe.App/wwwroot/css/share.css`
- `src/RSipe.DAL/Entities/RecipeOrigin.cs`, `RSipeDbContext.cs`, `Migrations/20261222205541_AddRecipeOrigins.cs`
- `tests/RSipe.App.Tests/RecipeCopyApiTests.cs`, `RecipeCopyDraftTests.cs`, `RecipeCopyMarkupTests.cs`, `SharePageCopyTests.cs`, `RecipeOriginMigrationTests.cs`, `LeaveTests.cs`
