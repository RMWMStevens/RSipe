# Login

Invited people sign in with a 6-digit code from their mail, without a password, and stay signed in on that device for up to a year. The admin invites people on the People page, and anyone can delete their own account. The login is off unless the setting `Login:Enabled` is on. `appsettings.Production.json` sets it, so it is on for rsipe.com, after the [go-live steps](#go-live-steps). Requirements: the login feature's R1 to R18.

The People page, leaving and the app side are in [Accounts](accounts.md); the mails and the mail sender in [Login mail](mail.md).

## The switch

`Login:Enabled` is off unless set. `appsettings.Development.json`, `appsettings.Production.json` and the tests set it.

| | Login off | Login on |
|---|---|---|
| Login API (`/api/v1/auth/*`, `/api/v1/me`, `/api/v1/people`) | Does not exist: 404 (405 for any method other than GET, because the static files' catch-all route takes only GET and HEAD) | Mapped |
| Authentication | Production: no scheme, every member-only call answers 401. Development and Testing: only the [Development sign-in](recipe-data.md#development-sign-in) | The session scheme. In Development and Testing a call with the Development sign-in's cookie uses that scheme instead |
| Mail sender | None | SMTP when `Mail:Host` is set. Without it, Development and Testing write each mail to the log, code included; any other environment stops at start with a message that names the missing `Mail:*` settings |
| The app | "Sign-in is coming soon" on the start screen, no form | The sign-in form |

`LoginSetup.AddRSipeLogin` sets this up, and `MapLoginEndpoints` maps nothing while the switch is off. A [published build](recipe-data.md#development-sign-in) holds no Development sign-in and no sender that writes mails to the log, whatever its environment.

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
    App->>API: POST /code {email, language, failedRequestId?}
    API->>API: limit per client address
    API->>DB: mails in the last 24 h under 8 (6 after 2 codes)?
    API->>DB: codes of this address (hash): 1 a minute, 5 a day
    API->>DB: insert a code (hashes only), for any address
    API-->>App: 202 {id}, a random request id
    API->>Runner: queue: mail this code
    Runner->>DB: member, open invite, or the admin setting?
    Runner->>DB: count one mail
    Runner->>Mail: "482913 is your RSipe code" (one more try after a timeout)
    Note over Runner,API: when the mail failed: remember the id and its code, in memory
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
    API-->>App: 200 {id, name, email, role, invitations}, Set-Cookie __Host-rsipe-session
```

- **The answer is the same for every address, with one exception at the [mail limit](#limits).** Every request stores a code, for a member or not, and answers 202 with `{"id": …}`: 22 random URL-safe characters, new for each request. Only the background runner looks the address up, after the answer, so the answer time doesn't depend on it either. Only a member, an open invite that has not expired or the address in `Login:AdminEmail` gets the mail.
- **The page learns that a mail failed by asking.** The runner sends the mail in the background, so the 202 can't say how it went. When the mail to a member, an open invite or the admin setting failed (after its retry), `FailedCodeMails` remembers the request id, in memory, for 10 minutes. A mail that is not sent because the background finds the [mail limit](#limits) reached is not reported: a burst of requests can pass the check at request time and use up the budget, so reporting it would let anyone test which of their addresses are members. `GET /api/v1/auth/code/{id}` answers `{"failed": true}` for such an id and `{"failed": false}` for every other: a mail that went, a request for a stranger's address, an id nobody knows, and an id after 10 minutes. So these answers, and their timing, show nothing about who is a member, except that the mail to a member failed. The ids are random and only a failure is stored, so the memory holds at most the failures of 10 minutes. A restart forgets them. The call is public, like the request. Decision: [record 10 of Access and accounts](../decisions/20261206-access-and-accounts.md#10-how-does-the-sign-in-page-learn-that-the-code-mail-could-not-be-sent).
- **A code** has 6 digits from `RandomNumberGenerator`, works for 10 minutes, once, and only as the newest code of its address: a new code replaces the older one. The table keeps a SHA-256 of the address and a SHA-256 of the code, never the address or the code. With a million possible codes the hash only keeps the code out of plain sight: the protection is the 10 minutes and the 5 tries.
- **Every sign-in call uses up a try before the compare**, in one `UPDATE … SET Tries = Tries + 1 WHERE Tries < 5 AND UsedAt IS NULL AND ExpiresAt > now`. So calls at the same time can't compare more than 5 codes. A wrong code answers 400 `{"reason": "WrongCode", "triesLeft": 3}`. After 5 tries, after 10 minutes, or after it signed someone in, the answer is 400 `{"reason": "NewCodeNeeded", "triesLeft": 0}`. A stranger's address has a code row too, so its tries count and answer exactly like a member's.
- **A right code** is marked used in one `UPDATE … WHERE UsedAt IS NULL`, so of two calls with the same code only one signs in. A first sign-in through an invite creates the member with the invite's name and mail language, and closes the invite. The admin setting's address becomes a member with the role admin.
- **An invite works for 30 days** after its last mail, or after it was made when no mail went out (`InviteRules`). After that it gives no code and no member until the admin sends it again.
- **The role admin follows `Login:AdminEmail`.** At each start with the login on, `AdminRoleSync` gives it to the member with that address and takes it from every other member with an address. An empty setting changes nothing and logs a warning.

## Sessions

- A session is 32 random bytes in base64url (43 characters). The browser keeps it in the cookie `__Host-rsipe-session`: `HttpOnly`, `Secure`, `SameSite=Strict`, `Path=/`, `Max-Age` 180 days. The `__Host-` prefix makes the browser refuse the cookie from another subdomain. The table keeps only its SHA-256.
- The same token works as `Authorization: Bearer`, for a future native app. The app hands out no token outside the cookie yet.
- A session ends 180 days after its last use, and one year after the sign-in that made it, whichever comes first ([record 20 of Access and accounts](../decisions/20261206-access-and-accounts.md#20-does-a-sign-in-get-a-maximum-age)). The handler, the push senders and the clean-up share that rule (`SessionAge`). `SessionAuthenticationHandler` writes the last use, and the member's "last active", at most once a day, and then sets the cookie again with 180 new days. Each sign-in also deletes the sessions of anyone that ended, so a device that never comes back leaves no row.
- A sign-in ends the session the browser had, so a shared device leaves no session of the last member behind.
- The browser sends the cookie with every file too (`Path=/`), but the handler looks the session up only for calls under `/api`.
- "Sign out" deletes this session; "Sign out on all devices" deletes all of the member's sessions at once. Both clear the cookie and, as leaving does, answer with `Clear-Site-Data: "cache"`, which has the browser drop its own cache of the site, with the viewed photos. A device without a connection keeps its recipe copies until it connects again: its next call gets a 401, and then the app [forgets the member](accounts.md#the-app).
- The session holds a random token checked against the database, not a ticket the framework encrypts, so the app needs no Data Protection keys.

## Limits

| Limit | Kept in | Over it |
|---|---|---|
| Per address: a new code at most once a minute ([not after a failed mail](#after-a-failed-mail)), and 5 a day | `SignInCodes`, by the address hash, so it holds for every address and survives a restart | 429 with `Retry-After` |
| Per client address: 6 code requests in 24 hours and 30 sign-in tries an hour | Memory (`RequestLimits` in `Hosting/`, a sliding window); a restart empties it | 429 with `Retry-After` |
| The whole app: 10 mails in any 24 hours, codes, invites and [join request lists](join-requests.md#telling-the-admin) together. Codes stop at 8 mails, and at 6 for an address that asked 2 or more codes in 24 hours. Invites stop at 10, lists at 5 | `SentMails`, without addresses | 429 with `Retry-After`, checked before the member is looked up |

Migadu allows 20 mails a day for all of Roel's domains together, so RSipe keeps half. Codes stop earlier (`MailBudget`), so requests from outside can't use up the mails for invites, or one address the mails of the others. The client address is what Apache passes on: the server-wide `cloudflare-remoteip` setting makes Apache take the visitor's address from `CF-Connecting-IP`, Apache adds it to `X-Forwarded-For`, and the app uses the last entry ([go-live step 4](#go-live-steps)). An IPv6 address counts by its /64 network, because one connection usually gets a whole /64. `SignInOrchestrator` checks the limits, in the order of the table's last column: the client address, the app's mails, then the address.

**A used-up mail limit can show whether an address is a member.** Only a code that is mailed counts toward it, and a stranger's code is not mailed. So someone who fills the limit to one short, asks a code for an address and then asks one more can learn from a 429 that the first one was mailed: a member, an open invite or the admin. A full fix would let an outsider block everyone's codes more easily, so this stays.

### After a failed mail

After a failed mail, a new code need not wait the minute. The app sends that request's id as `failedRequestId`, and the server skips the wait only when the failed mail's code is the newest code of the address in the request. So one failure frees one new code, an id frees nothing for another address, and the daily limits stay. Only someone who holds the id of a failed request can use it, and that id already [answers "failed"](#sign-in), so this shows nobody new who is a member.

## Deny by default

Every `/api` endpoint group carries `RequireMemberFilter` (401 without a member), except health, `POST /api/v1/auth/code`, `GET /api/v1/auth/code/{id}`, `POST /api/v1/auth/verify`, `POST /api/v1/join-requests` ([join requests](join-requests.md#the-call)) and `POST /api/v1/client-errors` (see [Client error reports](client-errors.md#what-the-endpoint-answers)), and the Development sign-in in Development and Testing. The People group, the admin's ingredient calls and the swaps' changing calls also carry `RequireAdminFilter` (403 for a member). `SessionTests` calls every mapped `/api` endpoint without a session and expects 401 for all others, so a new endpoint without the filter fails the test. How calls from other sites are stopped (the cookie, JSON only, no CORS) is in [Security headers](security-headers.md#calls-from-other-sites).

## API

| Call | Answer |
|---|---|
| `POST /api/v1/auth/code` `{email, language, failedRequestId?}` | 202 with `{id}`, a random request id, for every address. 400 for no address, 429 over a limit |
| `GET /api/v1/auth/code/{id}` | 200 with `{failed}`: true only when the mail of that request failed in the last 10 minutes. Open to anyone |
| `POST /api/v1/auth/verify` `{email, code, language}` | 200 with `{id, name, email, role, invitations, joinRequests}` and the cookie; 400 with the reason and the tries left |
| `POST /api/v1/auth/sign-out` | 204; ends this session |
| `POST /api/v1/auth/sign-out-everywhere` | 204; ends all sessions of the member |
| `GET /api/v1/me` | 200 with `{id, name, email, role, invitations, joinRequests}` |
| `DELETE /api/v1/me` | 204; [leaving](accounts.md#leaving) |
| `GET /api/v1/people` | Admin: the members, the invites nobody signed in with yet, and the [join requests](join-requests.md#the-admins-answer) |
| `POST /api/v1/people/requests/{id}/approve`, `DELETE /api/v1/people/requests/{id}` | Admin: answers a [join request](join-requests.md#the-admins-answer) |
| `POST /api/v1/people/invites` `{name, email, language}` | Admin: 201 with the invite, after the mail went out. 409 for a member's address or an open invite's; 429 when the day's mails are used up; 503 when the mail failed (the invite stays) |
| `POST /api/v1/people/invites/{id}/send` | Admin: mails the invite again |
| `DELETE /api/v1/people/invites/{id}` | Admin: withdraws the invite by deleting it, so its address gets no code from it and the name and address of someone who never joined are gone |
| `DELETE /api/v1/people/members/{id}` | Admin: removes a member, as [leaving](accounts.md#leaving) does. 400 for the admin's own id |

The bodies are JSON (`RSipeJsonContext`), with the languages as `"Nl"` and `"En"` and the roles as `"Member"` and `"Admin"`. Times are UTC.

## Logging

Through `ILogger`, with ids only: a code asked, mailed (to a user id, an invite id or the admin setting) or not mailed, a wrong code with the tries left, a code locked, a sign-in with its session id, a sign-out, a sign-out on all devices, an account deleted or removed, an invite added, mailed or withdrawn, and each refusal over a limit. The mail sender logs a warning for each failed try with the step, the try, the milliseconds it took, the IP it connected to, the exception type, the type of the innermost exception, the socket error when there is one and the certificate errors (`Mail attempt 1 of 2 failed at the connect step after 12027 ms (IP 2001:db8::1): the connection timed out (SslHandshakeException, innermost TaskCanceledException, socket error none); certificate errors none`), which tells a DNS failure, a TCP timeout, a TLS stall and a refused certificate apart. Each address that failed or stayed silent gets one warning line of its own, with its IP, the milliseconds and, when it failed, the socket error (`Mail attempt 1 of 2: the address 2001:db8::1 did not answer within 2000 ms`), and an information line for each mail that went gives the try and the milliseconds of the lookup, the connect (with the IP that worked), the TLS handshake with the greeting, the login and the send. Never a member's address, a code, a token or a request id; the mail server's own IP addresses are public and belong to no person, and they are what tells which address hung. `LoginLogTests` searches every log line of a whole flow, with a failing mail in it, for them, and `SmtpMailSenderTests` searches the sender's own lines for the address. The span of a mail check call shows the route `/api/v1/auth/code/{id}`, not the id (`TelemetryTests`). The Development mail sender is the one exception: it writes the whole mail to the log, and only Development and Testing have it.

## Settings

| Setting | Where | What it does |
|---|---|---|
| `Login:Enabled` | `appsettings.Development.json`, `appsettings.Production.json`, the tests | The [switch](#the-switch); off unless set |
| `Login:AdminEmail`, `Login:AdminName` | Development: `admin@example.com`, `Admin`. Server: `/etc/rsipe-com/app.env` as `Login__AdminEmail` and `Login__AdminName`, never in git | This address signs in without an invite and is the admin. The [role follows it](#sign-in) at each start |
| `Mail:Host`, `Mail:Port` (465), `Mail:User`, `Mail:Password`, `Mail:From` | Server: `/etc/rsipe-com/app.env` as `Mail__Host` and so on | SMTP. With the login on, a missing one (not the port) stops the app at start; in Development and Testing only when `Mail:Host` is set |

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

- `SignInTests` (the code and its mail), `SignInVerifyTests` (sign-in) and `SignInLimitsTests` (limits), `SessionTests` (sessions, deny by default, calls from other sites), `PeopleTests` (invites, leaving, removing), `SessionEndTests` (what the device forgets at a session end), `LoginSwitchTests` (the switch, the start check, the migration against the model), `LoginLogTests` (the log), `LoginPartsTests` (code and token, mail texts, `RequestLimits`, addresses), `AdminRoleSyncTests` (the role at start), `SmtpMailSenderTests` (trying the addresses in turn and the budgets, the retry, no retry after a refusal or from the send on, the messages, and the real MailKit client against a local server that never answers).
- Every `AppFactory` keeps a copy of every log line (`LogCapture`). `AppFactory { LoginEnabled = true }` also switches the login on with a test clock (`TestClock`), a fake mail sender that keeps every mail (`FakeMailSender`), and a client address per test client (`TestClientAddress`).

## Files

- `src/RSipe.App/Login/`, `src/RSipe.App/Security/RequireAdminFilter.cs`, `src/RSipe.App/Security/JsonOnlyFilter.cs`, `src/RSipe.App/Security/DevelopmentSignIn.cs`, `src/RSipe.App/Hosting/JsonBody.cs`, `src/RSipe.App/Hosting/RequestLimits.cs`, `src/RSipe.App/Hosting/RequestInfo.cs` (the client key and `Retry-After`), `src/RSipe.App/Program.cs`, `src/RSipe.App/appsettings.Development.json`, `src/RSipe.App/appsettings.Production.json`
- `src/RSipe.DAL/Entities/User.cs`, `Invite.cs`, `SignInCode.cs`, `Session.cs`, `SentMail.cs` and `SentMailKind.cs` in `src/RSipe.DAL/Entities/`, `src/RSipe.DAL/RSipeDbContext.cs`, `src/RSipe.DAL/Migrations/20261208104203_AddLogin.cs`
- `src/RSipe.Lib/Accounts/`, `src/RSipe.Lib/Text/RandomName.cs` (the request id), `src/RSipe.Lib/RSipeJsonContext.cs`; the mail interface and the mail files are in [Login mail](mail.md#files)
- `tests/RSipe.App.Tests/SignInTests.cs`, `SignInVerifyTests.cs`, `SignInLimitsTests.cs`, `Support/SignInBase.cs`, `SessionTests.cs`, `LoginSwitchTests.cs`, `LoginLogTests.cs`, `LoginPartsTests.cs` and `Support/` in `tests/RSipe.App.Tests/`; the account files are in [Accounts](accounts.md#files)
