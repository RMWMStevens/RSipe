# Translations details

What stands behind [translations](translations.md): the Mistral provider and its settings, turning it on, and the stored data.

## The provider

`src/RSipe.Providers.Mistral/` is the app's one project for Mistral (the project of an outside system, as [architecture](../architecture.md) says); `MistralTranslator` implements `ITranslator` (`RSipe.Lib`); `MistralRecipeReader` reads photos and pasted text for the [photo import](photo-import.md), and both send through `MistralChat`. The translator posts one JSON request to `https://api.eu.mistral.ai/v1/chat/completions` with the model `mistral-5-flash` (Mistral 5 Flash, a public preview model), `response_format` `json_object` and a bearer key. It sends no `temperature`, because Flash answers HTTP 400 to 0, and no `reasoning_effort` unless `TranslationReasoningEffort` has one. Flash answers `content` as a list of chunks (a `thinking` chunk, then a `text` chunk); the parser joins the `text` chunks, skips the `thinking` ones (never kept or logged) and also takes a plain string. A request holds the language, and either the texts with the glossary or the ingredient names ([translations](translations.md#how-it-works)). Each call sends `max_tokens` 32,000 (`MistralChat.MaxTokens`), and an answer cut off at it is a bad answer. The answer must be JSON with the texts and the names. Keys the call did not ask for, blank texts and texts over 4000 characters are dropped, and control characters except a line break are removed. HTTP 401 and 403 give `Unauthorized`, 402 `CreditUsedUp`, 429 `RateLimited`, and other errors, a timeout (90 s) or a network error `Unavailable`. The key is never logged.

Settings, under `Mistral` (the provider) and `Translation` (the sweep):

| Setting | Default | Meaning |
|---|---|---|
| `Mistral:ApiKey` | none | Turns translation and AI import on. Set it as `Mistral__ApiKey` in `/etc/rsipe-com/app.env` |
| `Mistral:Endpoint` | `https://api.eu.mistral.ai` | The EU endpoint |
| `Mistral:Model` | `mistral-5-flash` | The model |
| `Mistral:TranslationReasoningEffort` | none | Sent as `reasoning_effort` with a translation call, as written (the Flash test ran `low` and `high`); blank sends none |
| `Mistral:TimeoutSeconds` | 90 | One translation call |
| `Mistral:ImportReasoningEffort`, `Mistral:ImportTimeoutSeconds` | `low`, 25 | The import's effort, and the text import's time-out (photos: `Mistral:ImportPhotoTimeoutSeconds`, 120) ([Photo import](photo-import-reader.md#settings)) |
| `Translation:DailyCap` | 200 | Calls per UTC day |
| `Translation:AuthorDailyCap` | 60 | Of those, the calls for one author's recipes and variations |
| `Translation:SweepMinutes` | 10 | The time between sweeps |
| `Translation:WakeDelaySeconds` | 30 | The wait after a publish or a save |

To turn it on, once, after the deploy:

1. In admin.mistral.ai, on the Pro plan, make an API key named `rsipe-server` (Admin Panel › API › API Keys). Leave pay as you go off: the key then uses the Pro plan's API allowance, and Mistral answers 402 when it is used up.
2. On the server, add the line `Mistral__ApiKey=<the key>` to `/etc/rsipe-com/app.env` (root only), then run `sudo systemctl restart rsipe-com`.
3. The first sweep runs a minute after the restart and translates every published recipe from before that has a language (up to `Translation:DailyCap` calls, and `Translation:AuthorDailyCap` for one author), so this first run uses the allowance for all of them. Look in `journalctl -u rsipe-com` for the lines "Translated recipe …" (they show the token counts) and open one recipe in the other language. A line "Translation of recipe … failed: Unavailable" can mean the model `mistral-5-flash` is not on `api.eu.mistral.ai`, or a timeout or network error: check the model and the endpoint first.

Mistral 5 Flash is a public preview model. Under Mistral's Commercial Terms (section 4.3, effective 2026-09-25) the training opt-out and zero data retention do not apply to preview models, so recipe text may be used for training while Flash is in preview; Roel accepted this for now, because only he and his partner use the app ([record 7 of Recipe translations](../decisions/20261214-translations.md#7-may-flash-see-real-recipes-while-it-is-a-preview-model)). Check before real users join whether Flash has left preview. Mistral retires a preview model with one month's notice; `Mistral:Model` changes the model without code.

- **What a call costs:** Mistral's list prices for Mistral 5 Flash are $0.21 per 1M input tokens and $0.60 per 1M output tokens, and regional inference (`api.eu.mistral.ai`) costs 1.1 times the list price (docs.mistral.ai/inference/pricing and docs.mistral.ai/inference/regional-inference, read 20 Dec 2026). In the Flash test of 20 Dec 2026 (10 recipes, default effort) a recipe cost about $0.0015 at list price and took 13 s on average, 31 s at most. A fix call for a flagged recipe cost about $0.0006 to $0.0018 and 6 to 15 s in a test of 21 Dec 2026. The logged token counts show the real cost; the Pro plan's API allowance is not published.

## Pounds and ounces

The prompt and the check share one rule ([record 13](../decisions/20261214-translations.md#13-how-do-pound-pond-ons-oz-and-lb-translate)):

| Source | Translation | Examples |
|---|---|---|
| Dutch pond, ons | English, in grams: 500 g and 100 g | "een half pond" is 250 g, "2 à 3 ons" is 200 to 300 g, "per pond" is per 500 g |
| English pound, lb, ounce, oz | Dutch lb and oz, never pond or ons | "2 pounds" is "2 lb", "8 fluid ounces" is "8 fl oz" |

- **Dutch to English:** before the number and unit check, `TranslationCheck` reads each pond and ons of the source as grams. It knows numbers, fractions, ranges, "per", and the words een, half, kwart, driekwart, anderhalf and twee to tien. "bij ons" has no amount before it, so it is not a weight, and "onsen eieren" is the Japanese egg.
- **English to Dutch:** pound, pounds, ounce and ounces left in are flagged; lb, lbs, oz and "fl oz" pass. When the source holds a pound or an ounce, a pond or ons with an amount is flagged, also "een half pond". "pound cake" is a name and passes.
- **Not covered:** a weight with no amount ("a few pounds", "ponden aardappelen") is left to the model. A whole number and a half in words ("twee en een half pond", "tweeënhalf pond") is not read as that weight, so a correct translation in grams can be flagged.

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
        string MachineText
        int CorrectedById
        datetime CorrectedAt
    }
```

- `TextTranslations` has two unique indexes: `(RecipeId, Key)` for a recipe's rows (`ContributionId` empty) and `(ContributionId, Key)` for a contributed variation's rows, and a plain index on `RecipeId` for reads of all of a recipe's rows and for the cascade. Both owners cascade on delete. `TextNormalized` is filled for a recipe's name only.
- `MachineText`, `CorrectedById` and `CorrectedAt` hold a member's [correction](translation-corrections.md): the machine's text, kept while `Text` shows the correction, and the credit. `CorrectedById` has no foreign key, so a member who left keeps it.
- `Ingredients.MachineNameLanguage` (`nl` or `en`) names the slot that a machine filled. A person's name is never replaced. When a save moves a misfiled name to the other slot ([Recipe language](recipe-data.md#recipe-language)), the machine name in that slot is replaced, and the next sweep makes it again.
- The migration `AddRecipeTranslations` only adds: new nullable columns and the new table. See [Migrations](../migrations.md).

## Files

- `src/RSipe.Providers.Mistral/MistralTranslator.cs`, `src/RSipe.Providers.Mistral/MistralChat.cs`, `src/RSipe.Providers.Mistral/MistralOptions.cs`, `src/RSipe.Providers.Mistral/ServiceCollectionExtensions.cs`
- `src/RSipe.DAL/Entities/TextTranslation.cs`, `src/RSipe.DAL/Migrations/20261214112927_AddRecipeTranslations.cs`
- `src/RSipe.App/Translations/TranslationCheck.cs`
- `tests/RSipe.App.Tests/MistralTranslatorTests.cs`, `tests/RSipe.App.Tests/TranslationCheckTests.cs`
