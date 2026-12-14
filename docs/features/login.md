# Login

Invited people sign in with a 6-digit code from their mail, without a password, and stay signed in on that device for months. The admin invites people on the People page, and anyone can delete their own account. The login is off unless the setting `Login:Enabled` is on. `appsettings.Production.json` sets it, so it is on for rsipe.com, after the [go-live steps](#go-live-steps). Requirements: the login feature's R1 to R18.

## The switch

`Login:Enabled` is off unless set. `appsettings.Development.json`, `appsettings.Production.json` and the tests set it.

| | Login off | Login on |
|---|---|---|
| Login API (`/api/v1/auth/*`, `/api/v1/me`, `/api/v1/people`) | Does not exist: 404 (405 for any method other than GET, because the static files' catch-all route takes only GET and HEAD) | Mapped |
| Authentication | Production: no scheme, every member-only call answers 401. Development and Testing: only the [Development sign-in](recipes.md#development-sign-in) | The session scheme. In Development and Testing a call with the Development sign-in's cookie uses that scheme instead |
| Mail sender | None | SMTP when `Mail:Host` is set. Without it, Development and Testing write each mail to the log, code included; any other environment stops at start with a message that names the missing `Mail:*` settings |
| The app | "Sign-in is coming soon" on the start screen, no form | The sign-in form |

`LoginSetup.AddRSipeLogin` sets this up, and `MapLoginEndpoints` maps nothing while the switch is off.

## Sign-in

```mermaid
sequenceDiagram
    actor Mia
    participant App as App (Blazor)
    participant API as /api/v1/auth
    participant DB as SQLite
    participant Runner as Background runner
    participant Mail as SMTP (Migadu)
    Mia->>App: email address, Send code
    App->>API: POST /code {email, language}
    API->>API: limit per client address
    API->>DB: mails in the last 24 h < 10?
    API->>DB: codes of this address (hash): 1 a minute, 5 a day
    API->>DB: insert a code (hashes only), for any address
    API-->>App: 202 {id}, a random request id
    API->>Runner: queue: mail this code
    Runner->>DB: member, open invite, or the admin setting?
    Runner->>DB: count one mail
    Runner->>Mail: "482913 is your RSipe code" (one more try after a timeout)
    Note over Runner,API: when the mail failed: remember the id, in memory
    loop every 3 s, for 90 s, until it says failed
        App->>API: GET /code/{id}
        API-->>App: {failed: false}, or {failed: true}
    end
    Mia->>App: the code
    App->>API: POST /verify {email, code, language}
    API->>DB: newest code of the address
    API->>DB: UPDATE used WHERE not used (one call wins)
    API->>DB: the member, or a new one from the invite or the admin setting
    API->>DB: insert a session (token hash)
    API-->>App: 200 {id, name, email, role}, Set-Cookie __Host-rsipe-session
```

- **The answer is the same for every address.** Every request stores a code, for a member or not, and answers 202 with `{"id": …}`: 22 random URL-safe characters, new for each request. Only the background runner looks the address up, after the answer, so the answer time doesn't depend on it either. Only a member, an open invite or the address in `Login:AdminEmail` gets the mail.
- **The page learns that a mail failed by asking.** The runner sends the mail in the background, so the 202 can't say how it went. When the mail to a member, an open invite or the admin setting failed (after its retry), `FailedCodeMails` remembers the request id, in memory, for 10 minutes. A mail that is not sent because the day's mails ran out in the background is not reported: a burst of requests can pass the check at request time and use up the budget, so reporting it would let anyone test which of their addresses are members. `GET /api/v1/auth/code/{id}` answers `{"failed": true}` for such an id and `{"failed": false}` for every other: a mail that went, a request for a stranger's address, an id nobody knows, and an id after 10 minutes. So the answer, and its timing, show nothing about who is a member, except that the mail to a member failed. The ids are random and only a failure is stored, so the memory holds at most the failures of 10 minutes. A restart forgets them. The call is public, like the request. Decision: [Access and accounts](../decisions/20261206-access-and-accounts.md), question 10.
- **A code** has 6 digits from `RandomNumberGenerator`, works for 10 minutes, once, and only as the newest code of its address: a new code replaces the older one. The table keeps a SHA-256 of the address and a SHA-256 of the code, never the address or the code. With a million possible codes the hash only keeps the code out of plain sight: the protection is the 10 minutes and the 5 tries.
- **Every sign-in call uses up a try before the compare**, in one `UPDATE … SET Tries = Tries + 1 WHERE Tries < 5 AND UsedAt IS NULL AND ExpiresAt > now`. So calls at the same time can't compare more than 5 codes. A wrong code answers 400 `{"reason": "WrongCode", "triesLeft": 3}`. After 5 tries, after 10 minutes, or after it signed someone in, the answer is 400 `{"reason": "NewCodeNeeded", "triesLeft": 0}`. A stranger's address has a code row too, so its tries count and answer exactly like a member's.
- **A right code** is marked used in one `UPDATE … WHERE UsedAt IS NULL`, so of two calls with the same code only one signs in. A first sign-in through an invite creates the member with the invite's name and mail language, and closes the invite. The admin setting's address becomes a member with the role admin; the app never takes the role away.

## Sessions

- A session is 32 random bytes in base64url (43 characters). The browser keeps it in the cookie `__Host-rsipe-session`: `HttpOnly`, `Secure`, `SameSite=Strict`, `Path=/`, `Max-Age` 180 days. The `__Host-` prefix makes the browser refuse the cookie from another subdomain. The table keeps only its SHA-256.
- The same token works as `Authorization: Bearer`, for a future native app. The app hands out no token outside the cookie yet.
- A session ends 180 days after its last use. `SessionAuthenticationHandler` writes the last use, and the member's "last active", at most once a day, and then sets the cookie again with 180 new days. Each sign-in also deletes the sessions of anyone that ended, so a device that never comes back leaves no row.
- The browser sends the cookie with every file too (`Path=/`), but the handler looks the session up only for calls under `/api`.
- "Sign out" deletes this session; "Sign out on all devices" deletes all of the member's sessions at once. Both clear the cookie.
- The session holds a random token checked against the database, not a ticket the framework encrypts, so the app needs no Data Protection keys.

## Limits

| Limit | Kept in | Over it |
|---|---|---|
| Per address: a new code at most once a minute, and 5 a day | `SignInCodes`, by the address hash, so it holds for every address and survives a restart | 429 with `Retry-After` |
| Per client address: 10 code requests and 30 sign-in tries an hour | Memory (`RequestLimits`, a sliding window); a restart empties it | 429 with `Retry-After` |
| The whole app: 10 mails in any 24 hours, codes and invites together | `SentMails`, without addresses | 429 with `Retry-After`, checked before the address is looked at |

Migadu allows 20 mails a day for all of Roel's domains together, so RSipe keeps half. The client address is what Apache passes on: the server-wide `cloudflare-remoteip` setting makes Apache take the visitor's address from `CF-Connecting-IP`, Apache adds it to `X-Forwarded-For`, and the app uses the last entry ([go-live step 4](#go-live-steps)). An IPv6 address counts by its /64 network, because one connection usually gets a whole /64. `SignInOrchestrator` checks the limits, in the order of the table's last column: the client address, the app's mails, then the address.

## Deny by default

Every `/api` endpoint group carries `RequireMemberFilter` (401 without a member), except health, `POST /api/v1/auth/code`, `GET /api/v1/auth/code/{id}`, `POST /api/v1/auth/verify` and `POST /api/v1/client-errors` (see [Logging](logging.md#client-error-reports)), and the Development sign-in in Development and Testing. The People group also carries `RequireAdminFilter` (403 for a member). `SessionTests` calls every mapped `/api` endpoint without a session and expects 401 for all others, so a new endpoint without the filter fails the test. How calls from other sites are stopped (the cookie, JSON only, no CORS) is in [Security headers](security-headers.md#calls-from-other-sites).

## API

| Call | Answer |
|---|---|
| `POST /api/v1/auth/code` `{email, language}` | 202 with `{id}`, a random request id, for every address. 400 for no address, 429 over a limit |
| `GET /api/v1/auth/code/{id}` | 200 with `{failed}`: true only when the mail of that request failed in the last 10 minutes. Open to anyone |
| `POST /api/v1/auth/verify` `{email, code, language}` | 200 with `{id, name, email, role}` and the cookie; 400 with the reason and the tries left |
| `POST /api/v1/auth/sign-out` | 204; ends this session |
| `POST /api/v1/auth/sign-out-everywhere` | 204; ends all sessions of the member |
| `GET /api/v1/me` | 200 with `{id, name, email, role}` |
| `DELETE /api/v1/me` | 204; [leaving](#leaving) |
| `GET /api/v1/people` | Admin: the members, and the invites nobody signed in with yet |
| `POST /api/v1/people/invites` `{name, email, language}` | Admin: 201 with the invite, after the mail went out. 409 for a member's address or an open invite's; 429 when the day's mails are used up; 503 when the mail failed (the invite stays) |
| `POST /api/v1/people/invites/{id}/send` | Admin: mails the invite again |
| `DELETE /api/v1/people/invites/{id}` | Admin: withdraws the invite by deleting it, so its address gets no code from it and the name and address of someone who never joined are gone |
| `DELETE /api/v1/people/members/{id}` | Admin: removes a member, as [leaving](#leaving) does. 400 for the admin's own id |

The bodies are JSON (`RSipeJsonContext`), with the languages as `"Nl"` and `"En"` and the roles as `"Member"` and `"Admin"`. Times are UTC.

## Leaving

"Delete my account", and an admin's "Remove", do the same, in one transaction (`AccountOrchestrator.RemoveAsync`): the name and email address are cleared and `LeftAt` is set, and the row stays, so published recipes, and the variations the member added to other members' recipes, show "former member". All sessions end. The member's codes, invites (the one they joined with, and any with their address), [food rules](food-rules.md) (the rows, and the diet on the user), [pins and views](pins-and-views.md) and drafts are deleted; the database deletes a draft's lines, steps, variations and photo rows with it. It can't be undone: to come back, someone needs a new invite. The [nightly database copies](backups.md) keep the old name and email address for up to 30 days. A deleted draft's [photos](photos.md#security-and-privacy) stay as files for about 30 days on the server (longer when no row names any photo) and up to about 30 more in the home server's photo copy, or longer when the server has no photo left at all (see [Backups](backups.md#the-photos)).

## The app

```mermaid
stateDiagram-v2
    [*] --> FromDevice: first render, rsipe.account
    FromDevice --> SignedIn: GET /api/v1/me 200
    FromDevice --> SignedOut: 401
    FromDevice --> Off: 404
    SignedOut --> SignedIn: code verified
    SignedIn --> SignedOut: sign out, delete, or any 401
```

- `AccountStore` keeps the state in `localStorage` as plain text (`rsipe.account`): `off`, `out`, or `in`, the role and the name on three lines. `MainLayout` reads it before the first render, so the header's account button and the start screen are right at once, and asks `GET /api/v1/me` after it ([Fast start](../fast-start.md), rules 3 to 6). The email address stays in memory.
- Signed out, the start screen is the sign-in form: the address, then "Check your email" with the code field (`autocomplete="one-time-code"`, so a phone can offer the code from the mail), "Send a new code" with a countdown of a minute, and "Use another address". After a sign-in the app goes to the start screen. After each code request (the first, and each "Send a new code") the form asks `GET /api/v1/auth/code/{id}` every 3 s, for up to 90 s. When it says failed, an alert with an icon and `role="alert"` shows under the code field: the mail could not be sent, try "Send a new code" (its countdown stays, because the server's limit of one code a minute per address stays). The asking stops at a sign-in, at "Use another address", at a newer request and when the form closes. While the login is off it shows "Sign-in is coming soon".
- Any 401 forgets the member on the device: the start screen, the Find page (which then goes to the start screen), a recipe page, the shopping page, the import page, the food rules page, the contributed variation page and the editor then show the sign-in form, or "You are signed out".
- **Every end of a session forgets the member's data on the device,** through one method, `AccountStore.SignedOutAsync`: "Sign out", "Sign out on all devices", "Delete my account" and a 401 on any page (the top bar's check, the start screen, a recipe page and its pin and unpin calls, the editor's load, catalogue, save, photo, publish and delete calls, the import page's catalogue, grams-per-cup and link calls, the food rules page's load and save, the contributed variation page's load and save, the picker's remove, the Account page's list of variations, the people page and its invite actions, the delete page, the shopping page). A page that gets a 401 calls `AccountStore.SessionEndedAsync`, which runs it only when a member was signed in; the top bar's check at start runs it every time. It marks the recipe list kept on the device as signed out (`rsipe.recipes`, it holds draft names), closes the editor so its working copy is dropped, removes every [step timer](step-timers.md#keeping-timers-across-a-restart) (they hold recipe names), every place kept by [cooking mode](cooking-mode.md#the-place-is-kept) (they hold recipe ids) and the [shopping list](shopping-list.md#what-is-kept-on-the-device) (it holds recipe ids), and forgets the [search text, filters and results](search.md#what-the-user-sees) of the start screen and of the [Find page](search.md#find-recipes) (`RecipeSearchState` and `FindSearchState`, with the Find page's list), and forgets the member's [food rules](food-rules.md#on-the-device), before it tells the screens, so the sign-in form shows after the device forgot. The next member who signs in on the same tab sees none of it. What it does not forget is the browser's own HTTP cache of the [photos](photos.md#security-and-privacy), which a name that can't be guessed protects. An open editor page follows the account: it shows the sign-in form instead of the form the member typed in. `SessionEndTests` runs the method over a fake storage.
- The header shows the [shopping list](shopping-list.md) button (a list icon) and an account button on the right while someone is signed in, with an empty column on the left and "RSipe" centred between them. `/app/account` shows the name, email address and role, a "Food rules" card ([Food rules](food-rules.md)), a "Settings" card (the device's [language and theme](settings.md)), "People and invites" for the admin, "Sign out", "Sign out on all devices" and "Delete my account…", which opens `/app/account/delete` to confirm. The account, People and delete pages have a [back button](navigation.md#the-back-button) with the title in the same row ("‹ Recipes", "‹ Account" and "‹ Cancel"). Between "People and invites" and "Sign out" it lists "Your variations": the variations the member added to other members' recipes ([Contributed variations](contributed-variations.md#the-app)). Under "Delete my account" the page ends with a small centred link, "About this version" (`/app/about`, see [App start](app-start.md)).
- `/app/people` (admin only): invite with a name, an email address and the mail's language; the open invites with "Waiting", "Send again" and "Withdraw"; the members with when they were last active, and "Remove…", which asks first.
- Every text is in `Strings.resx` and `Strings.nl.resx`. Errors have an icon and `role="alert"`, so they don't rely on colour. The colours are the app's palette ([Theme](theme.md)).

## Mail

`IMailSender` is in `RSipe.Lib`. `RSipe.Providers.Email` sends with MailKit (Microsoft advises it over `SmtpClient` for new code): one connection per mail, TLS from the first byte (`SslOnConnect`, port 465 by default), a 12 s timeout for each step (MailKit applies it to the connect, and to each read and write), and the certificate checked as .NET does. Every mail goes out from `noreply | RSipe <Mail:From>`. `LoginMails` holds the two plain-text mails in Dutch and English:

- **The code**, in the app's language at the time of the request: "482913 is your RSipe code" / "482913 is je RSipe-code". The code is in the subject, so a phone's notification shows it; it is then also readable on a locked screen, for 10 minutes and once.
- **The invite**, in the language the admin picked, from the admin's name: it links to the site the admin used (on the server `https://rsipe.com`, because Apache keeps the host and sends `X-Forwarded-Proto`) and says to install the app first, then sign in. On an iPhone the installed app has its own cookies, apart from Safari.

```mermaid
flowchart TD
    A[Connect and log in] -->|worked| S[Send]
    A -->|timeout or network error, first try| W[Wait 1 s] --> A
    A -->|timeout or network error, second try| F[MailSendException]
    A -->|server refuses, TLS or login refused| F
    S -->|worked| D[Close the connection]
    S -->|any failure| F
```

- **One retry.** When the connect or the login fails with a timeout or a network error, `SmtpMailSender` waits 1 s and tries once more on a new connection. So a mail that can't connect fails after about 25 s (two times 12 s, and 1 s). That stays under Apache's `ProxyTimeout` of 30 s (`deploy/rsipe-com-ssl.conf`), which matters for an invite: it is mailed inside the admin's request, and Apache would cut a longer one before the app answers 503. A try that connects slowly and then times out at the login can take longer. MailKit reports a timeout during the TLS handshake as an `SslHandshakeException` with a `TimeoutException` inside, so the sender looks through the inner exceptions. A refusal by the server (`SmtpCommandException`), a failed protocol, an untrusted certificate or a refused login is not tried again.
- **No retry from the send on.** After the send started, the mail may have gone already, so a second try could deliver it twice. A failure while closing the connection after a good send is only logged.
- **Every failure it knows is a `MailSendException`** that names the step (`connect`, `login` or `send`) and the attempt, such as "The mail could not be sent: the connection timed out (step connect, attempt 2 of 2)." It holds no text of the server and no address: the server's own reply often names the address, and would put it in the log. Any other exception, such as the caller's own cancellation, goes on unchanged.
- **The budget counts one mail,** not one for each try: a retry happens before the mail is handed over (no `MAIL FROM` or `DATA` has gone), so it sends no mail. Whether Migadu counts a failed login or connect against its 20 a day is not checked.
- A failed mail is logged and does not stop the background runner. For an invite the admin gets 503 and can send it again. For a code the page shows the alert above. The cause of the timeouts on rsipe.com is not known; the logging below records the step and the time of each try.

## Data

```mermaid
erDiagram
    Users ||--o{ Sessions : "signed in on"
    Users ||--o{ Invites : "invited (InvitedById)"
    Users |o--o| Invites : "joined through (UserId)"
    Users ||--o{ Recipes : "wrote"
    Users {
        int Id
        string DisplayName "empty after leaving"
        string Email "normalized, unique where set"
        int Role "Member 0, Admin 1"
        int MailLanguage "En 0, Nl 1"
        int Diet "Vegan 1, Vegetarian 2; empty: none"
        datetime CreatedAt "empty for older users"
        datetime LastActiveAt
        datetime LeftAt
    }
    Invites {
        int Id
        string Name
        string Email "one open invite per address"
        int Language
        datetime CreatedAt
        datetime LastSentAt
    }
    SignInCodes {
        int Id
        string EmailHash "SHA-256 of the address"
        string CodeHash "SHA-256"
        datetime CreatedAt
        datetime ExpiresAt
        int Tries "the right one included"
        datetime UsedAt
    }
    Sessions {
        int Id
        string TokenHash "SHA-256, unique"
        datetime CreatedAt
        datetime LastUsedAt
    }
    SentMails {
        int Id
        int Kind "SignInCode 0, Invite 1"
        datetime SentAt
    }
```

The migration `AddLogin` only adds columns (each nullable or with a constant default) and tables, so the release before it runs on the new schema. A code request deletes code rows older than a day: they count for no limit and work no more. A withdrawn invite is deleted, and so are a member's invites when they leave.

## Logging

Through `ILogger`, with ids only: a code asked, mailed (to a user id, an invite id or the admin setting) or not mailed, a wrong code with the tries left, a code locked, a sign-in with its session id, a sign-out, a sign-out on all devices, an account deleted or removed, an invite added, mailed or withdrawn, and each refusal over a limit. The mail sender logs a warning for each failed try with the step, the try, the milliseconds it took, the exception type, the type of the innermost exception and the socket error when there is one (`Mail attempt 1 of 2 failed at the connect step after 12027 ms: the connection timed out (SslHandshakeException, innermost TaskCanceledException, socket error none)`), which tells a DNS failure, a TCP timeout and a TLS stall apart, and an information line for each mail that went, with the try it went on and the milliseconds of the connect, login and send steps. Never an address, a code, a token or a request id; `LoginLogTests` searches every log line of a whole flow, with a failing mail in it, for them, and `SmtpMailSenderTests` searches the sender's own lines for the address. The span of a mail check call shows the route `/api/v1/auth/code/{id}`, not the id (`TelemetryTests`). The Development mail sender is the one exception: it writes the whole mail to the log, and only Development and Testing have it.

## Settings

| Setting | Where | What it does |
|---|---|---|
| `Login:Enabled` | `appsettings.Development.json`, `appsettings.Production.json`, the tests | The [switch](#the-switch); off unless set |
| `Login:AdminEmail`, `Login:AdminName` | Development: `admin@example.com`, `Admin`. Server: `/etc/rsipe-com/app.env` as `Login__AdminEmail` and `Login__AdminName`, never in git | This address signs in without an invite and is the admin |
| `Mail:Host`, `Mail:Port` (465), `Mail:User`, `Mail:Password`, `Mail:From` | Server: `/etc/rsipe-com/app.env` as `Mail__Host` and so on | SMTP; with the login on outside Development and Testing, a missing one stops the app at start |

## Go-live steps

rsipe.com went live with these steps, in this order. Step 7 is the check after the deploy:

1. The [nightly backups](backups.md) run first: from then on `rsipe.db` holds real people's data.
2. Migadu: a sender address on rsipe.com, and its SMTP password in `/etc/rsipe-com/app.env`.
3. Cloudflare DNS: Migadu's verification TXT, MX, SPF, DKIM and DMARC records for rsipe.com.
4. Apache: `RemoteIPHeader CF-Connecting-IP` with Cloudflare's ranges as trusted proxies, so the per-client limits see the visitor. It is server-wide, in `/etc/apache2/conf-available/cloudflare-remoteip.conf`, and not in this repo. The monthly range check, `deploy/tests/check-cloudflare-ips.sh`, reads only the `Require expr` lines of the website file, so it does not compare these trusted ranges.
5. `app.env`: `Login__AdminEmail`, `Login__AdminName`, and the `Mail__*` settings.
6. `Login:Enabled` set in `appsettings.Production.json`.
7. Check: a code mail reaches a Gmail and an Outlook address and passes SPF, DKIM and DMARC.

## Tests

- `SignInTests` (codes, sign-in, limits), `SessionTests` (sessions, deny by default, calls from other sites), `PeopleTests` (invites, leaving, removing), `SessionEndTests` (what the device forgets at a session end), `LoginSwitchTests` (the switch, the start check, the migration against the model), `LoginLogTests` (the log), `LoginPartsTests` (code and token, mail texts, `RequestLimits`, addresses), `SmtpMailSenderTests` (the retry, no retry after a refusal or from the send on, the messages, and the real MailKit client against a local server that never answers).
- Every `AppFactory` keeps a copy of every log line (`LogCapture`). `AppFactory { LoginEnabled = true }` also switches the login on with a test clock (`TestClock`), a fake mail sender that keeps every mail (`FakeMailSender`), and a client address per test client (`TestClientAddress`).

## Files

- `src/RSipe.App/Login/`, `src/RSipe.App/Security/RequireAdminFilter.cs`, `src/RSipe.App/Security/JsonOnlyFilter.cs`, `src/RSipe.App/Security/DevelopmentSignIn.cs`, `src/RSipe.App/Hosting/JsonBody.cs`, `src/RSipe.App/Program.cs`, `src/RSipe.App/appsettings.Development.json`, `src/RSipe.App/appsettings.Production.json`
- `src/RSipe.Providers.Email/`
- `src/RSipe.Lib/Accounts/`, `src/RSipe.Lib/Mail/`, `src/RSipe.Lib/Text/RandomName.cs` (the request id), `src/RSipe.Lib/RSipeJsonContext.cs`
- `src/RSipe.DAL/Entities/User.cs`, `Invite.cs`, `SignInCode.cs`, `Session.cs`, `SentMail.cs` and `SentMailKind.cs` in `src/RSipe.DAL/Entities/`, `src/RSipe.DAL/RSipeDbContext.cs`, `src/RSipe.DAL/Migrations/20261208104203_AddLogin.cs`
- `src/RSipe.Client/Services/AccountStore.cs`, `AccountState.cs`, `AccountApi.cs` and `ApiCall.cs` in `src/RSipe.Client/Services/`, `src/RSipe.Client/Components/SignInForm.razor`, `src/RSipe.Client/Components/SignedOutNotice.razor`, `src/RSipe.Client/Components/AccountText.cs`, `src/RSipe.Client/Layout/AccountButton.razor`, `src/RSipe.Client/Layout/MainLayout.razor`, `src/RSipe.Client/Pages/AccountPage.razor`, `src/RSipe.Client/Pages/DeleteAccount.razor`, `src/RSipe.Client/Pages/People.razor`
- `tests/RSipe.App.Tests/SmtpMailSenderTests.cs`, `SignInTests.cs`, `SessionEndTests.cs`, `SessionTests.cs`, `PeopleTests.cs`, `LoginSwitchTests.cs`, `LoginLogTests.cs`, `LoginPartsTests.cs` and `Support/` in `tests/RSipe.App.Tests/`
