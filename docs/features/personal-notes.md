# Personal notes

A member keeps one note on a published recipe, such as "half the sambal for the kids". They pick who reads it: only themselves, or the people in their [groups](groups.md). Why it works this way: [Personal notes decisions](../decisions/20261222-personal-notes.md).

## What the member sees

- **First note:** on a phone, "+" → "Add a note" ([the plus menu](recipe-page.md#the-plus-menu)); on a wide screen, the direct "Add a note" action beside the photo or under the description. The row shows while the member has no note on the recipe. It works on every published recipe, their own too. A draft has none.
- **The form** opens under the description, with the focus in the field. "Who sees this?" offers "Only me" (picked for a new note) and "My groups". A member without a group gets no choice. A line says who reads the note.
- **The note** shows as a card under the description: "Your note", its text with its line breaks, and who reads it. The pencil changes it on a phone; a wide screen writes out "Edit". "Delete" in the form asks first, with the focus on "Keep it". After a save or a delete a hidden status region says "Note saved." or "Note deleted.".
- **Notes of others** follow, headed "Note from {name}", by name, without a pencil.
- **Cooking mode** shows all notes above the ingredients, without buttons.
- **Paper** prints all notes. The member's own is headed "Note", because the page is often handed on. No buttons, form or line about who reads it.
- **Without a connection** the notes show from the [device's copy](offline-recipes.md). "Add a note", the pencil, Save and Delete are off, with "This needs a connection."

## Rules

- At most 2,000 characters (`PersonalNoteRules.TextMax`). Invisible characters are removed, and the text is trimmed. An empty note is refused: delete it instead.
- A note for the groups holds no link, email address or phone number, as [a recipe does not](recipe-api.md#links-contact-details-and-invisible-characters). A private note may.
- A note belongs to the recipe with all its [variations](variations.md). It is not [translated](translations.md), [shared by link](share-links.md) or copied by [Make my own version](copy-a-recipe.md).
- Only the writer changes or deletes it. With two devices the last save wins.
- It is deleted with the recipe and when the writer [leaves](accounts.md#leaving). Nothing about it is logged.
- Who reads a note for the groups: an accepted member of a group the writer is an accepted member of, checked on every call. Leaving the group hides it.

## Data and calls

```mermaid
erDiagram
    Users ||--o{ RecipeNotes : writes
    Recipes ||--o{ RecipeNotes : has
    RecipeNotes {
        int Id
        int RecipeId "unique with UserId"
        int UserId
        string Text
        bool ForGroups
        datetime UpdatedAt
    }
```

| Call | What it does |
|---|---|
| `PUT /api/v1/recipes/{id}/note` | Adds or replaces the caller's note: `{ "text", "forGroups" }`. 200 with the notes the caller reads, 400 with the broken rule, 404 for a draft or a recipe the caller does not see |
| `DELETE /api/v1/recipes/{id}/note` | Deletes the caller's note, also when there is none. 200 with the notes the caller reads |

`GET /api/v1/recipes/{id}` has `notes`: the caller's own first (its `by` is empty), then the others by name.

## How the device keeps up

A note changes neither the recipe's version nor its content stamp. So the list sends `notesStamp` per recipe: the sum of the times of the last save of the notes the caller reads, 0 for none. The [sync](offline-recipes.md#the-sync) fetches a recipe again when its copy's stamp differs. One query serves the whole list.

```mermaid
sequenceDiagram
    participant Bas as Bas (same group)
    participant API
    participant Mia as Mia's app
    Bas->>API: PUT recipes/7/note (for the groups)
    Mia->>API: the list
    API-->>Mia: recipe 7, notesStamp changed
    Mia->>API: GET recipes/7
    API-->>Mia: the recipe with Bas's note, kept on the device
```

An open recipe page or cooking mode takes the notes of the server's answer, also when it keeps the recipe on screen, so the servings and the place stay. A sign-in of another member on the device clears the copies first: they hold private notes.

## Tests

`PersonalNoteApiTests` (rights, rules, the stamp, logs), `RecipeNoteMigrationTests`, `PersonalNoteMarkupTests`, `RecipeCopyPlanTests`, `RecipeCopyStoreTests`, `RecipeCopiesTests` and `LeaveTests`.

## Files

- `src/RSipe.Lib/Recipes/PersonalNote.cs`, `PersonalNoteSave.cs`, `PersonalNoteRules.cs`
- `src/RSipe.DAL/Entities/RecipeNote.cs`
- `src/RSipe.App/Recipes/PersonalNoteOrchestrator.cs`, `RecipeEndpoints.cs`, `src/RSipe.App/Groups/GroupmateIds.cs`
- `src/RSipe.Client/Components/RecipeNoteSection.razor`, `NoteCard.razor`, `NoteList.razor`, `RecipeAddMenu.razor`, `RecipeActionRowFactory.cs`, `RecipeActionColumn.razor`
- `src/RSipe.Client/Resources/NoteStrings.resx` and `NoteStrings.nl.resx`
