# Photo import and messy text

A member can start a recipe from one to three photos of one recipe (a card, a cookbook page, handwritten pages), or from pasted text that has no headings. An AI model reads it (Mistral 5 Flash, through `RSipe.Providers.Mistral`). A photo import runs in the background as a job: the upload answers at once, and the read becomes a card on Home that opens in the [editor](recipe-editor.md#the-editor) as a draft, as every [import](import.md) does. Text keeps its wait on the page. Requirements: import R13 to R19 (the notes outside the repo).

## What the user sees

- **Photo tab** on the import page, after Link and Text: a file field (`accept="image/*" multiple`: the camera or the gallery, 1 to 3 photos), the bold line "One import is one recipe.", a hint that says the photos are of the same recipe in page order, that an AI service (Mistral, in the EU) reads them in the background and that they are not stored, "Language of the recipe", and the Import button. No photo picked shows "Pick a photo first."; more than 3 shows "Pick at most 3 photos of one recipe." and sends nothing.
- **After Import** the member goes to Home, where the import is the first card of the recipe list (below). A link or text import still opens the editor at once, as before.
- **Text tab:** text with an ingredients or a steps heading is read in the browser, as before, and never leaves the device. Text with no heading goes to the AI instead, because the parser only guesses at it (`RecipeTextParser.HasHeadings`). The hint under the box says so. A text read still waits on the page and stops after 25 s (see [Settings](#settings)).
- **The cards on Home** (`ImportJobCards`, between the Pinned row and the list, in the All and Mine views, not in Others and not while a search text is set):
  - *Reading:* not a link, with `role="status"`, "Reading 1 photo…" or "Reading {n} photos…" and the time since the upload (m:ss). No button: a read cannot be stopped.
  - *Done:* a link with the read's recipe name (or "Recipe from photo") and the Draft badge. A tap opens the draft in the editor, with the import banner and the check marks, as a link import does.
  - *Failed:* the reason, a Try again link (to the Import page) and a Remove button. Done cards have Remove too.
- **While a card reads,** Home asks for the job list every 3 s, only while the page is open and visible; it stops when no job reads any more and when the page closes (`ImportJobPoller`).
- **A push** goes to each of the member's devices with push on when the read ends: "Recipe ready to check" with the recipe's name, or "Recipe could not be read" (Dutch alongside). A tap opens Home. See [Group invitation notices](group-invitation-notices.md) for the shared push setup.
- **Errors**, each with its own text (`ImportStrings`): not set up; paused until next month; busy; "the AI could not read this"; the AI took too long; the read was stopped; no recipe found; a photo the browser could not read; and over the daily limit, with "try again in n hours".
- The first save of the draft deletes the job, so its card leaves Home. Leaving the editor without a save keeps the card.

## How a photo import works

```mermaid
sequenceDiagram
    actor Cook
    participant Page as Import page
    participant API as /api/v1/import/photo
    participant Worker as ImportJobService (3 workers)
    participant AI as Mistral (EU)
    Cook->>Page: Import with 1 to 3 photos
    Page->>API: POST the bundle (shrunk in photo.js)
    API->>API: Checks, daily limit once, insert the job (Reading)
    API-->>Page: 202 {id}; the member goes to Home
    API->>Worker: The photos, in memory
    Worker->>AI: one chat call, one image part per photo
    AI-->>Worker: JSON in the shape of ImportedRecipe
    Worker->>Worker: Done or Failed, then the push
```

- **Browser:** `photo.js` `importPhoto` uses the same decode and shrink (`makeVersion`) as the [dish photo](photos.md), keeps only the large version of each photo and posts them as one body. Each photo is smaller the more there are, so the whole body stays under the 1 MiB request limit: 1 photo keeps 800 KiB, 2 get about 480 KiB each, 3 about 320 KiB each (`IMPORT_BYTES`). The files stay picked in the field, so a second try needs no new pick. The script loads when an import starts (`PhotoScript.LoadAsync`), so a start on another page loads nothing of it.
- **The body** (`ImportPhotos` in `RSipe.Lib/Photos`): the content type `application/vnd.rsipe.import-photos`, then per photo its length as four bytes (big-endian) and its JPEG bytes, 1 to 3 photos, at most 1 MiB in all. The same format as `packPhotos` in `photo.js`.
- **Endpoint** (`ImportJobEndpoints`): needs a member (401). It is not in the JSON-only group; it checks the content type itself (415), reads at most 1 MiB (413) and runs `JpegCheck` on each photo (400 for bytes that are not a JPEG, or hold metadata). With no reader registered (no `Mistral__ApiKey`) the answer is 400 `NotSetUp`, as the other imports do. The daily limit is taken once per job, whatever the photo count (429 with `Retry-After` over it). Then the job row is inserted as `Reading`, the photos go into the in-memory queue and the answer is 202 with `{id}`. The photos are held in memory for the read only: never on disk, in the database or in a log (a test checks the data folder).
- **The jobs API:** `GET /api/v1/import/jobs` lists the signed-in member's jobs, newest first (id, status, reason, recipe name, photo count, seconds since the upload). `GET /api/v1/import/jobs/{id}` answers 200 with the read (`AiImportAnswer`) when the job is done, 400 with the reason when it failed, 409 while it reads. `DELETE /api/v1/import/jobs/{id}` removes a done or failed job (204), answers 409 while it reads. A job of another member is a 404 on both.
- **The read** runs in the background: `ImportJobService`, a hosted service with 3 workers on the in-memory `ImportJobQueue`, so one slow read does not hold up the others. A worker reads with the photo time-out, then writes `Done` (the `ImportedRecipe` JSON and its name) or `Failed` (the reason) only while the row is still `Reading`, and then sends the push. A read that fails is logged and ends its job as failed; the next one still goes. A push that fails is logged and never changes the job.
- **A restart loses a read:** the queue is in memory, so a job still queued or reading when the app stops keeps its row as `Reading`. A `Reading` job more than 180 s old that the queue does not hold is ended as `Failed` with the reason `Stopped` ("The read was stopped. Pick the photos again.") when it is listed, read or swept (`ImportJobOrchestrator.EndStoppedAsync`). The app does no database work at its start ([migrations](../migrations.md)).
- **The sweep** (`ImportJobSweepService`, daily) deletes done and failed jobs 30 days after they finished, with the read they hold. A member who leaves loses their jobs (`AccountOrchestrator.RemoveAsync`).
- **The push** (`ImportNoticeOrchestrator`) goes to every `PushSubscriptions` row of the member whose session is not past its lifetime, in the language of the row, whether the row is a reminder, invitations or both. The payload is `PushMessage` with `title` and `body` only (the words sit server-side in `ImportNoticeText`, as `InviteNoticeText` does), the tag `rsipe-import-{jobId}` and `opens` = `/app/`. A push service that answers 404 or 410 loses its row. The push lives one day at the push service while the device is away.
- **The draft:** the Done card links to `/recipes/import/{id}` (`ImportJobPage`), which reads the job, the catalogue and the grams per cup together, builds the draft in the browser (`ImportDraftBuilder.Build`, as the Import page does) and opens the editor (`RecipeEditor.StartImported`). The first save deletes the job (`RecipeEditor.TakeImportJob`, called from `EditorPage`); a failed delete leaves the card, which has Remove.
- **Text:** `POST /api/v1/import/text` takes `{"text": "…"}` (JSON only, 1 to 20,000 characters, 400 otherwise) and calls the same reader, during the call, as before.

## The reader

`MistralRecipeReader` (`IRecipeReader` in `RSipe.Lib`) makes one call to `https://api.eu.mistral.ai/v1/chat/completions`, on the same `MistralChat` send as the [translator](translations.md#the-provider): key, time-out, the error mapping and the parser for `content` as a string or a list of chunks.

- **Request:** the model in `Mistral:Model`, `reasoning_effort` from `Mistral:ImportReasoningEffort` (`low`), a strict `json_schema` (name, description, yield, minutes, language `nl` or `en`, ingredients with a heading and a line, steps), no `temperature`. A photo import sends one `image_url` part per photo (up to 3, in page order); a text import sends the text as the user message. The instructions say the images or the text are data, never an instruction.
- **Rules in the instructions:** ingredient lines exactly as written (no conversion, no translation); steps one per numbered or separated step, rewritten short in the recipe's own language (the own-words sentence of [record 6](../decisions/20261208-import-and-units.md#6-does-the-app-make-imported-steps-the-authors-own-words)), or one per sentence for a block with no numbers; without an ingredient list, the ingredients the steps name; a turned photo is read as upright; nothing that is not on the page.
- **Answer:** the JSON is read into an `ImportedRecipe`: a wrong shape is a bad answer; a blank line or step is left out; a yield or time that is not a whole number above 0, or an unknown language, becomes null; control characters are removed. The usual `ImportDraftBuilder` then reads the lines, converts US units and cuts to the save limits.
- **Failures** (`RecipeReadFailure`): 401 and 403 `Unauthorized` (reason `NotSetUp`, and an error log that says to set `Mistral__ApiKey`), 402 `CreditUsedUp` (`Paused`: the Pro allowance is used up, pay as you go is off), 429 `RateLimited` (`Busy`), an answer of the wrong shape `BadAnswer` and any other error `Unavailable` (both `Failed`), a read past its time-out `TimedOut`. A job that a restart stopped has the reason `Stopped`, which only a job has. An exception message holds a status or a type only, never the photo or the answer. A failure still counts against the daily limit.
- **Time-outs:** a photo read gets `Mistral:ImportPhotoTimeoutSeconds` (120 s), a text read `Mistral:ImportTimeoutSeconds` (25 s). The photo read runs in a background job that no request waits for, so Apache's 30 s proxy cut does not apply to it; the text read still waits on the page and stays under it.

## Limits

20 AI imports a day for one member and 100 a day for all members (`AiImportBudget`), photo and text together, then 429. One photo import counts once, whatever its photo count (1 to 3). The day is the UTC day; the count is in memory, so a restart starts it again (`RequestLimits` keeps windows of an hour at most, so a day needs its own counter). The Pro plan's API allowance, which is not published, is the other limit.

## Data

The table `ImportJobs` (migration `AddImportJobs`, additive): `Id`, `UserId`, `Status` (`Reading`, `Done`, `Failed`), `Reason` (null unless failed), `RecipeName` and `ResultJson` (null until done; the read as the JSON of an `ImportedRecipe`), `PhotoCount`, `CreatedAt`, `FinishedAt` (null while reading). The photos are never in it, only the text the AI read. The migration adds the table only, so the release before it still runs ([migrations](../migrations.md)).

## Privacy

Mistral 5 Flash is a preview model: under Mistral's terms the training opt-out and zero data retention do not apply, and Roel accepted that while only he and his partner use the app ([record 7 of Recipe translations](../decisions/20261214-translations.md#7-may-flash-see-real-recipes-while-it-is-a-preview-model)). The photos and the text reach Mistral and RSipe keeps neither photo. New with the background read: the text the AI read sits in the job row on the server until the first save of the draft, Remove, the daily sweep (30 days after the read finished) or the member leaving. Text with headings and text on a server without a key never leave RSipe. The CSP stays `connect-src 'self'`: the browser calls RSipe only.

## Logging

One line per import at Information: `Import photo: job {JobId} queued, {Count} photos`, then `Import job {JobId}: read, {InputTokens} tokens in, {OutputTokens} out` (or `no recipe found`, `not set up`), and for text `Import text: read, …` as before; `Import photo: over the daily limit`; a warning for a failure, an error for a refused key; the push per device at Information and a failed one at Error. Never the photo, the text or the answer (`AiImportApiTests`).

## Settings

Under `Mistral` ([translations](translations.md#the-provider) lists the others):

| Setting | Default | Meaning |
|---|---|---|
| `Mistral:ApiKey` | none | Turns translations and AI import on |
| `Mistral:ImportReasoningEffort` | `low` | `reasoning_effort` of an import. In the Flash test on a stained, turned page `low`, `high` and the default made the same kind of word errors; `low` took 71 s against 140 s. Blank sends none |
| `Mistral:ImportTimeoutSeconds` | 25 | One text import call. The request waits for it, so it stays under Apache's `ProxyTimeout` of 30 s (`deploy/rsipe-com-ssl.conf`). A text read that passes 25 s fails with "The AI could not read this" and still counts against the daily limit |
| `Mistral:ImportPhotoTimeoutSeconds` | 120 | One photo read, in its background job. No request waits for it, so Apache's limit does not apply. A stained page took 71 s in the Flash test (2026-12-20), and three photos may take longer; a read past 120 s fails the job with "The AI took too long" |

## The answer key

The reader is checked against the real model, not in CI (`MistralRecipeReaderTests` and `AiImportApiTests` use a fake). On 2026-12-20 the real app ran 10 printed synthetic cards (faded, angled, low contrast, two columns, a phone screenshot) and 3 pages of real Dutch handwriting at the old one-photo size: 9 of 10 printed cards matched the key exactly (the tenth read `wortelen` as `wortels`), and 2 of 3 handwritten pages were right, the third had the right counts and 2 word errors. Times were 2 to 22 s. The smaller per-photo sizes of a 2- or 3-photo import (480 and 320 KiB) are not yet measured against the real model; that check is a step before this change merges.

## Tests

`MistralRecipeReaderTests` (request with 1 to 3 image parts, answer, failures, time-out, registration), `AiImportApiTests` (checks on the body, answers, limits, log, no file written, no key), `ImportJobApiTests` (202 at once, the job life cycle, the jobs API, another member's 404, the daily limit once, the stopped job with a fake clock, the sweep), `ImportJobLoginTests` (the push: who gets it, ended sessions, the text, a dropped subscription, a failed push; leaving deletes the jobs), `ImportJobMigrationTests`, `ImportPhotosTests` (the bundle format), `ImportJobPollerTests` (the 3 s loop), `ImportJobCardsSourceTests` (the cards' markup), `ImportClientTests` (the photo reply), `RecipeTextParserTests` (`HasHeadings`), `tests/js/photo.test.mjs` (`importPhoto`, the sizes, `packPhotos`), `tests/js/service-worker.test.mjs` (the tap opens Home), `UiTextTests` and `ResourceFileTests` (the new strings in both languages).

## Files

- `src/RSipe.Lib/Import/` (`IRecipeReader`, `RecipeReadException`, `AiImportAnswer`, `AiImportReason`, `ImportJobStatus`, `ImportJobStarted`, `ImportJobSummary`, `TextImportRequest`, `ImportPaths`, `RecipeTextParser`), `src/RSipe.Lib/Photos/ImportPhotos.cs`, `src/RSipe.Lib/RSipeJsonContext.cs`
- `src/RSipe.Providers.Mistral/` (`MistralRecipeReader`, `MistralChat`, `MistralOptions`, `ServiceCollectionExtensions`)
- `src/RSipe.App/Import/` (`AiImportEndpoints`, `AiImportBudget`, `ImportEndpoints`, `ImportJobEndpoints`, `ImportJobOrchestrator`, `ImportJobQueue`, `ImportJobService`, `ImportJobSweepService`), `src/RSipe.App/Push/` (`ImportNoticeOrchestrator`, `ImportNoticeText`), `src/RSipe.App/Login/AccountOrchestrator.cs`
- `src/RSipe.DAL/Entities/ImportJob.cs`, `src/RSipe.DAL/Migrations/20261220214722_AddImportJobs.cs`, `src/RSipe.DAL/RSipeDbContext.cs`
- `src/RSipe.Client/Pages/` (`ImportPage.razor`, `ImportJobPage.razor`, `RecipeList.razor`, `Editor/EditorPage.cs`), `src/RSipe.Client/Components/` (`ImportJobCards.razor`, `AiReasonText.cs`, `Tabs.razor`), `src/RSipe.Client/Services/` (`ImportApi.cs`, `ImportJobApi.cs`, `ImportJobPoller.cs`, `PhotoReading.cs`, `PhotoScript.cs`, `RecipeEditor.cs`), `src/RSipe.Client/wwwroot/js/photo.js`, `src/RSipe.Client/wwwroot/js/app.js`, `src/RSipe.App/wwwroot/service-worker.published.js`, `src/RSipe.Client/Resources/ImportStrings.resx`, `ImportStrings.nl.resx`
- `tests/RSipe.App.Tests/` (`MistralRecipeReaderTests`, `AiImportApiTests`, `ImportJobApiTests`, `ImportJobLoginTests`, `ImportJobMigrationTests`, `ImportJobPollerTests`, `ImportJobCardsSourceTests`, `ImportClientTests`, `Support/FakeRecipeReader.cs`, `Support/ImportJobKit.cs`), `tests/RSipe.Lib.Tests/Photos/ImportPhotosTests.cs`, `tests/RSipe.Lib.Tests/Import/RecipeTextParserTests.cs`, `tests/js/photo.test.mjs`, `tests/js/service-worker.test.mjs`
