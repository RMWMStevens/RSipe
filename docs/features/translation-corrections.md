# Translation corrections

A member who reads a machine translation can correct it. The correction shows to everyone at once, with the member's name in the app; the machine's text is kept and can be put back. How the machine translation itself works is in [Translations](translations.md).

## The page

- `/recipes/{id}/translation/{nl|en}` opens from the "Improve" link on the recipe page's notice line (a reader in the other language), and from the author's or admin's "Translation" action, which shows when the recipe has a translation in the language it is not written in. On a phone it is a More menu row; a wide screen shows it as a [direct action button](recipe-page.md#direct-actions-on-a-wide-screen). Cooking mode has no Improve: a cook would lose their place. Nothing alerts the author.
- The page holds one field per original text, the original above it in its own language (`lang`, tied to the field with `aria-describedby`), and one Save. The same original text in more than one place of an owner (a heading over three ingredient lines) is one field, and Save changes all its places. The recipe, each author's variation and each contributed variation are owners of their own, keyed `recipe`, `v:{n}` and `c:{id}`; the page for a language holds the owners whose texts are translated into it.
- Under a corrected field stand "Improved by {name}" and "Use the machine's text", which puts the kept machine text in the field. Saving the machine's own text removes the correction and the credit. Any member can change any text again; the last one gets the credit.
- The page wraps in `OfflineGate` ("This needs a connection.") and its top row has `no-pull-refresh`, as the other pages with typed text. The action is off while offline.

## The API

- `GET` and `PUT /api/v1/recipes/{id}/translation/{language}` (`RecipePaths.Translation`), both for any member on a published recipe; a draft or a recipe with no translation into that language answers 404.
- GET answers a `TranslationCorrectionPage`: the source and target language, and per owner its fields, each with the original's fingerprint (`Hash`), a key, the original, the translation that shows, for a corrected one the machine's text and the corrector's name (null for a member who left), and whether it takes line breaks (`LineBreaks`, a textarea instead of an input).
- PUT takes only the changed texts, each with the fingerprint, the translation the member saw (`Seen`) and the new text. When an original or a shown translation changed since the page loaded, or a variation is gone, it answers 409 and changes nothing; the page offers "Load the newest version". It keeps what was typed for a text whose original is the same, and the other fields take the newest translation. Rule breaks answer 400 with the rule at its field (`{owner}:{hash}`), and a body without its lists answers 400.
- A save runs in a transaction, which takes SQLite's write lock at once: two saves can't both pass the 409 check, and a reader never gets the new content stamp with the old texts.
- A correction follows the rules of typed text (`CorrectionTexts` in `RSipe.Lib/Translation`): not empty, no link, email address or phone number, no invisible characters, nothing blank at an end, line breaks only in the description and steps. A text that stands in more than one place keeps the rules of every place. The limit is twice the field's own (`RecipeRules` constant × 2: name 240, description and step 4000, section 120, note 400, variation name 120), because a translation can be longer than its original.
- A member can save 100 times in 24 hours (`DailyLimits.TranslationCorrections`); above it 429 with Retry-After. A refused save and one that changes nothing don't count. The log holds the recipe id and the number of texts, never a text or a name.

## A save, a conflict and the sweep

```mermaid
sequenceDiagram
    participant Page as Correction page
    participant API
    participant DB as SQLite
    participant Sweep
    Sweep->>DB: read the rows (before the provider calls)
    Page->>API: PUT the changed texts, with what the member saw
    API->>DB: transaction: check, write, raise ContentStamp
    API-->>Page: 200 with the fresh page
    Sweep->>DB: transaction: read the rows again, write around the correction
    Page->>API: PUT with a text that changed since it loaded
    API-->>Page: 409, nothing changed
```

## What happens to a correction

- `TextTranslation.Text` stays the text to show, so the list, the search and the shared page need no other query. `MachineText` holds the machine's text (set only while corrected), `CorrectedById` and `CorrectedAt` the credit. `CorrectedById` has no foreign key, so a member who left keeps the credit and shows as "former member"; the delete-account page says that improved translations stay.
- The sweep never overwrites a correction. A text that moves to another position reuses the stored row with its correction and credit, and a new line under the same heading takes it over. The sweep applies its writes after the provider calls, against a fresh read of the rows in one transaction, so a correction saved while the provider works wins (`TranslationOrchestrator.RunAsync`).
- When the author changes the original text or the recipe's language, the correction goes and the machine translates again.
- A save raises the recipe's `ContentStamp`, not its `Version`, so offline copies refresh and nobody's edit gets a conflict. The copy's format (`RecipeCopyStore.Format`) covers the credit, so a copy without it is fetched again.
- The recipe read carries the credit: `RecipeTranslated.DutchImprovedBy` / `EnglishImprovedBy` hold the names of everyone with a correction in that language, newest first, null for a member who left. The notice line says "Machine translated, improved by Sam" (at most two names, then "and {n} others"), in the app and in print. The shared page says "Machine translated, improved by a member" and holds no name.
- A corrected name shows on the cards and is found by search (`TextNormalized`); the machine's old name is not.

## Files

- `src/RSipe.Lib/Translation/CorrectionTexts.cs` (kinds, limits, rules, grouping), `src/RSipe.Lib/Translation/TranslationCorrection.cs` (the page and save types), `src/RSipe.Lib/Recipes/RecipeTranslated.cs` (the credit lists), `src/RSipe.Lib/Recipes/RecipePaths.cs`
- `src/RSipe.App/Translations/CorrectionOrchestrator.cs`, `src/RSipe.App/Translations/CorrectionResult.cs`, `src/RSipe.App/Translations/StoredTranslations.cs` (the credit), `src/RSipe.App/Translations/TranslationOrchestrator.cs` (the sweep), `src/RSipe.App/Recipes/RecipeEndpoints.cs`, `src/RSipe.App/Sharing/SharePageRenderer.cs`, `src/RSipe.App/Sharing/SharePageText.cs`
- `src/RSipe.Client/Pages/TranslationPage.razor`, `src/RSipe.Client/Components/TranslationNotice.razor`, `src/RSipe.Client/Components/RecipeMoreMenu.razor`, `src/RSipe.Client/Components/RecipeTopRow.razor`, `src/RSipe.Client/Services/CorrectionDraft.cs`, `src/RSipe.Client/Components/RecipeText.cs` (the credit line, the author's row), `src/RSipe.Client/Services/RecipeApi.cs`, `src/RSipe.Client/Services/RecipeCopyStore.cs`
- `tests/RSipe.Lib.Tests/Translation/CorrectionTextsTests.cs`, `tests/RSipe.App.Tests/TranslationCorrectionTests.cs`, `tests/RSipe.App.Tests/TranslationCorrectionMigrationTests.cs`
