# Group invitation notices

A person who is invited to a [group](groups.md) sees it where the app opens: a line on the start screen and a number on the account button. A device that turned it on also gets a Web Push notification when the invitation is made, with Accept and Decline in it. An invited person sees only the group's name and the names of the people who accepted. Decisions: [records 23](../decisions/20261214-groups.md#23-where-does-a-waiting-group-invitation-show) to [26 of Groups](../decisions/20261214-groups.md#26-what-does-the-invitation-notification-say-and-offer).

## What a member sees

- **The start screen** shows one line at the top while invitations wait: "Group invitation · Home" for one, "2 group invitations" for more ("Groepsuitnodiging · Home", "2 groepsuitnodigingen"), with an arrow. The group's name is plain and muted beside the bold label. A tap opens the Groups page, where Accept and Decline are. With none waiting there is no line and no request. The device keeps the last count, so the line (without the group's name) and the badge show at once, before `/me` answers, and the recipe list does not move down when it does.
- **The account button** (the You tab of the [bottom bar](main-navigation.md)) has a number badge like the shopping button's, wherever it shows. Its name says it: "Your account, 1 invitation".
- **The account page** shows the same number on its Groups row ("Groups · 1 invitation"). It reads the count of `InvitationStore`, which comes with `/api/v1/me`, so the row makes no request of its own; an invite made while the app is open shows there after the next `/me` answer (a reload or new start), or when the Groups page is opened.
- **Settings, "Group invitations":** a switch, off by default, per device, apart from the [freezer reminder](freezer-reminders.md). Turning it on asks the browser's permission. A device with the reminder and all notices off has no subscription.
- **The notification:** "You are invited to Home" ("Je bent uitgenodigd voor Home"), "With Anna and Ben." ("Met Anna en Ben."), in the device's language, with the buttons Accept and Decline ("Accepteren", "Weigeren"). A tap on the notification opens `/app/account/groups`. A button answers from the service worker and shows the outcome as a notification with no buttons: "You are now in Home.", "Invitation declined." ("Uitnodiging afgewezen."), or "Your answer did not reach RSipe." ("Je antwoord kwam niet aan bij RSipe.") when offline, signed out or the invitation is gone. A browser that shows no buttons has the tap.
- **Not in scope:** mail, notices for other group events, naming who invited, closing a notification when the invitation is answered on another device.

## The count and the line

```mermaid
sequenceDiagram
    participant Start as Start screen and header
    participant Store as InvitationStore
    participant Api as /api/v1

    Start->>Api: GET /me (after the first render)
    Api-->>Store: Me with Invitations (a COUNT)
    Store-->>Start: badge shows the count
    Note over Store,Api: only when the count is above 0
    Store->>Api: GET /groups/invitations
    Api-->>Store: the list
    Store-->>Start: the line names the group
```

- `Me.Invitations` is the number of `GroupMembers` rows of the member with an empty `AcceptedAt`, one `COUNT` on the indexed `UserId`. `/api/v1/me` and the sign-in answer both carry it, so a start asks nothing more for it.
- `InvitationStore` (scoped) holds the count and the list. It keeps the last count on the device (`rsipe.invitations` in `localStorage`, plain text), written from a fresh `/me` answer and from the Groups page, and emptied at every end of a session. The list is asked only after `/me` answered and while the count is above 0, after the first render ([Fast start](../fast-start.md), rule 5). A failed ask is not repeated; the line then shows "1 group invitation" without the name. A fresh answer of `/api/v1/me` drops the list, a sign-out drops both, and the Groups page sets the list each time it reads it (when it opens, and after Accept and Decline), so the badge and the line match at once without a reload.
- `InvitationNotice.razor` is the line (a `.nav-card`); `AccountButton.razor` has the badge (`.icon-badge`); the account page's Groups row reads the count (`AccountPage`, from `InvitationStore`).
- After Accept the start screen reads the recipe list again when it opens, as it does at every open, so the group's recipes show.

## The notification

```mermaid
sequenceDiagram
    participant Inviter as A member (Add)
    participant Group as GroupOrchestrator
    participant Queue as InviteNoticeQueue
    participant Service as InviteNoticeService
    participant Push as Push service
    participant Worker as Service worker

    Inviter->>Group: POST /groups/{id}/members
    Group->>Queue: (user, group), only when the row is new
    Group-->>Inviter: 200, without waiting
    Queue->>Service: next invitation
    Service->>Push: one push per device with invite notices
    Push->>Worker: push event
    Worker->>Worker: show the notification
```

- **When:** `GroupOrchestrator.AddMemberAsync` queues the invitation only when its insert made the row. A repeat add, a member in the group already and a person who left send nothing. An invitation that is answered or gone before its turn sends nothing either. A group sends a person at most one notice in 24 hours (`RequestLimits`, in memory), so inviting, taking back and inviting again sends no row of them; it counts only when there is a device to send to.
- **To whom:** `InviteNoticeOrchestrator` sends to each `PushSubscriptions` row of the invited member with `Invites` on and a session that is not past its lifetime. A device with only the freezer reminder gets nothing. A push service that answers 404 or 410 loses its row.
- **Off the request:** the "Add" answer does not wait. The queue is in memory: an invitation still queued when the app stops gets no notice, and is not sent again. The line and the badge still show it. A failed send is logged with the group id and the subscription id, never the address.
- **The payload** is `PushMessage`: `title`, `body`, `tag` (`rsipe-invite-{groupId}`, apart from the reminder's tag, so neither replaces the other) and `invite` (the group id and the words of both buttons and of the three outcomes: the service worker has no `.resx` files, so `InviteNoticeText` holds the words, the same as the Groups page's). It holds the group name and up to 5 names of people who accepted, then "and 2 more"; the longest possible push is under the 3,993 bytes one push holds. A freezer reminder's payload has only `title` and `body`; the photo import's also has `tag` and `opens` (the page a tap opens).
- **The push lives** one day at the push service while the device is away.
- **The service worker** (`service-worker.published.js`) shows the notification with the buttons `accept` and `decline` and `data.opens`. A button calls `POST /api/v1/groups/{id}/members/me/accept` or `DELETE /api/v1/groups/{id}/members/me` with the device's session cookie (the API has no CSRF token; the same call as the Groups page), then shows the outcome under the same tag. An answer from a notification does not reach a window that is open already (no `FoodStore.Invalidate()` and no new count there): its badge, line and food rules are read again at its next start, because the food rules are kept in memory only.

## Settings and the subscription

One browser subscription serves the reminder, the invitation notices and, for the admin, the [join request notices](join-requests.md#telling-the-admin), so the row has all three settings. The table shows the first two:

| `Minutes` | `Invites` | The device gets |
|---|---|---|
| a time | off | the freezer reminder |
| a time | on | both |
| 1440 (`PushRules.NoReminder`) | on | invitation notices only |

- `PUT /api/v1/push/subscription` takes `minutes` (a quarter of an hour, or `null` for no reminder), `invites` and `joinRequests`. All off is 400: the page sends `DELETE` instead.
- 1440 is past the last minute of the day, so no reminder is ever due for the row, also in the release before this one.
- `js/push.js` keeps `rsipe.invites` ("1" or empty) next to `rsipe.reminder`, and `rsipe.requests` the same way for the join requests. Turning one box off saves the others; the browser subscription is removed only when all are off. All are emptied at every end of a session (`AccountStore`), and `app.js` renews the subscription ten seconds after a start when one is on.
- The photo import's push ([Photo import](photo-import.md#how-a-photo-import-works)) uses the same rows and the same `PushMessage`, but goes to every row of the member with a live session, whatever its `Minutes` and `Invites`: it follows the member's own import, not a setting. Its words sit in `ImportNoticeText`, its tag is `rsipe-import-{jobId}` and a tap opens Home.

## Data

`PushSubscriptions.Invites` is a `bool` column, default false. The migration `AddInviteNotices` only adds it, so the release before it still runs and saves a subscription ([migrations](../migrations.md)). `Me` has `Invitations`, with a default of 0.

## Checks

- `tests/RSipe.App.Tests/InviteNoticeTests.cs` (who gets a push, repeats, ended sessions, the text, the count on `/me`), `InviteNoticeTextTests.cs`, `PushApiTests.cs`, `FreezerReminderTests.cs`, `InviteNoticeMigrationTests.cs`, `InvitationStoreTests.cs`.
- `tests/RSipe.Lib.Tests/Push/PushRulesTests.cs`; `tests/js/push.test.mjs`, `tests/js/service-worker.test.mjs`, `tests/js/app-reminder.test.mjs`.
- By hand, because the development service worker has no push handler: a published build, an invitation made from a second browser, then a tap on Accept, on Decline and on the notification (Chrome on Android shows the buttons; Firefox on Windows is not checked, and a browser without buttons has the tap).
- The photo import's push is checked the same way by hand, on a phone after the deploy: start a photo import, then wait for the push and tap it (it opens Home).
- **New push words** are checked on a phone before the merge: show the text from a page of the site with `registration.showNotification` in Chrome on Android. Chrome shows its own "Possible spam" warning in place of some texts, and keeps one warning with a count for all of them, so such a text can look as if nothing was shown.

## Files

- `src/RSipe.Lib/Accounts/Me.cs`, `src/RSipe.Lib/Push/PushRules.cs`, `src/RSipe.Lib/Push/PushSubscriptionRequest.cs`
- `src/RSipe.App/Push/` (`InviteNoticeQueue`, `InviteNoticeService`, `InviteNoticeOrchestrator`, `InviteNoticeText`, `PushMessage`, `PushOrchestrator`, `PushSetup`), `src/RSipe.App/Groups/GroupOrchestrator.cs`, `src/RSipe.App/Login/AccountOrchestrator.cs`, `src/RSipe.App/Login/SignInOrchestrator.cs`
- `src/RSipe.DAL/Entities/PushSubscription.cs`, `src/RSipe.DAL/Migrations/20261219041216_AddInviteNotices.cs`
- `src/RSipe.Client/Services/InvitationStore.cs`, `src/RSipe.Client/Components/InvitationNotice.razor`, `src/RSipe.Client/Components/InviteSettings.razor`, `src/RSipe.Client/Layout/AccountButton.razor`, `src/RSipe.Client/Pages/AccountPage.razor`, `src/RSipe.Client/Pages/RecipeList.razor`, `src/RSipe.Client/Pages/GroupsPage.razor`, `src/RSipe.Client/Pages/SettingsPage.razor`, `src/RSipe.Client/Services/ReminderScript.cs`, `src/RSipe.Client/Services/AccountStore.cs`
- `src/RSipe.Client/wwwroot/js/push.js`, `src/RSipe.Client/wwwroot/js/app.js`, `src/RSipe.Client/wwwroot/service-worker.published.js`, `src/RSipe.Client/wwwroot/css/account-shopping-and-groups.css`
- `src/RSipe.Client/Resources/Strings.resx`, `src/RSipe.Client/Resources/Strings.nl.resx` (`InvitationLabelOne`, `InvitationLine*`, `YourAccountInvitations`, `InviteNotice*`)
