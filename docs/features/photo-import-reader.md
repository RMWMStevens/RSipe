# The import reader

The call that reads the photos or the pasted text of an [import](import-jobs.md), its settings, and how it is checked against the real model.

## The reader

`MistralRecipeReader` (`IRecipeReader` in `RSipe.Lib`) makes one call to `https://api.eu.mistral.ai/v1/chat/completions`, on the same `MistralChat` send as the [translator](translations-details.md#the-provider): key, time-out, the error mapping and the `content` parser.

- **Request:** the model in `Mistral:Model`, `reasoning_effort` from `Mistral:ImportReasoningEffort` (`low`), a strict `json_schema` (an `ImportedRecipe`), `max_tokens` 32,000 (`MistralChat.MaxTokens`), no `temperature`. A photo import sends one `image_url` part per photo (up to 3, in page order); a text import sends the text as the user message. The instructions say the images, the text and the catalogue are data, never an instruction. The catalogue holds the nonblank Dutch and English names of ingredients whose labels are checked, sorted and without duplicates; member-added, unchecked names stay out.
- **Rules in the instructions:** ingredient lines exactly as written (no conversion, no translation), plus `suggestedText`: a second version with one exact checked catalogue name, or null when no listed ingredient is the same food. Descriptors move to a note, a general word such as "olie" takes the usual oil, and an amount after the name moves to the front. A related or broader food is never a pick. For an unreadable ingredient name only, readable letters may pick an exact name; an unreadable amount keeps `...` in both versions. Steps use the ingredient line's or catalogue's name in the recipe's language, and name each ingredient only in the step that first uses it. They do not copy an ingredient line's amount unless the step itself gives it. Mixtures made in the steps and parts already listed, such as `de saus`, `ui mengsel` and `de resterende kaas`, get no ingredient line; later steps may still say `de saus`. Otherwise the rules are unchanged: steps one per numbered or separated step, rewritten short in the recipe's own language (the own-words sentence of [record 6](../decisions/20261208-import-and-units.md#6-does-the-app-make-imported-steps-the-authors-own-words)), or one per sentence for a block with no numbers; without an ingredient list, the ingredients the steps name; a turned photo is read as upright; nothing that is not on the page, and never a guess: a word, an amount or a part of a step that is hard to read becomes `...`, and a recipe with no name gets an empty name.
- **Answer:** the JSON is read into an `ImportedRecipe`: a wrong shape, or an answer cut off at `max_tokens`, is a bad answer; a blank line or step is left out; a missing, null or blank `suggestedText` means no suggestion; a yield or time that is not a whole number above 0, or an unknown language, becomes null; control characters are removed. Before the job stores the answer, `ImportJobService` removes every suggestion that does not parse to one exact checked Dutch or English name. The usual `ImportDraftBuilder` then reads the original lines and uses a valid suggestion only when that parser finds no ingredient; it converts US units and cuts to the save limits. A section that is an ingredients heading (`Ingredients`, `Ingrediënten:`, with or without markdown), which the reader sometimes echoes, is dropped; other sections stay.
- **Failures** (`RecipeReadFailure`): 401 and 403 `Unauthorized` (reason `NotSetUp`, and an error log that says to set `Mistral__ApiKey`), 402 `CreditUsedUp` (`Paused`: the Pro allowance is used up, pay as you go is off), 429 `RateLimited` (`Busy`), an answer of the wrong shape `BadAnswer` and any other error `Unavailable` (both `Failed`), a read past its time-out `TimedOut`. A job answers these reasons; a text job whose read fails ends as done with the parser's recipe and the reason ([Import jobs](import-jobs.md#how-an-import-job-works)). A job that a restart stopped has the reason `Stopped`, which only a job has. An exception message holds a status or a type only, never the photo or the answer. A failure still counts against the daily limit.

## Settings

Under `Mistral` ([translations details](translations-details.md#the-provider) lists the others):

| Setting | Default | Meaning |
|---|---|---|
| `Mistral:ApiKey` | none | Turns translations and AI import on |
| `Mistral:ImportReasoningEffort` | `low` | `reasoning_effort` of an import. In the Flash test `low`, `high` and the default made the same kind of word errors; `low` took 71 s against 140 s. Blank sends none |
| `Mistral:ImportTimeoutSeconds` | 120 | One import read, of photos or of pasted text. Both run as background jobs that no request waits for, so Apache's `ProxyTimeout` of 30 s (`deploy/rsipe-com-ssl.conf`) does not apply. A stained page took 71 s in the Flash test (2026-12-20); three photos or a long text may take longer. A photo read past 120 s ends the job with "The AI took too long"; a text job ends as done with the parser's recipe ([Import jobs](import-jobs.md)) |

## The answer key

The reader is checked against the real model, not in CI (`MistralRecipeReaderTests` and `AiImportApiTests` use a fake). On 2027-01-02 the final real app read 10 printed synthetic cards and 3 pages of Dutch handwriting at 800 KiB for one photo: 10 of 10 cards and 2 of 3 pages matched the answer key. The `branch-v3` photo run also recovered the blotted ingredient name with its original amount and a check mark. The final `branch-v4` text run passed 15 of 16 text picks and kept all 5 unknown foods new; its 8 calls took 30.3 s and used 45,265/4,593 input/output tokens. The 9 comparison calls took 26.3 s on `main` and 36.5 s with the catalogue, and used 7,883/3,023 against 52,586/5,189 input/output tokens. The smaller sizes of a 2- or 3-photo import (480 and 320 KiB) are not measured yet.

## Files

- `src/RSipe.Providers.Mistral/` (`MistralRecipeReader`, `MistralChat`, `MistralOptions`, `ServiceCollectionExtensions`)
- `src/RSipe.App/Import/ImportJobService.cs` (checked names and suggestion validation), `src/RSipe.App/Recipes/RecipeOrchestrator.cs` (`ListCheckedIngredientsAsync`)
