# Join requests

Someone without an invite asks to join with a form on the page at `/`. The admin sees the request on the People page and approves it, which sends the invite, or declines it.

Why it works this way: [decision records](../decisions/20261222-join-requests.md).

## The form

It is a section of the [landing page](landing-page.md), after the pictures, with a link to it at the top. It asks for a name (1 to 80 characters), an email address and an optional message of at most 300 characters.

`js/join.js` shows the section and the link. Without JavaScript both stay hidden, and the page keeps the sentence "Ask the person who runs RSipe for your family". No input has a `name`, so a submit without the script sends nothing.

The script checks name and address before it sends. A wrong field gets its message, `aria-invalid` and the focus. After a 202, "Your request is sent" replaces the form. A refusal or no connection keeps what was typed and says what to do.

In an installed app the page opens `/app/` right away, except for `/#join`: the sign-in screen's "Ask to join" link leads there.

## The call

`POST /api/v1/join-requests` with `{ name, email, note, language, website }` is open to anyone, takes JSON only, and exists only while the [login](login.md) is on.

| Answer | When |
|---|---|
| 202, no content | Every valid request: also for a member, an open invite, an address that asked already, and one with `website` filled |
| 400 `{ field, kind, bit }` | A field is not valid, or the name or message holds a link, email address or phone number |
| 429 with `Retry-After` | One client address sent 3 in 24 hours, or all together sent 20 |

- The answer never shows who is a member.
- `website` is a field no person sees: out of sight, out of the Tab order and hidden from screen readers. A filled one stores nothing.
- The name and message lose invisible characters first.
- One request waits per address. A second one changes nothing, so a stranger can't overwrite someone's message.

## Life of a request

```mermaid
stateDiagram-v2
    [*] --> Waiting: the form
    Waiting --> [*]: Approve (invite mailed)
    Waiting --> [*]: Decline
    Waiting --> [*]: invited by hand
    Waiting --> [*]: 30 days without an answer
    Waiting --> [*]: the member with this address leaves
```

The row is deleted at each of these ends.

## The admin's answer

The [People page](accounts.md) starts with "Requests" while any wait, oldest first, with name, address, day and message as plain text. Only the admin reads or answers them.

- **Approve** (`POST /api/v1/people/requests/{id}/approve`) makes the invite with the request's name, address and language, mails it, and deletes the request in the same save. With the day's mails used up nothing changes (429). When the mail fails (503), the invite stays under "Invited, not signed in yet" with "Send again".
- A request with an open invite shows "Already invited", and Approve mails that invite again.
- A request from a member's address shows "Already a member" with only Delete.
- **Decline** (`DELETE /api/v1/people/requests/{id}`) deletes the request, without a mail.

After an answer the focus goes to the next row, else the title.

`GET /api/v1/me` gives the admin the number of waiting requests (0 for others). The [account button](main-navigation.md)'s badge adds it to the group invitations, and the row "People and invites" shows it.

## Telling the admin

```mermaid
sequenceDiagram
    participant V as Visitor
    participant S as Server
    participant P as Push service
    participant A as Admin
    V->>S: POST /join-requests
    S-->>V: 202
    S->>P: push to the admin's devices with the switch on
    alt a push service took it
        S->>S: mark the request as told
    else no device, or none taken
        S->>A: list mail, from a job every 15 minutes
        S->>S: mark the requests as told
    end
```

**Push.** [Settings](settings.md) has a switch "Join requests", for the admin only, off by default, per device. It is apart from the [freezer reminder](freezer-reminders.md) and the [group invitations](group-invitation-notices.md): the subscription goes only when all three are off. The title is "Join request", the body "There is a new request to join RSipe." It names nobody: Chrome on the phone showed "Possible spam" in place of "Sanne wants to join RSipe." ([record 5 of Join requests](../decisions/20261222-join-requests.md#5-what-does-the-notification-about-a-request-say)). One tag, so a newer notification replaces the older. A tap opens the People page.

**List mail.** For requests no push service took: names, addresses and messages, with a link to `https://rsipe.com/app/people`, in the admin's mail language.

- A request waits 5 minutes first, so its push gets its turn.
- At least 8 hours between two lists, so at most 3 in 24 hours.
- None while 5 or more mails went out in the last 24 hours, and each counts for the [limit of 10](login.md). A list that waits goes out later with what came in since.
- Each request is in at most one list. A failed push or mail, or a restart, loses none: the request keeps no "told" time until one of the two worked.

The same job deletes requests older than 30 days.

A push service that took a notification does not prove the phone showed it. Then no mail follows, and the number in the app is what shows the request.

## Data

```mermaid
erDiagram
    JoinRequests {
        int Id PK
        string Name
        string Email UK
        string Note
        int Language
        datetime CreatedAt
        datetime ToldAt "empty until the admin was told"
    }
```

`PushSubscriptions` has the column `JoinRequests`. The migration only adds ([migrations](../migrations.md)). No name, address or message goes into logs or traces.

## Files

- `src/RSipe.App/JoinRequests/`
- `src/RSipe.App/wwwroot/js/join.js`, `index.html`, `index.nl.html`, `css/landing.css`
- `src/RSipe.Lib/Accounts/JoinRequests.cs`, `JoinRequestRules.cs`
- `src/RSipe.DAL/Entities/JoinRequest.cs`
- `src/RSipe.Client/Pages/People.razor`, `Components/InviteSettings.razor`, `wwwroot/js/push.js`
- `tests/RSipe.App.Tests/JoinRequestTests.cs`, `JoinRequestNoticeTests.cs`, `JoinRequestMarkupTests.cs`, `JoinRequestMigrationTests.cs`, `tests/js/join.test.mjs`
