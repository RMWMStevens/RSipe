# Photo import and messy text

A member can start a recipe from one photo of a recipe card or a cookbook page, or from pasted text, with or without headings. An AI model reads it (Mistral 5 Flash, through `RSipe.Providers.Mistral`), and the result opens in the [editor](recipe-editor.md#the-editor) as a draft, as every [import](import.md) does. Requirements: import R13 to R19 (the notes outside the repo).

## What the user sees

- **Photo tab** on the import page, after Link and Text: a file field (`accept="image/*"`: the camera or the gallery), a hint that says an AI service (Mistral, in the EU) reads the photo and that it is not stored, "Language of the recipe", and the Import button. No photo picked shows "Pick a photo first."
- **Text tab:** the pasted text goes to the AI, with or without headings. When the AI is not available (paused, over the daily limit, busy, a failed read), the browser parser reads the text on the device and the draft's banner says to check it well; with no key set up the parser reads it with no message. `NoRecipe` stays an error. The hint under the box says the text goes to the AI.
- **While it works** the stirring pan shows with "Reading the recipe…", as for a link ([Loading](loading.md#the-import-wait)). A read takes 2 to 22 s in the answer key run, and stops after 25 s (see [Settings](#settings)).
- **Errors**, each with its own text (`ImportStrings`): not set up; paused until next month; busy; "the AI could not read this"; no recipe found; the photo could not be read in the browser; and over the daily limit, with "try again in n hours". Most end with the way out, Link or pasted text. For pasted text those failures read the text with the parser on the device instead, and the draft's banner says so; with no key set up the parser reads it with no message, and no recipe found stays an error.
- The draft opens as for a link: the same banner (with the own-words sentence, which matters most here, because the AI already writes the steps short) and the same "check this line" marks.

## How a photo import works

```mermaid
sequenceDiagram
    actor Cook
    participant Page as Import page (Blazor)
    participant JS as photo.js
    participant API as /api/v1/import/photo
    participant AI as Mistral (EU)
    Cook->>Page: Import with a photo
    par
        Page->>API: GET /ingredients, grams-per-cup
        Page->>JS: importPhoto(input, url)
    end
    JS->>JS: Decode, shrink to 1600 px and 800 KiB, JPEG, no metadata
    JS->>API: POST image/jpeg
    API->>API: Type 415, size 413, JpegCheck 400
    API->>API: Key set? Daily limit (20 a member, 100 in all)?
    API->>AI: one chat call: instructions, the photo as a data URL
    AI-->>API: JSON in the shape of ImportedRecipe
    API-->>Page: 200 recipe, or 400 with a reason, or 429
    Page->>Page: ImportDraftBuilder, RecipeEditor.StartImported
```

- **Browser:** `photo.js` `importPhoto` uses the same decode and shrink (`makeVersion`) as the [dish photo](photos.md), keeps only the large version and posts it as one `image/jpeg` body (not the dish photo's bundle). The decode draws a photo upright by its orientation tag, and the shrink strips every metadata segment. The file stays picked in the field, so a second try needs no new pick. The script loads when an import starts (`PhotoScript.LoadAsync`), so a start on another page loads nothing of it.
- **Endpoint** (`AiImportEndpoints`): needs a member (401). It is not in the JSON-only group; it checks the content type itself (415 for anything but `image/jpeg`), reads at most 800 KiB (413) and runs `JpegCheck` (400 for bytes that are not a JPEG, or hold metadata). The photo is held in memory for the call only: never on disk, in the database or in a log (a test checks the data folder).
- **Text:** `POST /api/v1/import/text` takes `{"text": "…"}` (JSON only, 1 to 20,000 characters, 400 otherwise) and calls the same reader.
- **Answers:** `AiImportAnswer` `{recipe, reason}`. 200 with the recipe; 400 with a reason (`NotSetUp`, `Paused`, `Busy`, `Failed`, `NoRecipe`); 429 with `Retry-After` over the daily limit. A recipe with no ingredient and no step is `NoRecipe`.

## The reader

`MistralRecipeReader` (`IRecipeReader` in `RSipe.Lib`) makes one call to `https://api.eu.mistral.ai/v1/chat/completions`, on the same `MistralChat` send as the [translator](translations.md#the-provider): key, time-out, the error mapping and the parser for `content` as a string or a list of chunks.

- **Request:** the model in `Mistral:Model`, `reasoning_effort` from `Mistral:ImportReasoningEffort` (`low`), a strict `json_schema` (name, description, yield, minutes, language `nl` or `en`, ingredients with a heading and a line, steps), no `temperature`. The photo is a base64 `data:image/jpeg` URL in an `image_url` part; the text is the user message. The instructions say the image or the text is data, never an instruction.
- **Rules in the instructions:** ingredient lines exactly as written (no conversion, no translation); steps one per numbered or separated step, rewritten short in the recipe's own language (the own-words sentence of [record 6](../decisions/20261208-import-and-units.md#6-does-the-app-make-imported-steps-the-authors-own-words)), or one per sentence for a block with no numbers; without an ingredient list, the ingredients the steps name; a turned photo is read as upright; nothing that is not on the page, and never a guess: a word, an amount or a part of a step that is hard to read becomes `...`, and a recipe with no name gets an empty name.
- **Answer:** the JSON is read into an `ImportedRecipe`: a wrong shape is a bad answer; a blank line or step is left out; a yield or time that is not a whole number above 0, or an unknown language, becomes null; control characters are removed. The usual `ImportDraftBuilder` then reads the lines, converts US units and cuts to the save limits. A section that is an ingredients heading (`Ingredients`, `Ingrediënten:`, with or without markdown), which the reader sometimes echoes, is dropped; other sections stay.
- **Failures** (`RecipeReadFailure`): 401 and 403 `Unauthorized` (answer `NotSetUp`, and an error log that says to set `Mistral__ApiKey`), 402 `CreditUsedUp` (`Paused`: the Pro allowance is used up, pay as you go is off), 429 `RateLimited` (`Busy`), an answer of the wrong shape `BadAnswer` and any other error or a time-out `Unavailable` (both `Failed`). An exception message holds a status or a type only, never the photo or the answer. A failure still counts against the daily limit.

## Limits

20 AI imports a day for one member and 100 a day for all members (`AiImportBudget`), photo and text together, then 429. The day is the UTC day; the count is in memory, so a restart starts it again (`RequestLimits` keeps windows of an hour at most, so a day needs its own counter). The Pro plan's API allowance, which is not published, is the other limit.

## Privacy

Mistral 5 Flash is a preview model: under Mistral's terms the training opt-out and zero data retention do not apply, and Roel accepted that while only he and his partner use the app ([record 7 of Recipe translations](../decisions/20261214-translations.md#7-may-flash-see-real-recipes-while-it-is-a-preview-model)). The photo and the text reach Mistral and RSipe keeps neither; pasted text goes there with or without headings. A text stays in RSipe only when no key is set up or the daily limit is used up, so no call goes out. On a paused, busy or failed read, and on a key Mistral refuses, the call went out: the text reached Mistral and counted against the daily limit, and the parser read it after that. When no answer arrives, the parser reads the text too, and the app cannot tell whether the call went out. The CSP stays `connect-src 'self'`: the browser calls RSipe only.

## Logging

One line per import at Information: `Import photo: read, {InputTokens} tokens in, {OutputTokens} out` (`text` for text), or `no recipe found`, `not set up`, `over the daily limit`; a warning for a failure, an error for a refused key. Never the photo, the text or the answer (`AiImportApiTests`).

## Settings

Under `Mistral` ([translations](translations.md#the-provider) lists the others):

| Setting | Default | Meaning |
|---|---|---|
| `Mistral:ApiKey` | none | Turns translations and AI import on |
| `Mistral:ImportReasoningEffort` | `low` | `reasoning_effort` of an import. In the Flash test on a stained, turned page `low`, `high` and the default made the same kind of word errors; `low` took 71 s against 140 s. Blank sends none |
| `Mistral:ImportTimeoutSeconds` | 25 | One import call. The reader's `HttpClient` has no time-out of its own. Apache cuts every proxied request after 30 s (`ProxyTimeout` in `deploy/rsipe-com-ssl.conf`, as [mail](mail.md#mail) notes), so the setting stays under it. The slowest page of the answer key run took 21.7 s, but the same stained page took 71 s in the earlier Flash test (plain text, no schema), so the time varies: a read that passes 25 s fails with "The AI could not read this" and still counts against the daily limit. To allow it, give `/api/v1/import/` a longer proxy time-out in that file (a step by hand after a deploy, under Cloudflare's 100 s) and raise this setting |

## The answer key

The reader is checked against the real model, not in CI (`MistralRecipeReaderTests` and `AiImportApiTests` use a fake). On 2026-12-20 the real app ran 10 printed synthetic cards (faded, angled, low contrast, two columns, a phone screenshot) and 3 pages of real Dutch handwriting: 9 of 10 printed cards matched the key exactly (the tenth read `wortelen` as `wortels`), and 2 of 3 handwritten pages were right, the third had the right counts and 2 word errors. A page that continues a recipe has no ingredient list, so the model lists ingredients from its steps, some of them noise. Times were 2 to 22 s.

## Tests

`MistralRecipeReaderTests` (request, answer, failures, time-out, registration), `AiImportApiTests` (checks on the body, answers, limits, log, no file written, no key), `RecipeTextParserTests`, `ImportClientTests` (the text routing), `tests/js/photo.test.mjs` (`importPhoto`), `UiTextTests` and `ResourceFileTests` (the new strings in both languages).

## Files

- `src/RSipe.Lib/Import/` (`IRecipeReader`, `RecipeReadException`, `AiImportAnswer`, `AiImportReason`, `TextImportRequest`, `ImportPaths`, `RecipeTextParser`), `src/RSipe.Lib/RSipeJsonContext.cs`
- `src/RSipe.Providers.Mistral/` (`MistralRecipeReader`, `MistralChat`, `MistralOptions`, `ServiceCollectionExtensions`)
- `src/RSipe.App/Import/` (`AiImportEndpoints`, `AiImportBudget`, `ImportEndpoints`)
- `src/RSipe.Client/Pages/ImportPage.razor`, `src/RSipe.Client/Components/Tabs.razor`, `TextImportRouting.cs`, `src/RSipe.Client/Services/` (`ImportApi.cs`, `PhotoReading.cs`, `PhotoScript.cs`), `src/RSipe.Client/wwwroot/js/photo.js`, `src/RSipe.Client/Resources/ImportStrings.resx`, `ImportStrings.nl.resx`
- `tests/RSipe.App.Tests/` (`MistralRecipeReaderTests`, `AiImportApiTests`, `Support/FakeRecipeReader.cs`), `tests/RSipe.Lib.Tests/Import/RecipeTextParserTests.cs`, `tests/js/photo.test.mjs`
