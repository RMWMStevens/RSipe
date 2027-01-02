# Translations

A recipe written in Dutch can be read in English, and the other way round. A machine translates the text members write in or for a recipe into the other language in the background. A reader whose app language differs from the recipe's language sees the translation at once, with the note "Machine translated · Show original". A reader in the recipe's own language sees the original, with no note, unless a contributed variation is in the other language: its translation then shows, with the note.

Only Dutch and English are covered. The app's own texts, the ingredient catalogue (it has both names), and the names of sources and brands are not translated. The direction of a translation is the recipe's [language](recipe-data.md#recipe-language), which its author sets: a recipe with no language (one saved before the field existed) is not translated until its next save.

The Mistral provider, its settings, turning it on and the stored data are in [Translations details](translations-details.md).

## What the reader sees

```mermaid
flowchart LR
    Recipe["Recipe in English"] --> Reader{"Reader's app language"}
    Reader -->|English| Original["The original, no note"]
    Reader -->|Dutch| Translated["The translation + 'Machine translated · Show original'"]
    Translated -->|Show original| Original2["The original + 'Show translation'"]
```

- **Recipe page:** the name, description, section headings, line notes, steps, the author's variations and the contributed variations come in the reader's language. The note sits under the description, with a button "Show original" that switches the page to the original and back ("Show translation"), and a link "Improve" that opens [the correction page](translation-corrections.md). While a member corrected a text, the line names them: "Machine translated, improved by Sam" (at most two names, then "and {n} others"). The choice is kept per recipe for the app session (`TranslationChoice`) and ends with it. Print uses what the page shows; the buttons are not printed ([Printing](printing.md)).
- <a id="ingredient-lines"></a>**Ingredient names, units and numbers** of a recipe's lines and steps follow the text beside them (`LineLanguages`, records [21](../decisions/20261214-translations.md#21-do-the-units-go-back-to-the-original-language-too) to [23](../decisions/20261214-translations.md#23-which-other-lines-that-name-an-ingredient-go-back)): on the recipe page and in print, in cooking mode, on the shared page and on the page of an older version. A translated copy is in the app's language. The original ("Show original", or a recipe not translated) is in the recipe's language, and a line or step of a contributed variation in the variation's own, else the recipe's; with no language, the app's. A line a catalogue swap made counts as the recipe's. The "instead of" marks, a swap's "Original:" line and the line under the variation picker name ingredients the same way. The app's own lines (food rule warnings, "Not counted", "Not known yet", swap tips, offers) and the shopping list, week plan and search stay in the app's language. The app loads one resource file, so the unit words of both languages are also in `RecipeWords`.
- **Cooking mode, shopping list and week plan:** all follow the choice made for the recipe. Cooking mode has the same note and button on the ingredients screen, under the ingredients. The shopping and week pages use the recipe's name in the same language.
- **The `lang` attribute (WCAG 3.1.2, [record 5](../decisions/20261214-translations.md#5-where-is-recipe-text-marked-with-its-language)):** recipe text in another language than the page's carries `lang`, once per recipe or name: the name, description, section headings, line notes and steps of the recipe page (and print), cooking mode and the share page; the names on cards, in the variation picker, on the week and shopping pages, in the messages of those pages and the recipe page, in the delete dialog, and on the contributed variation page, with its base steps. A translated copy, a text that matches the page's language and a recipe with no language have none (`RecipeText.LangFor`, `LangOf`, `NameLang`, `VariationLang`, `VariationNameLang`, `ContributedNameLang`; `SharePageRenderer.LangAttribute`; `NameInSentence` for a name inside an app sentence). The own steps of a picked contributed variation, their label and its name in the cooking header have that variation's language. Ingredient names and amounts in another language than the page's carry it too, also inside an app sentence ([above](#ingredient-lines)); the app's own words follow the page. Inside a step with a `lang`, a swapped word and the amounts keep it, and the hidden words take the app's ([record 15](../decisions/20261214-translations.md#15-do-the-amounts-and-the-apps-own-words-in-a-recipe-in-the-other-language-get-the-apps-language)). Swap tips, the Dutch and English fields of swaps and ingredients, and the invite's language choices have a fixed `lang`. Where the app knows no language for a name, it has none: the timers bar, "Your variations", a photo import card and a scanned product's recipes. A translated copy can still hold an original text with no translation yet (below): the page's language applies to it until the next translation try.
- **Recipe list:** a card shows the recipe's name in the reader's language when a translation exists. The search also matches that name (see [how a search is matched](search-api.md#how-a-search-is-matched)).
- **A text that changed after the translation:** until the sweep has translated the new text, the reader sees the original text, and the other texts stay translated.
- **Contributed variations:** a variation keeps its own language. A Dutch variation of an English recipe reads Dutch to a Dutch reader and is translated for an English reader. The editor of a contributed variation shows the original texts, because the fit check works on them (see [Contributed variations](contributed-variations.md)).
- **Share page:** `/r/{code}` shows the translation when the browser's language (the `Accept-Language` header) is the other language. A line under the description says "Machine translated" with a link "Show original" (`?original=1`), and "Machine translated, improved by a member" while a member corrected a text, without their name. The original view says "Original text" with a link "Show translation". The page has no script. See [Share links](share-links.md).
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
        Orch->>Mistral: One call: the language, the changed texts, the glossary
        Mistral-->>Orch: Translated texts, token counts
        Orch->>Orch: Check each text against its source
        alt one or more texts flagged
            Orch->>Mistral: One fix call: the flagged texts, the first answer, the flagged words
            Mistral-->>Orch: The flagged texts re-translated
            Orch->>Orch: Store per text the version with fewer flags
        end
        opt ingredients to name
            Orch->>Mistral: One call: the ingredient names only
            Mistral-->>Orch: Names in the other language
        end
        Orch->>DB: Store the rows, set TranslatedVersion
    end
    Member->>API: A reader opens the recipe
    API->>DB: Read the rows
    API-->>Member: RecipeDetails with Translated.Dutch / English
```

- **One sweep does all the work.** `TranslationSweepService` runs the first sweep a minute after the start and then every 10 minutes. A publish, a save and a saved contributed variation wake it, and it waits 30 seconds first. The sweep also translates recipes that were published before the feature and have a language, and tries again after a failure.
- **What is waiting:** a published recipe with a language whose `TranslatedVersion` is not its `Version`, and a contributed variation whose `TranslatedFor` is not its `UpdatedAt` (its language is its own, else its recipe's). A draft is never translated. One that failed waits an hour for its next try (`TranslationTriedAt`), and a save clears the wait, so a recipe that always fails cannot use the daily cap.
- **One call per recipe or variation, plus one fix call when the check flags texts (below) and one for ingredient names.** The text call holds only the texts without a stored translation of their original, at most 30,000 characters (`CharactersPerCall`); the rest goes in a later sweep. Every text has a key (`name`, `description`, `step:2`, `line:1:note`, `line:1:section`, and `v:0:step:1` and so on for the author's variations) and a fingerprint (the first 8 bytes of the SHA-256 of the original text, 16 hex characters). A stored row (`TextTranslations`) keeps the key, the fingerprint and the translation. After an edit only the texts with another fingerprint go to the provider, and a text that moved to another position keeps its translation. A text that was removed loses its row.
- **A change of the recipe's language** deletes the recipe's stored translations at once (a contributed variation's too, when its own language changes, or when it has none and takes the recipe's), because they were made the other way round. The next sweep translates every text again.
- **What the calls carry:** the text call has the language of the texts and the glossary of the recipe's catalogue ingredient names in both languages (up to 100), so "kippendij" stays "chicken thigh". The names of ingredients that have one name only, that nobody has verified and that the sweep has not named before go in a call of their own, with no recipe text that could steer them. The sweep fills only an empty language slot, sets `MachineNameLanguage` to the language of the slot it filled, and leaves out a name that another ingredient already has.
- **Contact details:** a translated text or name with a link, email address or phone number is not stored: the original is.
- **Line breaks:** only a description and a step keep a line break from the answer, as in the editor. In every other text and in an ingredient name, a line break becomes a space.
- **The reader's copy:** `RecipeDetails.Translated` holds a full copy of the recipe in Dutch and in English. A copy exists for a language only when something in it is translated: the recipe itself, when it is in the other language, or a contributed variation that is. In a copy, each text with a stored translation whose fingerprint matches the current original is swapped. The client picks `recipe.In(language)`. The API sends both languages whatever the reader's language is, so a language switch or an offline copy needs no new fetch.
- **The list:** `RecipeSummary` carries the language and the translated name (when its fingerprint matches). The list text kept on the device (`RecipeListText`) has these two fields. A device with an older version rebuilds its list at the next load.
- **Search:** a recipe matches when the search text is in its name, or in the normalized translated name. A rename deletes the stored name translation at once, so the old translated name stops matching.

### The check and the fix call

- **The check** (`TranslationCheck`, `WordLists` in `src/RSipe.App/Translations/`): every translated text is checked against its source: letters outside the Latin script, the numbers as a multiset (a comma or point before three digits splits thousands: 1,000 is 1000), unit words with their number (el = tbsp, tl = tsp, kopje = cup, and back; g, ml, kg, inch and quart stay; [pounds and ounces](translations-details.md#pounds-and-ounces) have their own rule), and words not in the target language's list (Dutch: OpenTaal; English: SCOWL size 70, British and American). The glossary's English words and a short allow list of loanwords pass, and for a Dutch target also the glossary's Dutch words and the names; a word of the source text does not ([records 9 to 12](../decisions/20261214-translations.md#9-what-does-a-translation-do-with-a-unit-word-in-a-step)).
- **The fix call:** a flagged text gets one more call, with only the flagged texts, the first answer and the flagged words; per text the version with fewer flags is stored (a tie keeps the first). It takes one unit of the daily cap; at the cap or on a failure the first answer is kept. A text still flagged shows the stored version, with no new call until it changes. The log counts flagged, fixed and still flagged, by kind, never a word or a text.
- **The lists** are embedded in `RSipe.App` (server only, not in the client download) and load on the first check, not at the start. Licenses: OpenTaal BSD-3-Clause or CC BY 3.0 (the license file ships next to the list); SCOWL's permissive notice (Kevin Atkinson) ships in each English file's header.

### Failures and cost

- **A failure leaves the original showing.** The sweep logs the cause (`Unauthorized`, `CreditUsedUp`, `RateLimited`, `BadAnswer`, `Unavailable`) as a warning, with no recipe text. A bad answer (not the JSON asked for, or cut off) skips that recipe and goes on. A text the answer leaves out counts as a failed try: the others are stored, and the next try asks for the missing text only. When the author saves another language while the provider works, the answer is dropped, because it went the wrong way round. The other failures stop the sweep, and the next one tries again.
- **Daily cap:** `Translation:DailyCap` calls per UTC day (200 by default), of which at most `Translation:AuthorDailyCap` (60) for one author's recipes and variations. At an author's cap, their texts wait and the others' still go. The count is kept in memory, so a restart starts it again. The Pro plan's API allowance is the other limit: when it is used up, Mistral answers 402 (`CreditUsedUp`; pay as you go is off) and the sweep waits for its next try.
- **Logs:** each call logs its input and output token counts; the text call also logs the number of texts, and the names call the number of names. A recipe's text is never logged.
- **No key, no translation:** without `Mistral__ApiKey` the app runs, the sweep logs one warning at the start and ends, and readers see the originals.
- **Price:** what a call costs is in [Translations details](translations-details.md#the-provider).

## Corrections

A member can correct a translated text, with their name in the app and the machine's text kept: [Translation corrections](translation-corrections.md).

## Decisions

The choices behind the translations are in [Recipe translations](../decisions/20261214-translations.md). The recipe's language is [record 11 of Language](../decisions/20261207-language.md#11-who-sets-the-language-of-a-recipe).

## Files

- `src/RSipe.Lib/Translation/ITranslator.cs`, `src/RSipe.Lib/Translation/TextLanguage.cs`, `src/RSipe.Lib/Translation/TranslationException.cs`, `src/RSipe.Lib/Translation/TextHash.cs`
- `src/RSipe.Lib/Translation/RecipeTexts.cs`, `src/RSipe.Lib/Translation/RecipeTranslator.cs`, `src/RSipe.Lib/Recipes/RecipeTranslated.cs`
- `src/RSipe.Lib/Recipes/RecipeDetails.cs`, `src/RSipe.Lib/Recipes/RecipeSummary.cs`, `src/RSipe.Lib/Recipes/RecipeListText.cs`, `src/RSipe.Lib/Recipes/LineLanguages.cs`
- `src/RSipe.App/Translations/TranslationOrchestrator.cs`, `src/RSipe.App/Translations/TranslationSweepService.cs`, `src/RSipe.App/Translations/TranslationWake.cs`, `src/RSipe.App/Translations/TranslationBudget.cs`, `src/RSipe.App/Translations/TranslationOptions.cs`, `src/RSipe.App/Translations/TranslationSetup.cs`, `src/RSipe.App/Translations/StoredTranslations.cs`, `src/RSipe.App/Translations/TranslationCheck.cs`, `src/RSipe.App/Translations/WordLists.cs`, `src/RSipe.App/Translations/WordLists/` (the embedded lists and their licenses)
- `src/RSipe.App/Recipes/RecipeOrchestrator.cs` (with `RecipeOrchestrator.List.cs`, `.Lines.cs` and `.Save.cs`), `src/RSipe.App/Recipes/RecipeMapping.cs`, `src/RSipe.App/Recipes/ContributionOrchestrator.cs`, `src/RSipe.App/Sharing/ShareOrchestrator.cs`, `src/RSipe.App/Sharing/SharePageRenderer.cs`
- `src/RSipe.Client/Services/TranslationChoice.cs`, `src/RSipe.Client/Components/TranslationNotice.razor`
- `src/RSipe.Client/Pages/RecipePage.razor`, `src/RSipe.Client/Pages/RecipePage.Variations.cs` (`TranslationChanged`), `src/RSipe.Client/Pages/CookingPage.razor`, `src/RSipe.Client/Pages/CookingPage.Loading.cs` (`TranslationChanged`), `src/RSipe.Client/Pages/ShoppingPage.razor`, `src/RSipe.Client/Pages/ContributedVariationPage.razor`, `src/RSipe.Client/Components/RecipeCardList.razor`, `src/RSipe.Client/Pages/RecipeList.razor`, `RecipeText.cs`, `StepList.razor`, `StepText.razor`, `IngredientLineText.razor`, `VariationPicker.razor`, `CookingIngredients.razor`, `CookingOverview.razor`, `NameInSentence.razor`, `DeleteRecipeDialog.razor`, `WeekMealRow.razor` and `VariationSteps.razor` in `src/RSipe.Client/Components/`, `src/RSipe.Client/Pages/WeekPage.razor` (`lang`), `src/RSipe.App/Sharing/SharePageRenderer.cs`
- `tests/RSipe.Lib.Tests/Translation/RecipeTranslatorTests.cs`, `tests/RSipe.App.Tests/TranslationTests.cs`, `tests/RSipe.App.Tests/TranslationCheckTests.cs`, `tests/RSipe.App.Tests/TranslationFixTests.cs`, `tests/RSipe.App.Tests/Translations/` (the recorded test replies), `tests/RSipe.App.Tests/RecipeTextLangTests.cs`, `SharePageLabelsAndLanguageTests.cs` (`lang`)
