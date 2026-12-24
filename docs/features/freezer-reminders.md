# Freezer reminders

A member turns reminders on per device, on the [Settings page](settings.md). Once a day, at the chosen time, the server sends that device a notification with what to move from the freezer to the fridge for tomorrow, from the member's [week plans](week-plan.md). It is Web Push: it arrives also when the app is closed. Requirements: week plan R7 to R9. Decisions: [Week plan and freezer reminders](../decisions/20261215-week-plan.md).

## What a member sees

- **Settings, "Freezer reminders":** a switch, off by default. When on, "Time (in the Netherlands)" shows, 20:00 by default, in steps of 15 minutes.
- **Turning it on** asks the browser's permission. A browser that blocks notifications gets a line that says to allow them in the site's settings. A browser without push shows only why, and that adding RSipe to the home screen may help on a phone.
- **The notification:** "For tomorrow, move from the freezer to the fridge" ("Voor morgen, van de vriezer naar de koelkast"), one line per thing to move: the frozen portions ("Chili: 4 portions"), and the ingredients ticked "from the freezer" ("Chili: minced beef"). With more than one plan, each plan's lines follow its name ("Only me" for the own plan). At most 12 lines, fewer when long names would not fit in a push; a last line "…" says there is more. A tap opens the week page.
- **Nothing to move** means no notification.
- **It stops** when the switch is turned off, at sign-out, "Sign out on all devices", when the session ends and when the member leaves the app.

The text is in the app's language of that device, as it was at the last start or settings visit.

## Turning it on

```mermaid
sequenceDiagram
    participant Page as ReminderSettings.razor
    participant JS as js/push.js
    participant Browser as Browser and service worker
    participant Api as /api/v1/push

    Page->>JS: turnOn(minutes), from the tap
    JS->>Browser: Notification.requestPermission()
    JS->>Api: GET key
    JS->>Browser: pushManager.subscribe with the key
    JS->>Api: PUT subscription (address, keys, time, language)
    JS->>JS: keep the time under rsipe.reminder
```

- `js/push.js` is an ES module that loads only when the Settings page shows it, and ten seconds after a start on a device that has the reminder, the invitation notices or the join request notices on ([Fast start](../fast-start.md), rule 7). That second load sends the subscription again, so one that the browser or the server lost comes back, and the server gets the current language. It does so only for a signed-in member.
- The device keeps the time under `rsipe.reminder` in `localStorage`; empty or absent is off. Every end of a session empties it (`AccountStore`), so the next member of the device does not take it over.
- The same browser subscription also serves the [group invitation notices](group-invitation-notices.md#settings-and-the-subscription), the [join request notices](join-requests.md#telling-the-admin) and the [import's push](import-jobs.md#how-an-import-job-works). `save()` sends all three settings (`minutes`, `invites` and `joinRequests`). Turning the reminder off while notices are on saves `minutes: null`; the subscription is removed only when all are off.
- A server with another key (a restored database) makes the module drop the old subscription and make a new one.

## The calls

All three need a signed-in member (401 without one). A call that changes something takes JSON only.

| Call | Does |
|---|---|
| `GET /api/v1/push/key` | The server's public key, `{ "publicKey": "..." }`. The first call makes the key pair. |
| `PUT /api/v1/push/subscription` | Saves this session's subscription and what it is for: `endpoint`, `p256dh`, `auth`, `minutes` (minute of the day, a step of 15; `null` for no reminder), `invites` (the [invitation notices](group-invitation-notices.md), default false), `joinRequests` (default false; only the admin's devices are sent them) and `language` (`nl` or `en`). 204. A broken field is 400, and so is the Development sign-in, which has no session, and a request with no time and no notices on. |
| `DELETE /api/v1/push/subscription` | Removes this session's subscription: the reminder, the invitation and join request notices and the import's push. 204. |

**The address is checked.** The server sends a POST to `endpoint`, so it takes only an `https` address on the default port, without a user name, on a push service of a browser: `fcm.googleapis.com`, `jmt17.google.com`, `updates.push.services.mozilla.com`, `*.notify.windows.com` and `*.push.apple.com` (`PushRules.IsPushService`). A browser with another push service can't turn the reminder on.

## Sending

`FreezerReminderService` (a `PeriodicService`, the same base as the daily sweeps) runs a minute after the start and then every 5 minutes.

```mermaid
flowchart TD
    Run["Every 5 minutes"] --> Due{"Time reached today (Amsterdam),<br/>not checked today,<br/>session alive, member still here?"}
    Due -->|no| Skip["Next device"]
    Due -->|yes| Build["The plans' meals for tomorrow<br/>(WeekThaw.ForDay)"]
    Build -->|nothing| Done["Checked for today"]
    Build --> Push["One push"]
    Push -->|"sent"| Done
    Push -->|"404 or 410"| Delete["Delete the subscription"]
    Push -->|"other error"| Retry["Try again at the next run"]
```

- "Today", "tomorrow" and the time are Amsterdam time (`Europe/Amsterdam`). On a day the clock skips the chosen time, the push goes out at the first run after the jump; a time that comes twice sends one push. A server without the time zone data does not start, so a deploy switches back.
- A device is checked once a day. A meal added after that check sends nothing that day, and a time moved to later on a day already checked starts the next day.
- A push that failed is tried again at each run until midnight.
- A device whose time passed while the server was down gets the push at the first run after the start, the same day.
- Only published recipes are listed, with their names and ingredients in the device's language.
- The push service keeps a message for 4 hours, for a device that is off, and is asked to deliver it at once (high urgency).

## The message and its keys

The code is `src/RSipe.Providers.WebPush`, with .NET's own cryptography and no package:

- **VAPID** (RFC 8292): the server signs each request with its own P-256 key. It makes the pair at first need and keeps it in the database, so there is no secret to set. The contact in the token is `https://rsipe.com`.
- **Encryption** (RFC 8291, `aes128gcm`): only the device can read the text; the push service can't. `WebPushSenderTests` checks it against the RFC's own example.
- The call follows no redirect, uses no cookie or proxy, gives up after 10 seconds, and is not logged or traced, because the address names one browser. A failure is logged with the host and the status only.

The service worker (`service-worker.published.js`) shows the notification and handles the tap: it brings an open week page forward, else opens one. It shows the [invitation notices](group-invitation-notices.md#the-notification), the [join request notices](join-requests.md#telling-the-admin) and the import's push the same way, under tags of their own. The development worker has no push handler, so a push shows only on a published build.

## Data and privacy

| Table | Holds |
|---|---|
| `PushSubscriptions` | `SessionId` (one per session), `Endpoint` (unique), `P256dh`, `Auth`, `Minutes` (1440 for a device with only notices: no reminder is ever due), `Invites`, `JoinRequests`, `Language`, `CheckedOn` |
| `PushKeys` | One row: the server's `PublicKey` and `PrivateKey` |

The migration `AddPushReminders` only adds the two tables, so the release before it still runs ([migrations](../migrations.md)). `AddInviteNotices` adds the column `Invites`, and `AddJoinRequests` the column `JoinRequests`.

A subscription belongs to its session: the database deletes it with the session (cascade), so sign-out, "Sign out on all devices", the clean-up of old sessions and leaving the app need no code of their own. A session past its lifetime gets no push. A browser that subscribes again from a new session takes its old row away. A deleted subscription, and the server's private key, stay in the database copies of the nightly [backup](backups.md) until those expire.

## Checks

- `tests/RSipe.App.Tests/PushApiTests.cs`, `FreezerReminderTests.cs` (with the clock-change days), `ReminderTextTests.cs` and `WebPushSenderTests.cs`, with a fake sender in `AppFactory`, so no test reaches a push service.
- `tests/RSipe.Lib.Tests/Push/PushRulesTests.cs`.
- `tests/js/push.test.mjs`, `tests/js/app-reminder.test.mjs` and the push tests in `tests/js/service-worker.test.mjs`.

## Files

- `src/RSipe.Lib/Push/` (`PushPaths`, `PushSubscriptionRequest`, `PushRules`, `IPushSender`)
- `src/RSipe.Providers.WebPush/` (`WebPushSender`, `MessageEncryption`, `Vapid`, `P256`, `ServiceCollectionExtensions`)
- `src/RSipe.App/Push/` (`PushEndpoints`, `PushOrchestrator`, `FreezerReminderService`, `FreezerReminderOrchestrator`, `ReminderText`, `PushMessage`, `PushSetup`), `src/RSipe.App/Hosting/PeriodicService.cs` (the delay and the repeat), `src/RSipe.App/Hosting/AmsterdamTime.cs` (the time zone)
- `src/RSipe.DAL/Entities/PushSubscription.cs`, `src/RSipe.DAL/Entities/PushKey.cs`, `src/RSipe.DAL/RSipeDbContext.cs`, `src/RSipe.DAL/Migrations/20261216055039_AddPushReminders.cs`
- `src/RSipe.Client/Components/ReminderSettings.razor`, `src/RSipe.Client/Services/ReminderScript.cs`, `src/RSipe.Client/Services/AccountStore.cs`
- `src/RSipe.Client/wwwroot/js/push.js`, `src/RSipe.Client/wwwroot/js/app.js` (renew), `src/RSipe.Client/wwwroot/service-worker.published.js`
- `src/RSipe.Client/Resources/WeekStrings.resx`, `src/RSipe.Client/Resources/WeekStrings.nl.resx`; the delete page line is `DeleteFactReminders` in `Strings`
- `src/RSipe.Lib/Week/WeekRecipe.cs`, `src/RSipe.App/Week/WeekOrchestrator.cs` (`MealsOf`)
