# Photo import: the reader

The call that reads the photos or the pasted text of a [photo or text import](photo-import.md), its settings, and how it is checked against the real model.

## The reader

`MistralRecipeReader` (`IRecipeReader` in `RSipe.Lib`) makes one call to `https://api.eu.mistral.ai/v1/chat/completions`, on the same `MistralChat` send as the [translator](translations-details.md#the-provider): key, time-out, the error mapping and the `content` parser.

- **Request:** the model in `Mistral:Model`, `reasoning_effort` from `Mistral:ImportReasoningEffort` (`low`), a strict `json_schema` (an `ImportedRecipe`), `max_tokens` 32,000 (`MistralChat.MaxTokens`), no `temperature`. A photo import sends one `image_url` part per photo (up to 3, in page order); a text import sends the text as the user message. The instructions say the images or the text are data, never an instruction.
- **Rules in the instructions:** ingredient lines exactly as written (no conversion, no translation); steps one per numbered or separated step, rewritten short in the recipe's own language (the own-words sentence of [record 6](../decisions/20261208-import-and-units.md#6-does-the-app-make-imported-steps-the-authors-own-words)), or one per sentence for a block with no numbers; without an ingredient list, the ingredients the steps name; a turned photo is read as upright; nothing that is not on the page, and never a guess: a word, an amount or a part of a step that is hard to read becomes `...`, and a recipe with no name gets an empty name.
- **Answer:** the JSON is read into an `ImportedRecipe`: a wrong shape, or an answer cut off at `max_tokens`, is a bad answer; a blank line or step is left out; a yield or time that is not a whole number above 0, or an unknown language, becomes null; control characters are removed. The usual `ImportDraftBuilder` then reads the lines, converts US units and cuts to the save limits. A section that is an ingredients heading (`Ingredients`, `Ingrediënten:`, with or without markdown), which the reader sometimes echoes, is dropped; other sections stay.
- **Failures** (`RecipeReadFailure`): 401 and 403 `Unauthorized` (reason `NotSetUp`, and an error log that says to set `Mistral__ApiKey`), 402 `CreditUsedUp` (`Paused`: the Pro allowance is used up, pay as you go is off), 429 `RateLimited` (`Busy`), an answer of the wrong shape `BadAnswer` and any other error `Unavailable` (both `Failed`), a read past its time-out `TimedOut` (only a photo job answers it; a text import answers `Failed`). A job that a restart stopped has the reason `Stopped`, which only a job has. An exception message holds a status or a type only, never the photo or the answer. A failure still counts against the daily limit.

## Settings

Under `Mistral` ([translations details](translations-details.md#the-provider) lists the others):

| Setting | Default | Meaning |
|---|---|---|
| `Mistral:ApiKey` | none | Turns translations and AI import on |
| `Mistral:ImportReasoningEffort` | `low` | `reasoning_effort` of an import. In the Flash test `low`, `high` and the default made the same kind of word errors; `low` took 71 s against 140 s. Blank sends none |
| `Mistral:ImportTimeoutSeconds` | 25 | One text import call. The request waits for it, so it stays under Apache's `ProxyTimeout` of 30 s (`deploy/rsipe-com-ssl.conf`). A text read that passes 25 s answers `Failed`, so the parser on the device reads the text ([Photo import](photo-import.md#what-the-user-sees)); it still counts against the daily limit |
| `Mistral:ImportPhotoTimeoutSeconds` | 120 | One photo read, in its background job. No request waits for it, so Apache's limit does not apply. Three photos may take longer; a read past 120 s fails the job with "The AI took too long" |

## The answer key

The reader is checked against the real model, not in CI (`MistralRecipeReaderTests` and `AiImportApiTests` use a fake). On 2026-12-20 the real app read 10 printed synthetic cards and 3 pages of Dutch handwriting at 800 KiB for one photo: 9 of 10 cards and 2 of 3 pages matched the answer key, in 2 to 22 s. The smaller sizes of a 2- or 3-photo import (480 and 320 KiB) are not measured yet.

## Files

- `src/RSipe.Providers.Mistral/` (`MistralRecipeReader`, `MistralChat`, `MistralOptions`, `ServiceCollectionExtensions`)
