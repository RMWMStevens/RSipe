# Translations

A recipe written in Dutch can be read in English, and the other way round. A machine translates the text members write in or for a recipe into the other language in the background. A reader whose app language differs from the recipe's language sees the translation at once, with the note "Machine translated · Show original". A reader in the recipe's own language sees the original, with no note, unless a contributed variation is in the other language: its translation then shows, with the note.

Only Dutch and English are covered. The app's own texts, the ingredient catalogue (it has both names), and the names of sources and brands are not translated. The direction of a translation is the recipe's [language](recipe-data.md#recipe-language), which its author sets: a recipe with no language (one saved before the field existed) is not translated until its next save.

## What the reader sees

- **Recipe page:** the name, description, section headings, line notes, steps, the author's variations and the contributed variations come in the reader's language. The note sits under the description, with a button "Show original" that switches the page to the original and back ("Show translation"). The choice is kept per recipe for the app session (`TranslationChoice`) and ends with it. Print uses what the page shows; the button is not printed ([Printing](printing.md)).
- **Cooking mode and shopping list:** both follow the choice made for the recipe. Cooking mode has the same note and button on the ingredients screen, under the ingredients. The shopping page uses the recipe's name in the same language.
- **The `lang` attribute (WCAG 3.1.2, [record 5](../decisions/20261214-translations.md#5-where-is-recipe-text-marked-with-its-language)):** recipe text in another language than the page's carries `lang`, once per recipe or name: the name, description, section headings, line notes and steps of the recipe page (and print), cooking mode and the share page; the names on cards and in the variation picker. A translated copy, a text that matches the page's language and a recipe with no language have none (`RecipeText.LangFor`, `LangOf`, `NameLang`, `VariationLang`, `ContributedNameLang`; `SharePageRenderer.LangAttribute`). The own steps of a picked contributed variation, their label and its name in the cooking header have that variation's language. Ingredient names and the app's own words follow the page; the amounts and a swapped word inside a step sit within the step's `lang`. A translated copy can still hold an original text with no translation yet (below): the page's language applies to it until the next translation try.
- **Recipe list:** a card shows the recipe's name in the reader's language when a translation exists. The search also matches that name (see [Search and filters](search.md)).
- **A text that changed after the translation:** until the sweep has translated the new text, the reader sees the original text, and the other texts stay translated.
- **Contributed variations:** a variation keeps its own language. A Dutch variation of an English recipe reads Dutch to a Dutch reader and is translated for an English reader. The editor of a contributed variation shows the original texts, because the fit check works on them (see [Contributed variations](contributed-variations.md)).
- **Share page:** `/r/{code}` shows the translation when the browser's language (the `Accept-Language` header) is the other language. A line under the description says "Machine translated" with a link "Show original" (`?original=1`). The original view says "Original text" with a link "Show translation". The page has no script. See [Share links](share-links.md).
- **Member-added ingredient names:** an ingredient that a member added with one name gets the other language's name too. It is a name in the catalogue, so it shows in the ingredient list and the shopping list of a reader in that language, and nothing marks it: the note on the page covers it.

## How it works

```mermaid
sequenceDiagram
    participant Member
    participant API as RecipeOrchestrator
    participant Sweep as TranslationSweepService
    participant Orch as TranslationOrchestrator
    participant Mistral as Mistral (EU)
    participant DB as Database

    Member->>API: Publish or save a published recipe
    API->>DB: Save, version goes up
    API-->>Sweep: Wake
    Sweep->>Sweep: Wait 30 s (a run of saves is one sweep)
    Sweep->>Orch: Sweep
    Orch->>DB: Recipes with a language and TranslatedVersion != Version
    loop each recipe, longest untried first
        Orch->>Orch: Hash each text, keep the translations that still match
        Orch->>Mistral: One call: the language, the changed texts, the glossary, the ingredient names
        Mistral-->>Orch: Translated texts, names, token counts
        Orch->>Orch: Check each text against its source
        alt one or more texts flagged
            Orch->>Mistral: One fix call: the flagged texts, the first answer, the flagged words
            Mistral-->>Orch: The flagged texts re-translated
            Orch->>Orch: Store per text the version with fewer flags
        end
        Orch->>DB: Store the rows, set TranslatedVersion
    end
    Member->>API: A reader opens the recipe
    API->>DB: Read the rows
    API-->>Member: RecipeDetails with Translated.Dutch / English
```

- **One sweep does all the work.** `TranslationSweepService` runs the first sweep a minute after the start and then every 10 minutes. A publish, a save and a saved contributed variation wake it, and it waits 30 seconds first.
- **What is waiting:** a published recipe with a language whose `TranslatedVersion` is not its `Version`, and a contributed variation whose `TranslatedFor` is not its `UpdatedAt` (its language is its own, else its recipe's). A draft is never translated. One that failed waits an hour for its next try (`TranslationTriedAt`), and a save clears the wait, so a recipe that always fails cannot use the daily cap.
- **One call per recipe or variation, plus one fix call when the check flags texts (below).** The call holds only the texts without a stored translation of their original. Every text has a key (`name`, `description`, `step:2`, `line:1:note`, `line:1:section`, and `v:0:step:1` and so on for the author's variations) and a fingerprint (the first 8 bytes of the SHA-256 of the original text, 16 hex characters). A stored row (`TextTranslations`) keeps the key, the fingerprint and the translation. After an edit only the texts with another fingerprint go to the provider, and a text that moved to another position keeps its translation. A text that was removed loses its row.
- **A change of the recipe's language** deletes the recipe's stored translations at once (a contributed variation's too, when its own language changes), because they were made the other way round. The next sweep translates every text again.
- **What the call carries:** the language of the texts, the glossary of the recipe's catalogue ingredient names in both languages (up to 100), so "kippendij" stays "chicken thigh", and the names of ingredients that have one name only, that nobody has verified and that the sweep has not named before. The sweep fills only an empty language slot, sets `MachineNameLanguage` to the language of the slot it filled, and leaves out a name that another ingredient already has.
- **Line breaks:** only a description and a step keep a line break from the answer, as in the editor. In every other text and in an ingredient name, a line break becomes a space.
- **The reader's copy:** `RecipeDetails.Translated` holds a full copy of the recipe in Dutch and in English. A copy exists for a language only when something in it is translated: the recipe itself, when it is in the other language, or a contributed variation that is. In a copy, each text with a stored translation whose fingerprint matches the current original is swapped. The client picks `recipe.In(language)`. The API sends both languages whatever the reader's language is, so a language switch or an offline copy needs no new fetch.
- **The list:** `RecipeSummary` carries the language and the translated name (when its fingerprint matches). The list text kept on the device (`RecipeListText`) has version `v6`, with these two fields. A device with an older version rebuilds its list at the next load.
- **Search:** a recipe matches when the search text is in its name, or in the normalized translated name. A rename deletes the stored name translation at once, so the old translated name stops matching.

### The check and the fix call

- **The check** (`TranslationCheck`, `WordLists` in `src/RSipe.App/Translations/`): every translated text is checked against its source — letters outside the Latin script, the numbers as a multiset, unit words with their number (el = tbsp, tl = tsp, kopje = cup, and back; g, ml, kg, inch and quart stay), and words not in the target language's list (Dutch: OpenTaal; English: SCOWL size 70, British and American). A word of the glossary or names and a short allow list of loanwords pass; a word of the source text does not ([records 9 to 12](../decisions/20261214-translations.md#9-what-does-a-translation-do-with-a-unit-word-in-a-step)).
- **The fix call:** a flagged text gets one more call, with only the flagged texts, the first answer and the flagged words; per text the version with fewer flags is stored (a tie keeps the first). It takes one unit of the daily cap; at the cap or on a failure the first answer is kept. A text still flagged shows as today, with no new call until it changes. The log counts flagged, fixed and still flagged, by kind, never a word or a text.
- **The lists** are embedded in `RSipe.App` (server only, not in the client download) and load on the first check, not at the start. Licenses: OpenTaal BSD-3-Clause or CC BY 3.0 (the license file ships next to the list); SCOWL's permissive notice (Kevin Atkinson) ships in each English file's header.

### Failures and cost

- **A failure leaves the original showing.** The sweep logs the cause (`Unauthorized`, `CreditUsedUp`, `RateLimited`, `BadAnswer`, `Unavailable`) as a warning, with no recipe text. A bad answer (not the JSON asked for) skips that recipe and goes on. A text the answer leaves out counts as a failed try: the others are stored, and the next try asks for the missing text only. When the author saves another language while the provider works, the answer is dropped, because it went the wrong way round. The other failures stop the sweep, and the next one tries again.
- **Daily cap:** `Translation:DailyCap` calls per UTC day (200 by default). The count is kept in memory, so a restart starts it again. The Pro plan's API allowance is the other limit: when it is used up, Mistral answers 402 (`CreditUsedUp`; pay as you go is off) and the sweep waits for its next try.
- **Logs:** each call logs the number of texts and names, and the input and output token counts. A recipe's text is never logged.
- **No key, no translation:** without `Mistral__ApiKey` the app runs, the sweep logs one warning at the start and ends, and readers see the originals.

### The provider

`src/RSipe.Providers.Mistral/` is the app's one project for Mistral (the project of an outside system, as [architecture](../architecture.md) says); `MistralTranslator` implements `ITranslator` (`RSipe.Lib`); `MistralRecipeReader` reads photos and pasted text for the [photo import](photo-import.md), and both send through `MistralChat`. The translator posts one JSON request to `https://api.eu.mistral.ai/v1/chat/completions` with the model `mistral-5-flash` (Mistral 5 Flash, a public preview model), `response_format` `json_object` and a bearer key. It sends no `temperature`, because Flash answers HTTP 400 to 0, and no `reasoning_effort` unless `TranslationReasoningEffort` has one. Flash answers `content` as a list of chunks (a `thinking` chunk, then a `text` chunk); the parser joins the `text` chunks, skips the `thinking` ones (never kept or logged) and also takes a plain string. The request holds the language of the texts, the texts, the glossary and the names. The answer must be JSON with the texts and the names. Keys the call did not ask for, blank texts and texts over 4000 characters are dropped, and control characters except a line break are removed. HTTP 401 and 403 give `Unauthorized`, 402 `CreditUsedUp`, 429 `RateLimited`, and other errors, a timeout (90 s) or a network error `Unavailable`. The key is never logged.

Settings, under `Mistral` (the provider) and `Translation` (the sweep):

| Setting | Default | Meaning |
|---|---|---|
| `Mistral:ApiKey` | none | Turns translation and AI import on. Set it as `Mistral__ApiKey` in `/etc/rsipe-com/app.env` |
| `Mistral:Endpoint` | `https://api.eu.mistral.ai` | The EU endpoint |
| `Mistral:Model` | `mistral-5-flash` | The model |
| `Mistral:TranslationReasoningEffort` | none | Sent as `reasoning_effort` with a translation call, as written (the Flash test ran `low` and `high`); blank sends none |
| `Mistral:TimeoutSeconds` | 90 | One translation call |
| `Mistral:ImportReasoningEffort`, `Mistral:ImportTimeoutSeconds` | `low`, 25 | The import's effort, and the text import's time-out (photos: `Mistral:ImportPhotoTimeoutSeconds`, 120) ([Photo import](photo-import.md#settings)) |
| `Translation:DailyCap` | 200 | Calls per UTC day |
| `Translation:SweepMinutes` | 10 | The time between sweeps |
| `Translation:WakeDelaySeconds` | 30 | The wait after a publish or a save |

To turn it on, once, after the deploy:

1. In admin.mistral.ai, on the Pro plan, make an API key named `rsipe-server` (Admin Panel › API › API Keys). Leave pay as you go off: the key then uses the Pro plan's API allowance, and Mistral answers 402 when it is used up.
2. On the server, add the line `Mistral__ApiKey=<the key>` to `/etc/rsipe-com/app.env` (root only), then run `sudo systemctl restart rsipe-com`.
3. The first sweep runs a minute after the restart and translates every published recipe from before that has a language (up to `Translation:DailyCap` calls), so this first run uses the allowance for all of them. Look in `journalctl -u rsipe-com` for the lines "Translated recipe …" (they show the token counts) and open one recipe in the other language. A line "Translation of recipe … failed: Unavailable" can mean the model `mistral-5-flash` is not on `api.eu.mistral.ai`, or a timeout or network error: check the model and the endpoint first.

Mistral 5 Flash is a public preview model. Under Mistral's Commercial Terms (section 4.3, effective 2026-09-25) the training opt-out and zero data retention do not apply to preview models, so recipe text may be used for training while Flash is in preview; Roel accepted this for now, because only he and his partner use the app ([record 7 of Recipe translations](../decisions/20261214-translations.md#7-may-flash-see-real-recipes-while-it-is-a-preview-model)). Check before real users join whether Flash has left preview. Mistral retires a preview model with one month's notice; `Mistral:Model` changes the model without code.

Mistral's list prices for Mistral 5 Flash are $0.21 per 1M input tokens and $0.60 per 1M output tokens, and regional inference (`api.eu.mistral.ai`) costs 1.1 times the list price (docs.mistral.ai/inference/pricing and docs.mistral.ai/inference/regional-inference, read 20 Dec 2026). In the Flash test of 20 Dec 2026 (10 recipes, default effort) a recipe cost about $0.0015 at list price and took 13 s on average, 31 s at most. A fix call for a flagged recipe cost about $0.0006 to $0.0018 and 6 to 15 s in the kit's test of 21 Dec 2026. The logged token counts show the real cost; the Pro plan's API allowance is not published.

## Data

```mermaid
erDiagram
    Recipe ||--o{ TextTranslation : has
    Contribution ||--o{ TextTranslation : has
    Recipe {
        string Language
        int TranslatedVersion
        datetime TranslationTriedAt
    }
    Contribution {
        string Language
        datetime TranslatedFor
        datetime TranslationTriedAt
    }
    TextTranslation {
        int RecipeId
        int ContributionId
        string Key
        string SourceHash
        string Text
        string TextNormalized
    }
```

- `TextTranslations` has two unique indexes: `(RecipeId, Key)` for a recipe's rows (`ContributionId` empty) and `(ContributionId, Key)` for a contributed variation's rows, and a plain index on `RecipeId` for reads of all of a recipe's rows and for the cascade. Both owners cascade on delete. `TextNormalized` is filled for a recipe's name only.
- `Ingredients.MachineNameLanguage` (`nl` or `en`) names the slot that a machine filled. A person's name is never replaced. When a save moves a misfiled name to the other slot ([Recipe language](recipe-data.md#recipe-language)), the machine name in that slot is replaced, and the next sweep makes it again.
- The migration `AddRecipeTranslations` only adds: new nullable columns and the new table. See [Migrations](../migrations.md).

## Not here yet

- Corrections: a member who improves a translated text. They come in a later feature.

## Decisions

The choices behind this page are in [Recipe translations](../decisions/20261214-translations.md). The recipe's language is record 13 of [Recipes and ingredients](../decisions/20261207-recipes.md#13-who-sets-the-language-of-a-recipe).

## Files

- `src/RSipe.Lib/Translation/ITranslator.cs`, `src/RSipe.Lib/Translation/TextLanguage.cs`, `src/RSipe.Lib/Translation/TranslationException.cs`, `src/RSipe.Lib/Translation/TextHash.cs`
- `src/RSipe.Lib/Translation/RecipeTexts.cs`, `src/RSipe.Lib/Translation/RecipeTranslator.cs`, `src/RSipe.Lib/Recipes/RecipeTranslated.cs`
- `src/RSipe.Lib/Recipes/RecipeDetails.cs`, `src/RSipe.Lib/Recipes/RecipeSummary.cs`, `src/RSipe.Lib/Recipes/RecipeListText.cs`
- `src/RSipe.Providers.Mistral/MistralTranslator.cs`, `src/RSipe.Providers.Mistral/MistralChat.cs`, `src/RSipe.Providers.Mistral/MistralOptions.cs`, `src/RSipe.Providers.Mistral/ServiceCollectionExtensions.cs`
- `src/RSipe.App/Translations/TranslationOrchestrator.cs`, `src/RSipe.App/Translations/TranslationSweepService.cs`, `src/RSipe.App/Translations/TranslationWake.cs`, `src/RSipe.App/Translations/TranslationBudget.cs`, `src/RSipe.App/Translations/TranslationOptions.cs`, `src/RSipe.App/Translations/TranslationSetup.cs`, `src/RSipe.App/Translations/StoredTranslations.cs`, `src/RSipe.App/Translations/TranslationCheck.cs`, `src/RSipe.App/Translations/WordLists.cs`, `src/RSipe.App/Translations/WordLists/` (the embedded lists and their licenses)
- `src/RSipe.App/Recipes/RecipeOrchestrator.cs` (with `RecipeOrchestrator.List.cs`, `.Lines.cs` and `.Save.cs`), `src/RSipe.App/Recipes/RecipeMapping.cs`, `src/RSipe.App/Recipes/ContributionOrchestrator.cs`, `src/RSipe.App/Sharing/ShareOrchestrator.cs`, `src/RSipe.App/Sharing/SharePageRenderer.cs`
- `src/RSipe.DAL/Entities/TextTranslation.cs`, `src/RSipe.DAL/Migrations/20261214112927_AddRecipeTranslations.cs`
- `src/RSipe.Client/Services/TranslationChoice.cs`, `src/RSipe.Client/Components/TranslationNotice.razor`
- `src/RSipe.Client/Pages/RecipePage.razor`, `src/RSipe.Client/Pages/RecipePage.Variations.cs` (`TranslationChanged`), `src/RSipe.Client/Pages/CookingPage.razor`, `src/RSipe.Client/Pages/CookingPage.Loading.cs` (`TranslationChanged`), `src/RSipe.Client/Pages/ShoppingPage.razor`, `src/RSipe.Client/Pages/ContributedVariationPage.razor`, `src/RSipe.Client/Components/RecipeCardList.razor`, `src/RSipe.Client/Pages/RecipeList.razor`, `RecipeText.cs`, `StepList.razor`, `StepText.razor`, `IngredientLineText.razor`, `VariationPicker.razor`, `CookingIngredients.razor` and `CookingOverview.razor` in `src/RSipe.Client/Components/` (`lang`), `src/RSipe.App/Sharing/SharePageRenderer.cs`
- `tests/RSipe.Lib.Tests/Translation/RecipeTranslatorTests.cs`, `tests/RSipe.App.Tests/TranslationTests.cs`, `tests/RSipe.App.Tests/TranslationCheckTests.cs`, `tests/RSipe.App.Tests/TranslationFixTests.cs`, `tests/RSipe.App.Tests/Translations/` (the kit's recorded replies), `tests/RSipe.App.Tests/MistralTranslatorTests.cs`, `tests/RSipe.App.Tests/RecipeTextLangTests.cs`, `SharePageLabelsAndLanguageTests.cs` (`lang`)
