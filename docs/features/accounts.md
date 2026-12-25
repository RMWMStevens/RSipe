# Accounts

What a signed-in member sees and can do: the sign-in form, the account page, the People page for the admin, and leaving. How a sign-in works is in [Login](login.md); the mails in [Login mail](mail.md).

## Leaving

"Delete my account", and an admin's "Remove", do the same, in one transaction (`AccountOrchestrator.RemoveAsync`): the name and email address are cleared and `LeftAt` is set, and the row stays, so published recipes, and the variations the member added to other members' recipes, show "former member". All sessions end, and with them the [freezer reminders](freezer-reminders.md#data-and-privacy) and [invitation notices](group-invitation-notices.md#settings-and-the-subscription) of the member's devices. The member's [imports](import-jobs.md) and their [ingredient notes](admin-ingredients.md#the-note-for-the-author) are deleted, and so are the [older versions](recipe-history.md) of their recipes, also of the published ones that stay. The member's codes, invites (the one they joined with, and any with their address), a waiting [request to join](join-requests.md) with their address, [food rules](food-rules.md) (the rows, and the diet and spice limit on the user), [pins, adds and views](pins-and-views.md), their [notes on recipes](personal-notes.md) and [ratings](ratings.md) and [cooked rows](cooked-meals.md), the member's own [week plan](week-plan.md#who-may-do-what) ("Only me" meals and [day entries](day-entries.md#data); those in a group's plan stay) and own [At home](at-home.md) list, [group](groups.md) memberships and invites (a group left with no accepted member goes too) and drafts are deleted, and the default group, the member's own [shopping days](week-plan.md#shopping-days-and-trips) and the [supermarket chains](offers.md#data) are cleared; the database deletes a draft's lines, steps, variations and photo rows with it. It can't be undone: to come back, someone needs a new invite. The [nightly database copies](backups.md) keep the old name and email address for up to 30 days. A deleted draft's [photos](photos.md#security-and-privacy) stay as files for about 30 days on the server (longer when no row names any photo) and up to about 30 more in the home server's photo copy, or longer when the server has no photo left at all (see [Backups](backups.md#the-photos)).

## The app

```mermaid
stateDiagram-v2
    [*] --> FromDevice: first render, rsipe.account
    FromDevice --> SignedIn: GET /api/v1/me 200
    FromDevice --> SignedOut: 401
    FromDevice --> Off: 404
    FromDevice --> FromDevice: server error or no answer, asked again
    SignedOut --> SignedIn: code verified
    SignedIn --> SignedOut: sign out, delete, or a 401 that ends the session
```

- `AccountStore` keeps the state in `localStorage` as plain text (`rsipe.account`): `off`, `out` (signed out, the offline copies cleared cleanly), `out-uncleared` (signed out, a clear failed), or `in`, the role, the member id and the name on four lines (an older entry has no id line: it reads as signed in, with the id unknown until `/api/v1/me` answers). `MainLayout` reads it before the first render, so the header's account button and the start screen are right at once, and starts `AccountRefresh`, which asks `GET /api/v1/me` after it ([Fast start](../fast-start.md), rules 3 to 6). The email address stays in memory. `AccountStore.MemberId` is the id from `/api/v1/me`, else the one on the device, else null: a page that offers an action on a person asks it, and offers none while it is null (the [group page](groups.md) has no Remove on any row then, as the People page has none).
- **Asking again (`AccountRefresh`):** a 200, a 401 and a 404 settle who is signed in. Any other answer (a 5xx, a 503, any other status, a body the app can't read) or no answer within 10 seconds (`AccountApi.MeTimeout`, the health check's limit) is a failure, and the call is made again after 2, 5, 15 and 30 seconds, then every 60, without a reload and also in a tab that stays visible (`RetryLoop`, the schedule the recipe lists and searches of the start screen and the Find page, and the import cards on Home, use too). A 429 waits for its `Retry-After` when that is longer than the next step. The loop pauses while the API is unreachable; when the health check reaches it again, or the app comes back to the foreground (`ApiStatus.Changed`), the app asks at once and the schedule starts from the top. A start where the first call works has no timer and no second call. An answer that arrives after who is signed in changed another way (a sign-in, a sign-out, a 401 on a page; `AccountStore.Version` counts them) is dropped, as is the answer of an older run, so a late 401 never signs out a member who just signed in. An unexpected error in the loop is sent as a [client error report](client-errors.md), without the error bar. While `Me` is unknown the member's name and role still come from the device. `AccountRefreshTests`, `RetryLoopTests` and `AccountStoreCacheTests` cover it.
- Signed out, the start screen is the sign-in form: the address, then "Check your email" with the code field (`autocomplete="one-time-code"`, so a phone can offer the code from the mail; the "code sent" sentence describes it for a screen reader), "Send a new code" with a countdown of a minute, and "Use another address", which puts the focus on the email field. A send that starts the wait moves the focus to the code field, where the new code is typed and "too many tries" shows ([record 8 of Buttons and focus](../decisions/20261213-buttons-and-focus.md#8-where-does-the-focus-go-after-send-a-new-code)). After a sign-in the app goes to the start screen. After each code request (the first, and each "Send a new code") the form asks `GET /api/v1/auth/code/{id}` every 3 s, for up to 90 s. When it says failed, an alert with an icon and `role="alert"` shows under the code field: the mail could not be sent, try "Send a new code" (its countdown stays, because the server's limit of one code a minute per address stays). The asking stops at a sign-in, at "Use another address", at a newer request and when the form closes. Under the form, "No invite yet? Ask to join" leads to [the form at `/#join`](join-requests.md#the-form). While the login is off it shows "Sign-in is coming soon".
- A 401 forgets the member on the device: the page then shows the sign-in form (the Find page and an opening import go to the start screen), or "You are signed out". A recipe page does so also when the 401 comes from its own Pin or Unpin, from a variation's Remove, the replaced-ingredient note's OK, the admin's Delete, or a call of the Share panel (which closes): the recipe leaves the screen (`ShowSignedOut`, in `RecipePage.Actions.cs`), as it does for a 401 on load.
- **Every end of a session forgets the member's data on the device,** through one method, `AccountStore.SignedOutAsync` (the [Who's eating](whos-eating.md) pick goes too): "Sign out", "Sign out on all devices", "Delete my account" and a 401 on a page or from a background call (some calls only report it or leave it to the page's own call, such as those of the push settings, the editor's scan field and the Who's eating panel). A page that gets a 401 calls `AccountStore.SessionEndedAsync`, which runs it only when a member was signed in; the top bar's check at start runs it every time, but a start that finds `out` in `rsipe.account` skips the clear of the offline copies (`out` is stored only after a clean clear; after a failed one the device keeps `out-uncleared`, so the next start clears again). It marks the recipe list kept on the device as signed out (`rsipe.recipes`, it holds draft names), closes the editor so its working copy is dropped, removes every [step timer](step-timers.md#keeping-timers-across-a-restart) (they hold recipe names), every place kept by [cooking mode](cooking-mode-details.md#the-place-is-kept) (they hold recipe ids), the [shopping list](shopping-list.md#what-is-kept-on-the-device) (it holds recipe ids), the [At home list](at-home.md) kept on the device (`KeptAtHome`, it holds what a member has at home), the [short message](short-messages.md) (it can name a recipe or a person, and its Undo would put a recipe back), the [unsent recipes, their waiting photos and the kept ingredient list](offline-drafts.md#signing-out) (a sign-out asks first when there is unsent work; after a 401 the unsent work is set aside for the same member; a sign-in as another member forgets all of it) and the [offline copies of recipes](offline-recipes.md#sign-out-and-a-refusing-browser) (IndexedDB `rsipe-copies`, they hold drafts) with their [kept photos](photos.md#kept-for-offline-use) (the Cache API cache `rsipe-photos`), and forgets the [search text, filters and results](search.md#what-the-user-sees) of the start screen and of the [Find page](find.md) (`RecipeSearchState` and `FindSearchState`, with the Find page's list), and forgets the member's [food rules](food-rules-details.md#on-the-device) and the [freezer reminder](freezer-reminders.md)'s time and the [invitation notices](group-invitation-notices.md#settings-and-the-subscription)' switch and kept count, and the [join request](join-requests.md#telling-the-admin) switch, before it tells the screens, so the sign-in form shows after the device forgot. The next member who signs in on the same tab sees none of it. It also closes the app's notifications, which show names (`BrowserNotifications`; a sign-in as another member does too). The browser's own HTTP cache of the viewed [photos](photos.md#security-and-privacy) is not the app's to clear: the answers to sign-out and leaving ask the browser to ([Security headers](security-headers.md#the-headers)); after a 401 it stays, under names that can't be guessed. An open editor page follows the account: it shows the sign-in form instead of the form the member typed in. When `/api/v1/me` answers 404 (the login is off on the server), `AccountStore.LoginOffAsync` forgets the same data for a member who was signed in on the device, except their unsent work, which is set aside as after a 401, and forgets nothing in any other state; the state becomes `off` in all of them. `SessionEndTests` runs both methods over a fake storage.
- **Another open tab** reloads at once when a tab signs out or signs in as another member, and writes nothing first, so what it holds in memory can't land in the next member's drafts. `AccountStore` writes `rsipe.account` before it touches anything else, and `js/app.js` reads it before each `localStorage` write and on the `storage` event. A signed-out tab also reloads when a member signs in elsewhere, so a second sign-in there starts from who is signed in. A new name or role of the same member does not reload (`tests/js/app-account-tabs.test.mjs`).
- The header shows the [week plan](week-plan.md) button (a calendar icon), the [shopping list](shopping-list.md) button (a list icon) and an account button at the right of the header's contents while someone is signed in, and "RSipe" with the logo at the left of them. With the [bottom bar](main-navigation.md), the same three are its Week, Shopping and You tabs. The account button shows a number badge while [group invitations](group-invitation-notices.md#the-count-and-the-line) wait: `/api/v1/me` carries `Invitations`, and for the admin `JoinRequests`, which the badge adds. `/app/account` shows a card with the name and email address, without labels (the admin's name has "(admin)" after it, muted), then one card of rows, each with its icon: "Groups" ([Groups](groups.md), with the number of waiting invitations), "Food rules" ([Food rules](food-rules.md)) and "Settings" (the device's [language, theme, freezer reminder and notices](settings.md)). The admin has a second card under the heading "Admin": "People and invites" (with the number of waiting [join requests](join-requests.md)), "Swaps" and "Ingredients". Under them are "Sign out", "Sign out on all devices" and "Delete my account", which opens `/app/account/delete` to confirm. That page lists what is removed or ends, one line each (`DeleteFact*`): the name and email address, the drafts, the older versions of the recipes, the food rules and diet, the pins, the added recipes and the record of opened recipes, the group memberships (a group with no one else in it is deleted), the member's own week plan and At home list, the freezer reminders, the imports, and the sign-in on every device. It also says what stays: the published recipes and the added variations, shown as by "former member", and the translations the member improved, credited to "former member" ([Translation corrections](translation-corrections.md)). `UiTextTests` checks that every `DeleteFact*` text is on the page. The account, People and delete pages have a [back button](navigation.md#the-back-button) with the title in the same row ("‹ Back"). Between the cards of rows and "Sign out" it lists "Your variations": the variations the member added to other members' recipes ([Contributed variations](contributed-variations.md#the-app)). Under "Delete my account" the page ends with a centred button, "About this version" (`/app/about`, see [App start](app-start.md)).
- `/app/people` (admin only): the [join requests](join-requests.md#the-admins-answer) that wait; invite with a name, an email address and the mail's language; the open invites (name, address and when it was made, from `InviteSummary`) with "Waiting" or, after its [30 days](login.md#sign-in), "Expired", then "Send again" (it starts the 30 days anew, and the lists load again) and "Withdraw"; the members with when they were last active (both as a day on the device's clock, [from the browser](languages.md#days-without-time-zone-data)), and "Remove" ("Verwijder"), which asks first. A sent invite and a deleted request show as a [short message](short-messages.md). A button that only opens a next step has no dots ([record 5 of Buttons and focus](../decisions/20261213-buttons-and-focus.md#5-do-buttons-that-open-a-next-step-end-in-dots)). The focus follows: "Remove" goes to "Keep it", and "Keep it" or a failed remove back to that row's "Remove"; after a remove or a "Withdraw" the next row's button takes it, else the one before, else the title, and a hidden status region says it ("{name} removed.", "The invitation of {name} is withdrawn."). When a load fails, also the one after an action, the page says so above the lists, with "Try again".
- `/app/swaps` (admin only, a row on the account page): the catalogue's [swaps](swaps.md#the-admin-page).
- `/app/ingredients` (admin only, a row after "Swaps"): the catalogue's [ingredients](admin-ingredients.md).
- On a wide window (840 x 480 px or more) the People page has "Invite someone" in the left column (in view while the page scrolls) and the open invites and members as cards in the right one ([Wide layout](wide-layout.md#admin-pages)). The account, groups, one group, food rules and settings pages use two columns there too, and the week plan and shopping list their own wide layouts ([Wide layout](wide-layout.md#the-other-pages)); a signed-out visitor keeps the column.
- Every text is in `Strings.resx` and `Strings.nl.resx`. Errors have an icon and `role="alert"`, so they don't rely on colour. The colours are the app's palette ([Theme](theme.md)).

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
        int SpiceMax "highest spice level; empty: no limit"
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
        int Kind "SignInCode 0, Invite 1, JoinRequestList 2"
        datetime SentAt
    }
```

The migration `AddLogin` only adds columns (each nullable or with a constant default) and tables, so the release before it runs on the new schema. A code request deletes code rows older than a day: they count for no limit and work no more. A withdrawn invite is deleted, and so are a member's invites when they leave.

## Files

- `src/RSipe.Client/wwwroot/js/app.js` (the other-tab reload and closing the notifications), `tests/js/app-account-tabs.test.mjs`, `src/RSipe.Client/Services/BrowserNotifications.cs`
- `src/RSipe.Client/Services/AccountStore.cs`, `AccountRefresh.cs`, `RetryLoop.cs`, `ClientErrorLogger.cs` (`ReportHandled`), `AccountState.cs`, `AccountApi.cs` and `ApiCall.cs` in `src/RSipe.Client/Services/`, `src/RSipe.Client/Components/SignInForm.razor`, `src/RSipe.Client/Components/SignedOutNotice.razor`, `src/RSipe.Client/Components/AccountText.cs`, `src/RSipe.Client/Layout/AccountButton.razor`, `src/RSipe.Client/Layout/MainLayout.razor`, `src/RSipe.Client/Pages/AccountPage.razor`, `src/RSipe.Client/Pages/DeleteAccount.razor`, `src/RSipe.Client/Pages/People.razor`
- `src/RSipe.DAL/Entities/User.cs`, `Invite.cs`, `SignInCode.cs`, `Session.cs`, `SentMail.cs` and `SentMailKind.cs` in `src/RSipe.DAL/Entities/`, `src/RSipe.DAL/RSipeDbContext.cs`, `src/RSipe.DAL/Migrations/20261208104203_AddLogin.cs`
- `src/RSipe.App/Login/InviteRules.cs` (how long an invite works)
- `tests/RSipe.App.Tests/PeopleTests.cs`, `InviteExpiryTests.cs`, `LeaveTests.cs`, `SessionEndTests.cs` (what the device forgets at a session end), `AccountTextTests.cs` (the "active" texts), `AccountRefreshTests.cs`, `RetryLoopTests.cs`, `AccountStoreCacheTests.cs`, `UiTextTests.cs` (the delete page's texts, the People and account button texts without dots)
