# Access and accounts

Source: the features "Email-code login, invite-only, long sessions", "Every member sees every recipe", "Read-only share links" and "Login mail retry", 2026-12-07 to 2026-12-12. Only Roel's decisions are here.

## 1. Is the login switched on while it is built?

**Decision:** the login is built but switched off, so it can be tested without being live (Roel, 2026-12-07: "keep the login switched off in code for now"). While it was off, no login mail went out, so the temporary strict mail records on rsipe.com could stay. Changed later: the login was switched on for rsipe.com on 2026-12-10, by a separate change after the mail setup and the server checks were done (RSipe pull request 49, "Switch the login on in Production").

**Alternatives:** not recorded, to fill in with Roel.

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
- **Own sessions table (chosen):** a random token in a cookie that scripts cannot read (also accepted as a bearer token), stored only as a hash. "Sign out everywhere" works at once, no encryption keys to keep on the server, no new package. Adding passkeys later first needs an extra step: adding the framework's columns to the users table (an additive migration).
- ASP.NET Core Identity: the framework's own user store and cookie. The code flow stays custom, because its email codes are time-window codes, not single use. Adds a package and tables. The encryption keys must be kept in the data folder, or every restart signs everyone out. "Sign out everywhere" acts only at the next security check (30 minutes by default). Passkeys later follow Microsoft's documented path.

**Why:** the plan wants months-long sessions and "sign out everywhere"; the own table does both at once with the least to keep. **Undo:** passkeys can be added later with an additive migration; moving to the framework's store is a larger change.

## 4. Does the mockup fit as the design of the login screens?

**Decision:** the mockup looks fine and is the design reference. Small layout choices stay with the build. One change later: the top bar keeps the layout of the light mode, with the account button added on the right (Roel, 2026-12-08).

**Alternatives**
- **Looks fine (chosen):** the build follows the mockup (sign-in, account page, deleting an account, the admin's People page and the two mails). Fast.
- Change it first: Roel says what should change and the design waits for a second mockup. A delay before the build.

**Why:** the mockup is made for phone width, with colour contrast calculated for WCAG 2.2 AA. **Undo:** cheap, it is a design reference.

## 5. What should the feature "Every member sees every recipe" build?

**Decision:** fix it here, in one small change (Roel, 2026-12-08: "Fix it here"). On a shared device, the app now forgets the recipe list, the step timers and the half-typed recipe at every end of a session. Before, the next member on the same device could see the last member's draft names, timers or half-typed new recipe.

**Alternatives**
- **Fix it here (chosen):** the app forgets the list, the timers and the editor copy at every session end (sign-out, leaving, or any "not signed in" answer), plus tests and docs. Then the row can go Done.
- Row Done, leaks as a bug row: no build here; add one open row to "Bugs and changes". The leak stays until that row is built.
- Row Done, leave the leaks: shared devices are rare in the family, and the leak shows only names and typed text until the fresh list loads. The leak stays for good.

**Why:** the server already keeps the principle (every member sees every published recipe, only the author changes it); only the shared-device leaks were left. **Undo:** cheap.

## 6. What does a share link open for someone without an account?

**Decision:** a light page that the server draws (Roel, 2026-12-09).

**Alternatives**
- **Light server page (chosen):** one small page with name, ingredients, steps and source. Opens at once in a chat app's browser, with no app download (the app is a 2.4 MB download) and no mode without an account. The words of the screens exist twice (app and page).
- The app, read-only: the link opens the app in a read-only mode. Same look and features as for members, but every visitor downloads the app first, and the app needs a mode without an account.

**Why:** it opens at once in a chat app's browser and needs no app download or visitor mode. **Undo:** not recorded.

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

**Decision:** the page asks the server whether the code mail failed, and the server answers only "failed" or "not failed" (Roel, 2026-12-12, from the autopilot question of the feature "Login mail retry").

**Alternatives**
- **Ask for failures only (chosen):** the code request returns a random id, and every 3 s, for up to 90 s, the page asks whether that mail failed. "Not failed" is also the answer for a stranger's address and an unknown id, a failure is kept 10 minutes in memory, and a mail dropped because the day's mails ran out is not reported (anyone could use the budget up on purpose and read the members from the answers).
- Send during the request: the request waits for the mail (up to about 25 s) and answers 503 when it fails. The simplest code, but a member's answer then takes seconds and a stranger's milliseconds, so anyone could test whether an address is a member.
- Hint only: after 60 s without a sign-in, the page says "No mail yet? Send a new code". No server change and nothing shown about members, but it does not say that the mail failed.

**Why:** it tells the person about a real failure and keeps the login's rule that the answer does not show who is a member. **Undo:** cheap: the status call is new and kept in memory, so removing it changes no stored data.

## 63. Do the app and the share page share their recipe words?

**Decision:** yes: the types text, the yield text and the amount text of a line are written once, in `RSipe.Lib` (`RecipeWords`), and the app and the share page both call it with their own word lookup (Roel, 2026-12-14, from the autopilot question). Source: the maintenance pass of 2026-12-14.

**Alternatives**
- **Fix it in the maintenance PR (chosen):** one copy of the logic; the two word lists stay apart, because the server does not load the app's resource files. The existing tests of both pages cover it.
- Design it first: a row in the plan's Bugs and changes table, and decide the shape of the shared code before building.

**Why:** a change in one copy could leave the other behind. **Undo:** cheap: inline the three helpers again.
