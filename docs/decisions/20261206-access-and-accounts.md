# Access and accounts

Source: the features "Email-code login, invite-only, long sessions", "Every member sees every recipe", "Read-only share links", "Login mail retry", "Bug list 2026-12-13", "Signed-in name missing for the whole session", "Security review fixes", "Slow first mail after an app start", "Back navigation, quit question and admin settings", "Short texts with an info button" and "Bug list 2027-01-02", 2026-12-07 to 2027-01-02. Only Roel's decisions are here.

## 1. Is the login switched on while it is built?

**Decision:** the login is built but switched off, so it can be tested without being live (Roel, 2026-12-07: "keep the login switched off in code for now"; alternatives from Roel, 2026-12-18). While it was off, no login mail went out, so the temporary strict mail records on rsipe.com could stay. Changed later: the login was switched on for rsipe.com on 2026-12-10, by a separate change after the mail setup and the server checks were done (RSipe pull request 49, "Switch the login on in Production").

**Alternatives**
- **Off until go-live (chosen):** built and tested while no login mail goes out.
- **On from the first merge:** no separate switch-on change, but login mails would go out while the strict mail records still block them.

**Why:** a login that is off can be tested without being live. **Undo:** cheap, one setting.

## 2. When does the login build start, relative to the recipes feature?

**Decision:** after the first recipes pull request is merged (Roel, 2026-12-08).

**Alternatives**
- **After the first recipes pull request (chosen):** the login adds to the users table and sign-in setup that the recipes change brings. No second users table and no migration to redo. The login stays switched off anyway, so the wait costs nothing anyone sees.
- In parallel, from main: both start now, and login adds its own users table and sign-in setup. Faster, but whichever merges second must redo its migration and merge the shared files.
- Login first, recipes on top: the recipes build waits and drops its own minimal version. Changes a design Roel approved the evening before.

**Why:** one users table, no rework, no cost to anyone while the login is off. **Undo:** not applicable, the build is done in this order.

## 3. How does the app keep people signed in?

**Decision:** RSipe's own sessions table (Roel, 2026-12-08).

**Alternatives**
- **Own sessions table (chosen):** a random token in a cookie that scripts cannot read, stored only as a hash. "Sign out everywhere" works at once, no encryption keys on the server, no new package. Passkeys later first need an additive migration for the framework's columns.
- ASP.NET Core Identity: the framework's own user store and cookie. The code flow stays custom, because its email codes are time-window codes, not single use. Adds a package and tables. The encryption keys must be kept in the data folder, or every restart signs everyone out. "Sign out everywhere" acts only at the next security check (30 minutes by default).

**Why:** months-long sessions and "sign out everywhere" at once, with the least to keep. **Undo:** passkeys need an additive migration; moving to the framework's store is larger.

## 4. Does the mockup fit as the design of the login screens?

**Decision:** the mockup looks fine and is the design reference. Small layout choices stay with the build. One change later: the top bar keeps the layout of the light mode, with the account button added on the right (Roel, 2026-12-08).

**Alternatives**
- **Looks fine (chosen):** the build follows the mockup (sign-in, account page, deleting an account, the admin's People page and the two mails). Fast.
- Change it first: Roel says what should change and the design waits for a second mockup. A delay before the build.

**Why:** the mockup is made for phone width, with colour contrast calculated for WCAG 2.2 AA. **Undo:** cheap, it is a design reference.

## 5. What should the feature "Every member sees every recipe" build?

**Decision:** fix it here, in one small change (Roel, 2026-12-08). On a shared device, the app forgets the recipe list, the step timers and the half-typed recipe at every end of a session.

**Alternatives**
- **Fix it here (chosen):** the app forgets the list, the timers and the editor copy at every session end (sign-out, leaving, or any "not signed in" answer), with tests and docs.
- Row Done, leaks as a bug row: no build here; one open row in "Bugs and changes". The leak stays until that row is built.
- Row Done, leave the leaks: shared devices are rare in the family, and the leak shows only names and typed text until the fresh list loads. The leak stays for good.

**Why:** the server already keeps the principle (every member sees every published recipe, only the author changes it); only the shared-device leaks were left. **Undo:** cheap.

## 6. What does a share link open for someone without an account?

**Decision:** a light page that the server draws (Roel, 2026-12-09).

**Alternatives**
- **Light server page (chosen):** one small page with name, ingredients, steps and source. Opens at once in a chat app's browser, with no app download (the app is a 2.4 MB download) and no mode without an account. The words of the screens exist twice (app and page).
- The app, read-only: the link opens the app in a read-only mode. Same look and features as for members, but every visitor downloads the app first, and the app needs a mode without an account.

**Why:** it opens at once in a chat app's browser and needs no app download or visitor mode. **Undo:** costly: the app would need a read-only mode without an account.

## 7. Who may make, copy and stop a recipe's share link?

**Decision:** any member. A recipe has one link, and any member can copy it, change it, stop it or make a new one (Roel, 2026-12-09).

**Alternatives**
- **Any member (chosen):** sharing is like reading: any member can share a recipe they see. Simple, but any member can stop a link the author made.
- Only the author: only the author makes and stops the link; others can copy it once it exists. Strictest, but other members cannot share what they see.
- Any member, author stops: any member makes the link; only the author (or an admin) can stop it. The author keeps control, but the rules are more complex.

**Why:** every member already reads every published recipe, so sharing is like reading. **Undo:** cheap.

## 8. Does the public share page show the author's name?

**Decision:** a switch in the share panel, on by default, so members can hide the name (Roel, 2026-12-09: "I want this as a toggle upon sharing. Default is show, but users can hide"). The choice is stored with the link, so it holds for everyone the link was sent to, and the page follows a change at once.

**Alternatives** (the two options the question showed; Roel answered in his own words)
- No name: outsiders see the recipe and its source badge, but no member's name. Safest when any member can share someone else's recipe.
- Show the name: "By {name}" or "adapted by {name}", as in the app. Gives credit, but a member's name goes to people outside the app.

**Why:** Roel wanted credit by default, with a way to hide the name. **Undo:** cheap.

## 9. Can a visitor scale the amounts on the public page?

**Decision:** no, the amounts are as written. Scaling can follow later (Roel, 2026-12-09).

**Alternatives**
- **No, as written (chosen):** the page shows the amounts for the recipe's own yield (for example "Serves 4"), with no script. Visitors cannot change the number of people.
- Yes, small script: a minus and plus stepper, with the same rounding as the app. More work, and a script to keep in step with the app's scaling.

**Why:** simplest, and no script on the page. **Undo:** cheap, scaling can follow later.

## 10. How does the sign-in page learn that the code mail could not be sent?

**Decision:** the page asks the server whether the code mail failed; the server answers only "failed" or "not failed" (Roel, 2026-12-12, from the autopilot question).

**Alternatives**
- **Ask for failures only (chosen):** the code request returns a random id; every 3 s, for up to 90 s, the page asks whether that mail failed. A failure is kept 10 minutes in memory. A mail dropped because the day's mails ran out is not reported, or anyone could use the budget up and read the members from the answers.
- Send during the request: waits up to about 25 s, 503 on failure. A member's answer then takes seconds and a stranger's milliseconds: anyone could test for members.
- Hint only: after 60 s without a sign-in, "No mail yet? Send a new code". It does not say that the mail failed.

**Why:** it reports a real failure without showing who is a member. **Undo:** cheap: the status call is new.

## 11. Do the app and the share page share their recipe words?

**Decision:** yes: the types text, the yield text and the amount text of a line are written once, in `RSipe.Lib` (`RecipeWords`), and the app and the share page both call it with their own word lookup (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **Fix it in the maintenance PR (chosen):** one copy of the logic; the two word lists stay apart, because the server does not load the app's resource files. The existing tests of both pages cover it.
- Design it first: a row in the plan's Bugs and changes table, and decide the shape of the shared code before building.

**Why:** a change in one copy could leave the other behind. **Undo:** cheap: inline the three helpers again.

## 12. Who may invite new members?

**Decision:** only the admin invites for now; invites by members may come later (Roel, 2026-12-08, from the autopilot question: "Admin initially").

**Alternatives**
- **Only the admin (chosen):** the People page is admin-only and others ask the admin. One place decides who gets in, and invite mails stay well inside the app's cap of 10 mails a day.
- Every member: every member sees "Invite someone", for example to invite their own parent. The admin still sees every invite and member and can withdraw or remove. More invite mails count against the shared cap.

**Why:** one place decides who gets in. **Undo:** moderate: one admin-only rule covers all the People calls, so invites need their own rule, and members a smaller People page. Roel says members may invite later.

## 13. Which service sends the login code mails?

**Decision:** Migadu, as in the plan (Roel, 2026-12-06, from a note line; alternatives from Roel, 2026-12-18): "I don't expect high traffic". The plan names its limit of 20 mails a day.

**Alternatives**
- **Migadu (chosen):** the mail service already in use.
- No other options were weighed: Roel's wish.

**Why:** low traffic is expected. The plan allows 20 mails a day. **Undo:** a new mail account, its DNS records and the mail settings; the code sends plain SMTP.

## 14. Does the ingredient picker show another member's draft-only ingredients?

**Decision:** no. The picker hides an ingredient from other members until a published recipe uses it (Roel, 2026-12-08, from the autopilot question).

**Alternatives**
- **Hide until published (chosen, recommended):** follows "drafts stay private". The picker lists the seed list, ingredients in any published recipe, and those in your own recipes. Saving still reuses the same row by name. One query change and API tests.
- Keep as is: the catalogue stays shared at once. Only the ingredient name shows, never the draft. Simplest, no change.

**Why:** a new ingredient typed in a draft went into the shared catalogue at once, so every member's picker suggested it before the draft was published. **Undo:** cheap, one query.

## 15. When does the app ask again who is signed in after a failed call?

**Decision:** after 2, 5, 15 and 30 seconds, then every 60, until the answer is a 200, 401 or 404; it pauses while the API is unreachable (Roel, 2026-12-18, from the autopilot question: "Back off, then every minute").

**Alternatives**
- **Back off, then every minute (chosen):** a tab that stays open fixes itself; at most one call a minute per open app.
- Three tries, then wait for the foreground or the API to come back: fewer calls, but a visible desktop tab can stay unknown.
- No timer: each page asks when it needs the member.

**Why:** a desktop tab never gets another trigger. **Undo:** easy, a code change.

## 16. What does the app know about the member while the call has not answered?

**Decision:** the member id is kept on the device next to the name and role; an older entry still reads, and Remove stays hidden until the id is known (Roel, 2026-12-18, from the autopilot question: "Keep your id on the device").

**Alternatives**
- **Keep the id on the device (chosen):** pages know the member from the first screen, also when the call is slow or fails.
- Only hide Remove and show a loading shape until the call answers.
- Leave the pages as they are.

**Why:** the group page showed Remove on the member's own row. **Undo:** easy; an older app reads the id as part of the name until the next answer rewrites it.

## 17. Does the start screen's recipe list ask again on its own too?

**Decision:** yes, on the same schedule, with no new button (Roel, 2026-12-18, from the autopilot question: "Yes, same retry").

**Alternatives**
- **Same retry (chosen):** the same gap, and nothing changes on screen.
- Add a Try again button to the list.
- Treat it as a row of its own in the bugs table.

**Why:** a visible desktop tab kept the "couldn't load" note. **Undo:** easy, a code change.

## 18. Does the admin role follow the `Login:AdminEmail` setting?

**Decision:** yes, at each start with the login on: that member gets it, everyone else loses it (Roel, 2026-12-22, from a note line: fix every point the security review advises; alternatives from the note).

**Alternatives**
- **Follow the setting (chosen):** one place says who is admin. A wrong address takes the role from the admin until the setting is fixed and the app restarts.
- A "Make member" button on the People page: a person takes the role away by hand, so after the setting changes the old admin keeps it until someone does.

**Why:** an old address stayed admin after the setting changed. **Undo:** easy, a code change.

## 19. How long does an invite work?

**Decision:** 30 days after its last mail, or after it was made when no mail went; "Send again" renews it (Roel, 2026-12-22, from a note line: fix every point the security review advises; alternatives from the note).

**Alternatives**
- **30 days (chosen):** whoever holds that mailbox much later can't join. A late guest needs a new mail from the admin.
- No end: the invite works for whoever holds the mailbox years later.

**Why:** an open invite is a way into the app. **Undo:** easy, one number.

## 20. Does a sign-in get a maximum age?

**Decision:** one year from the sign-in (Roel, 2026-12-22, from the autopilot question). It builds on [record 3](#3-how-does-the-app-keep-people-signed-in).

**Alternatives**
- **One year (chosen):** every member signs in again with a mailed code once a year. Unsent work stays on the device.
- No maximum age: a session that is used now and then, also a stolen one, lives for ever.

**Why:** a session used once in 180 days had no end. **Undo:** easy, one number.

## 21. May the admin delete another member's recipe?

**Decision:** yes, any published one; another member's draft stays hidden from the admin (Roel, 2026-12-22, from a note line: fix every point the security review advises; alternatives from the note).

**Alternatives**
- **The admin deletes a published recipe (chosen):** from the recipe page's More menu, with the author's question. The variations others added to it go too.
- Only the author deletes: a recipe that must go waits for its author, or a change by hand in the database.

**Why:** the admin runs the app and had no way to remove a recipe. **Undo:** easy, a code change; a deleted recipe returns only from a backup.

## 22. How does the sender skip a silent address of the mail server?

**Decision:** the next address after 2 s, taking turns between IPv6 and IPv4 (Roel, 2026-12-23, from the autopilot question).

**Alternatives**
- **Next one after 2 s (chosen):** a dead IPv6 route costs about 2 s, little code.
- Side by side, a next address every 250 ms and the first answer wins: about 0.25 s, but longer code that must close the losing connections.
- IPv4 only: the least code, but it helps only when IPv6 is the cause, and a silent IPv4 address still uses up the 12 s.

**Why:** the addresses normally answer in 30 to 63 ms, and MailKit gives the first one all 12 s. **Undo:** cheap, one class.

## 23. Does the app also connect to the mail server at its start?

**Decision:** no, log first, and decide after the next slow mail (Roel, 2026-12-23, from the autopilot question).

**Alternatives**
- **No, log first (chosen):** no code that may turn out not to help.
- Yes, one connection without a login or mail after each start: also gives connect times in the log at every deploy.

**Why:** the failure of 23 Dec came 8 minutes after a start, so a connect at the start may not have helped. **Undo:** cheap, add the connect later.

## 24. Does the TLS handshake share the try's 12 s with the lookup and the connects?

**Decision:** yes, the lookup, the connects and the TLS handshake with the greeting of one try share the 12 s, so two tries stay under Apache's 30 s (Roel, 2026-12-23, change request on RSipe pull request 22, "Slow first mail after an app start").

**Alternatives**
- **One shared 12 s per try (chosen):** a try ends after 12 s whatever hangs in its connect step, and two tries with the 1 s pause take about 25 s.
- The handshake keeps its own 12 s on top: a slow connect plus a silent handshake takes up to 24 s a try, about 49 s over two tries, over Apache's `ProxyTimeout` of 30 s.

**Why:** an invite is mailed inside the admin's request, and Apache cuts a request that runs longer than 30 s before the app answers. **Undo:** cheap, one budget in `SmtpMailSender`.

## 25. Where do the admin's parts go on the account page and Settings?

**Decision:** in a block "Admin" on both pages: People and invites, Swaps and Ingredients on the account page, the join request switch at the end of Settings. The name shows "(admin)" after it in gray, and the line "Admin" or "Member" goes for everyone (Roel, 2026-12-25, own words and the autopilot question with pictures).

**Alternatives**
- **A block on both pages (chosen):** the admin's settings stand apart from everyone's.
- The account page only: the join request switch stays with the other notifications.

**Why:** Roel wants the admin's settings apart from everyone's. **Undo:** easy, markup only.

## 26. What is in sight before someone deletes their account?

**Decision:** three lines (what is deleted, that published recipes stay, that it can't be undone) and a closed list "Everything that happens" with all 14 facts (Roel, 2026-12-25, from the autopilot question).

**Alternatives**
- **Three lines and a list to open (chosen):** the page asks its question without a wall of text.
- Keep the full list with shorter words: nobody can miss a fact, but it stays the longest text in the app.

**Why:** Roel's pick. **Undo:** easy, one page.

## 27. Does a mail get a second try after a failed TLS handshake?

**Decision:** yes (Roel, 2027-01-02, from a note line: fix the cause after reading the log).

**Alternatives**
No other options were weighed: Roel's wish.

**Why:** the log showed no second try, and a code asked 59 s later went through; why the handshake failed is not proven. A wrong certificate still fails at once: a second try can't fix it. **Undo:** cheap, one rule in `SmtpMailSender`.
