# Share links

A member can share a published recipe with anyone: one read-only link per recipe, made from the recipe page's Share action. It is a More menu row on a phone and a direct button on a wide screen. The link opens a light page at `rsipe.com/r/{code}` that needs no account, no app and no script, and shows a preview in chat apps. Requirements: the share links feature's R1 to R14.

## What the user sees

### The share panel

Every member sees Share on a published recipe. On a phone it is the first row of the [More menu](recipe-page.md#the-more-menu); a wide screen shows it as a [direct action button](recipe-page.md#direct-actions-on-a-wide-screen). A draft has none. It opens a panel, one of the app's [sheets](sheets.md): at the bottom of a phone, a card in the middle from 600 px. The panel is a native `<dialog>` opened with `showModal()`, so the browser keeps the focus inside, closes it on Escape, and returns the focus to the element that had it when it opened. On a phone the page first closes the menu and puts the focus on the More button, so the focus returns there. On a wide screen it returns to the direct Share button. While the panel is open, the page behind it does not scroll. It grows from 96% with a fade (200 ms) and its backdrop fades in; closing is at once ([Motion](motion.md)).

```mermaid
block-beta
    columns 2
    title["Share this recipe"] close["✕"]
    intro["Anyone with this link can read the recipe, without an account.   (i)"]:2
    link["https://rsipe.com/r/…"]:2
    send["Share"] copy["Copy"]
    author["Show the author's name (switch)"]:2
    renew["New link"] stop["Stop sharing"]
    status["Link copied."]:2
```

- **Loading:** three grey lines ([Loading](loading.md)), with a status text for a screen reader.
- **Load failed:** a warning, announced as an alert, and "Try again". After the retry the focus goes to the link, to "Make a link", or back to "Try again" when the load fails again.
- **No link yet:** the intro, the author switch (on) and "Make a link". The intro is short; an (i) beside it adds that search engines skip the page and that sharing can be stopped at any time ([Short texts and the info button](info-button.md)).
- **A link:** the link in a read-only field, "Share" and "Copy", the switch, "New link" and "Stop sharing".
- **Share** shows only where the browser has the Web Share API (`navigator.share`). It opens the system share sheet. Cancelling the sheet is not an error. The [shopping list](shopping-list.md) opens the same sheet with text instead of a link (`BrowserShare.SendTextAsync`, `rsipe.share.sendText`). **Copy** uses the clipboard; where the browser refuses, the panel selects the link so the user can copy it, and says it couldn't copy.
- **The switch** names the recipe's author on the shared page. It is on for a new link and saved at once on a link that exists; a failed save puts it back. It is hidden when the author has left, because the page then names nobody.
- **New link** and **Stop sharing** ask first, in the panel. The focus moves to the question, and Close puts it back on the button.
- A call that answers 401 closes the panel, and the page shows the sign-in form ([Accounts](accounts.md)).
- A line under the buttons has `role="status"`, so a screen reader announces "Link copied.", "New link made. The old link no longer works." and the like.

Any member can make, change, renew or stop the link of any published recipe, as any member can read it. One recipe has one link: making it again returns the same link.

### The shared page, `/r/{code}`

A light page of the recipe: the name, the dish photo (else the box photo) under it, the source badge with the box photo after it (only when the dish photo is on top), for a [copy](copy-a-recipe.md) "Based on {name}" as a pill to the original in the app (text when it was deleted, never with its author's name), the description, the type, time, [season](seasons.md), style, spice and yield tiles, the diet and allergen row ([Diet and allergen icons](diet-and-allergen-icons.md)), the nutrition of one portion with its values open and the note and NEVO source behind an (i) ([Nutrition](nutrition.md); worked out by the same code as the app's block), the ingredients with their sections, and the steps in the recipe's layout. The author's name shows when the switch is on. It has no scaling, no timers and no cooking mode. A recipe's [variations](variations.md) are not loaded for it, so readers see the original ingredients and steps.

- **Language:** Dutch for a browser that prefers Dutch, else English, as on the [landing page](languages.md#on-the-landing-page). The words come from `SharePageText` and match the app's resource files, which `ShareStyleTests` checks. The types, seasons, yield and amount texts are built by `RecipeWords` in `RSipe.Lib`, the same code as the app. When the recipe shows in its other language, the lines' names and units are in the recipe's ([Translations](translations.md#ingredient-lines)).
- **Colours:** `css/share.css` has the app's light palette and, under `prefers-color-scheme: dark`, the dark one. `ShareStyleTests` checks the values against [the app's palettes](palettes.md#colours). On screen the tiles, chips, pills and (i) have the app's soft style without edges, and the name "RSipe" is blue, as in the app's top bar; on paper the thin edges stay, because a print drops fills.
- **Width:** the content is a 42rem column in the window's middle (40rem of text with its padding). On a wider window the header's logo lines up with the left edge of the 40rem of text, as the app's top bar does ([Wide layout](wide-layout.md)); on a phone and on paper nothing changes.
- **No script and no inline style.** The page loads `/css/share.css`, `/app/icons/rsipe-logo-192.png` (the favicon and the decorative logo left of "RSipe") and the recipe's photos from `/r/{code}/photo/…`, and nothing else. The source badge links to the website or product page, only for an `http` or `https` link; a copy's "Based on" pill links to `/app/recipes/{id}`; the nutrition block links the licence of NEVO's values, the credit of a box photo from Open Food Facts links to that site and to the photo's licence (CC BY-SA), and a translated recipe links to its original and back.
- **A stopped, renewed or unknown code** shows the same short page, with status 404: nobody can tell a stopped link from a wrong one.

### What a chat app shows

The page has `og:title`, `og:description` (the recipe's description cut to 200 characters, or without one the type, time and yield), `og:image` (the dish photo, else the box photo, else the app icon, `/img/rsipe-logo-512.png`), `og:url`, `og:type`, `og:site_name` and `twitter:card` (`summary_large_image` when the recipe has a photo, else `summary`). Without a photo the preview shows RSipe's name and icon, with the recipe's name.

```mermaid
sequenceDiagram
    actor Cook
    participant Chat as Chat app
    participant Bot as Chat app's server
    participant App as RSipe /r/{code}
    Cook->>Chat: Pastes the link
    Chat->>Bot: Asks for a preview
    Bot->>App: HEAD or GET /r/{code}
    App-->>Bot: HTML with og: tags, Cache-Control no-store
    Bot->>App: GET the og:image: the photo, else /img/rsipe-logo-512.png
    App-->>Bot: The image
    Bot-->>Chat: Title, description, image
    Chat-->>Cook: Preview card
```

The preview fetch counts against the limits below, like any visit.

## How it works

### Data

A `ShareLinks` table (migration `20261209214042_AddShareLinks`, additive): `Id`, `RecipeId`, `Code`, `ShowAuthor`, `CreatedAt` and `CreatedById`.

- The code is 128 random bits from `RandomNumberGenerator`, written as 22 base64url characters. It is stored as it is; the code is the secret of the link, and the table sits behind the same backups and rules as the recipes.
- A unique index on `Code`, and a unique index on `RecipeId`: a recipe has at most one link. Two members who make a link at once get the same one: one process writes the database, and `ShareOrchestrator` makes one link at a time in it, so the second finds the first link. The unique index guarantees the one link.
- Deleting a recipe deletes its link (cascade). `CreatedById` restricts: a member with a link can't be deleted by accident.
- A new link, or a renewed one, takes the new code, the time and the member who did it. Stopping deletes the row.

### API

| Call | Answer |
|---|---|
| `GET /api/v1/recipes/{id}/share` | The link: 200 with `{url, showAuthor}`, or 404 when there is none, or no such recipe, or someone else's draft |
| `POST /api/v1/recipes/{id}/share` | Makes the link from `{showAuthor}`: 201 when new, 200 with the existing one, 409 for the caller's own draft (404 for an invisible one) |
| `PUT /api/v1/recipes/{id}/share` | Sets `{showAuthor}`: 200 with the link, 404 when there is none |
| `POST /api/v1/recipes/{id}/share/renew` | A new code; the old link answers 404 at once: 200 with the link, or 404 when there is none |
| `DELETE /api/v1/recipes/{id}/share` | Stops sharing: 204, also when there was no link |
| `GET` or `HEAD /r/{code}` | The shared page: 200, 404 or 429 |
| `GET` or `HEAD /r/{code}/photo/{name}` and `…/small` | A photo of the shared recipe: 200 with the JPEG, 404 or 429. Only for a published recipe with a running link, and only the recipe's current photo names. See [Photos](photos.md#security-and-privacy) |

`RequireMemberFilter` guards the member calls and `JsonOnlyFilter` the body (see [Security headers](security-headers.md#calls-from-other-sites)). `ShareEndpoints` reads the request and turns the outcome of `ShareOrchestrator` into a status code. The public page's limits are kept in `ShareOrchestrator` too. The URL in an answer is built from the request's host and scheme, so it is `https://rsipe.com/r/{code}` on the server.

### Translated recipes

A visitor whose browser prefers the other language than the recipe's gets the machine translation, with a line "Machine translated" ("Machine translated, improved by a member" when a member [corrected a text](translation-corrections.md), with no name) and a link "Show original" (`?original=1`); the original view says "Original text" with a link "Show translation". `ShareEndpoints` reads the browser's language and `?original=1`, and `ShareOrchestrator` adds the translated copies (`RecipeDetails.Translated`) to the recipe `SharePageRenderer` draws. The page stays free of script. See [Translations](translations.md).

### Limits

The public page needs no login, so it has limits of its own (`RequestLimits`, the same in-memory counter [Login](login.md#limits) uses, per client key):

- 120 pages an hour per client key. A photo of the page counts as a page too, so a page with two photos costs 3 of the 120: about 40 views an hour.
- 20 unknown or stopped codes an hour per client key. A guess costs one try, and so does a wrong photo name on a working code; the count is checked before the lookup, so a client over it learns nothing more.

A client over a limit gets 429 with `Retry-After` and a short page (a photo request gets the status and the header only). Every public answer has `Cache-Control: no-store`, so a stopped link is gone from every cache at once, and `X-Robots-Tag: noindex` plus `<meta name="robots" content="noindex">` keep it out of search engines.

`AddRSipeRequestLimits` (in `Hosting/`, called from `Program.cs`) registers `RequestLimits` and the clock whatever the login switch says, because the public page needs them. The client key, the site's own address and the `Retry-After` header come from `RequestInfo`, also in `Hosting/`.

The client key is the address that Apache passes on. Apache takes the visitor's address from `CF-Connecting-IP` ([go-live step 4](login.md#go-live-steps)), so each visitor has their own hourly limits.

### Logs and traces

The code is the secret, so it is kept out of telemetry (see [Logging](logging.md#what-is-never-sent)): the share logs name the recipe id and the action, never the code or the address, and the public page logs only that a code was unknown or a limit was reached. The span of a request to `/r/{code}` gets the tag `url.path` set to `/r/{code}`, and one for a photo of the page to `/r/{code}/photo/{name}` (with `/small` for the small file), by `EnrichWithHttpRequest` in `TelemetryExtensions` (the paths are in `SecretPaths`). `ShareLogTests` checks the logs and the span.

The app's access log is not in this: Apache's own log holds the path of every request, code included. That is accepted while only root and the site's user can read that log ([record 11 of Logging and monitoring](../decisions/20261207-logging-and-monitoring.md#11-do-share-codes-stay-in-apaches-access-log)).

### Page policy

`/r/` gets the policy of every other path (`style-src 'self'`, no script), see [Security headers](security-headers.md#the-three-content-security-policies). The page needs nothing more.

## Files

- `src/RSipe.DAL/Entities/ShareLink.cs`, `src/RSipe.DAL/RSipeDbContext.cs`, `src/RSipe.DAL/Migrations/20261209214042_AddShareLinks.cs`
- `src/RSipe.Lib/Sharing/`, `src/RSipe.Lib/Text/TextCut.cs` (the preview cut), `src/RSipe.Lib/RSipeJsonContext.cs`
- The photos on the page have their own files, listed in [Photos](photos.md#files).
- `src/RSipe.App/Sharing/` (`ShareEndpoints`, `ShareOrchestrator`, `SharePageRenderer`, `SharePageText`), `src/RSipe.Lib/Recipes/RecipeWords.cs` (the types, seasons, yield and amount texts the page shares with the app), `src/RSipe.Lib/Recipes/RecipeLabels.cs` and `LabelIcons.cs` (the diet and allergen row, shared with the app), `src/RSipe.Lib/Text/RandomName.cs` (the code's generator and shape check), `src/RSipe.App/Hosting/RequestLimits.cs`, `src/RSipe.App/Hosting/RequestLimitsExtensions.cs` (the registration, with the login off too), `src/RSipe.App/Hosting/RequestInfo.cs` (`SiteUrl`, `ClientKey`, `SetRetryAfter`), `src/RSipe.App/Recipes/RecipeVisibility.cs` (`Visible`, `WithDetails`: who sees which recipe), `src/RSipe.App/Recipes/RecipeMapping.cs` (`ToDetails`), `src/RSipe.Lib/Recipes/SourceLabel.cs` (the badge text), `src/RSipe.App/Hosting/LandingPageExtensions.cs` (the language), `src/RSipe.App/Telemetry/TelemetryExtensions.cs`, `src/RSipe.App/wwwroot/css/share.css`
- `src/RSipe.Client/Components/ShareDialog.razor`, `src/RSipe.Client/Pages/RecipePage.razor`, `src/RSipe.Client/Pages/RecipePage.Actions.cs` (`OpenShareAsync`), `src/RSipe.Client/Services/BrowserDialog.cs` (the modal dialog), `src/RSipe.Client/Services/BrowserShare.cs` (share and copy), `src/RSipe.Client/Services/RecipeApi.cs`, `src/RSipe.Client/wwwroot/js/app.js` (`rsipe.dialog`, `rsipe.share`), `src/RSipe.Client/wwwroot/css/share-dialog-and-recipe-list.css` (the "share panel" block)
- `tests/RSipe.App.Tests/ShareApiTests.cs`, `SharePageTests.cs`, `SharePageHeadTests.cs`, `SharePageLabelsAndLanguageTests.cs`, `SharePageNutritionTests.cs`, `Support/SharePageBase.cs`, `ShareLimitTests.cs`, `ShareLogTests.cs`, `ShareStyleTests.cs`, `Support/ShareKit.cs`, `Support/Repository.cs`, `tests/RSipe.Lib.Tests/Text/TextCutTests.cs`, `tests/RSipe.Lib.Tests/Text/RandomNameTests.cs` (the code's generator and shape check), `tests/RSipe.Lib.Tests/Recipes/SourceLabelTests.cs`, `tests/RSipe.Lib.Tests/Recipes/RecipeWordsTests.cs`, `tests/js/app-share.test.mjs`, `tests/RSipe.App.Tests/UiTextTests.cs` (Share without dots)
