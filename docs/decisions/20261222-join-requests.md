# Join requests

Decisions for [join requests](../features/join-requests.md): where the form stands, how the admin hears about a request, what the notification says, and how long a request is kept.

## 1. Where does the form to ask for an invite stand?

**Decision:** in its own section at the end of the landing page, with a link at the top (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Own section at the end (chosen, recommended):** the top stays short for people with an invite; others jump down.
- In place, under the Install button: nobody jumps, but the long form stands at the top for everyone and pushes the pictures down.

**Why:** most visitors of the page come with an invite. **Undo:** easy: the two pages and the stylesheet.

## 2. When does the admin get an email with the open requests?

**Decision:** only for requests that no device got a notification for, at most 3 a day, 8 hours apart, and none once 5 mails went out that day (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Only without a notification (chosen, recommended):** fewer mails.
- Always next to the notification: you can't miss one, but up to 3 fewer mails for sign-in codes.
- No list emails: the least to build, but with notifications off a request shows only in the app.

**Why:** strangers cause these mails, and all mails share a limit of 10 a day. **Undo:** easy.

## 3. Which switch turns on the notification about a request?

**Decision:** a switch of its own, for the admin only (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Own switch (chosen):** the two notifications go on and off apart; one more setting to store.
- Share the "Group invitations" switch (recommended then): no extra setting to store.

**Why:** not given. **Undo:** easy: the column stays.

## 4. How long does RSipe keep a request?

**Decision:** until it is approved or declined, at most 30 days (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **30 days, or until answered (chosen, recommended):** no data stays of someone who did not join.
- Keep a declined one 30 days and ignore repeats: stops someone who keeps asking, but keeps data of a person you turned down.
- Keep it until you answer, without an end: nothing gets lost, but spam stays.

**Why:** 30 days is how long an invite works. **Undo:** easy: deleted requests don't come back.

## 5. What does the notification about a request say?

**Decision:** no name, in words such as "Someone has requested access to RSipe" (Roel, 2026-12-23, his own answer to the autopilot question).

**Alternatives**
- **No name, in his style (chosen):** Chrome on the phone showed "Possible spam" for his example, so it is "There is a new request to join RSipe." ("Er is een nieuwe aanvraag voor RSipe."), which it showed.
- "Open RSipe to see who it is." (recommended then): showed on the phone.
- The name only when two or more wait: showed on the phone with three waiting.
- The name always, as first asked: Chrome may show "Possible spam" for one request.

**Why:** not given. **Undo:** easy: one text in `JoinRequestNoticeText`; check new words on a phone first.
