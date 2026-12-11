# Access and accounts

Source: the features "Email-code login, invite-only, long sessions", "Every member sees every recipe" and "Read-only share links". Each record says where it comes from: "from the autopilot question" (options complete) or "from a note line" (alternatives missing, to fill in with Roel). A decision by Claude is labelled "Claude", so it can be told apart from Roel's.

## 1. Which service sends the login codes by mail?

Source: from a note line (login note, project README, Mail).

**Decision:** Migadu. 2026-12-06. Who decided is not recorded.

**Alternatives:** not recorded, to fill in with Roel. The note names no rejected option.

**Why:** low mail traffic is expected. Migadu's Micro plan allows 20 outgoing mails a day for all Roel's domains together, so another site of Roel shares that room. Migadu's usage overview (2026-11-12 to 2026-12-05, pasted by Roel on 2026-12-06) shows 1 to 12 received mails a day. Its "Sent" column shows "-" every day, which Roel read as: no sent mails recorded. Source: the project README, Mail.

**Reversible?** Not recorded.

**Review:** open.

## 2. Is the login switched on while it is built?

Source: from a note line (login note, Decisions).

**Decision:** the login is built but switched off, so it can be tested without being live. Roel, 2026-12-07 22:01: "keep the login switched off in code for now". While it was off, no login mail went out, so the temporary strict mail records on rsipe.com could stay. Changed later: the login was switched on for rsipe.com on 2026-12-10, by a separate change after the mail setup and the server checks were done (pull request #49, "Switch the login on in Production").

**Alternatives:** not recorded, to fill in with Roel. The note names no rejected option.

**Why:** a login that is off can be tested without being live. Source: the login note, Decisions.

**Reversible?** Yes: it is one setting.

**Review:** open.

## 3. How strict are the sign-in codes, and how many tries and mails are allowed?

Source: from a note line (login note, Decisions). Two parts: the code rules come from the product plan; the limits are Claude's choice.

**Decision:**
- Code rules (from the plan, who decided is not recorded): a 6-digit code, valid for 10 minutes, usable once, at most 5 tries, with limits per mail address and per visitor address.
- Limits and session length (Claude, 2026-12-07 23:41, logged for Roel to disagree with): per mail address 1 code a minute and 5 a day; per visitor address 10 code requests and 30 tries an hour; 10 mails a day for the whole app; a session ends 180 days after its last use.

**Alternatives:** not recorded, to fill in with Roel. The note names no rejected option.

**Why:** the 10 mails a day are half of Migadu's 20 a day, which another site of Roel shares. The plan says sessions last "months", and 180 days is Claude's reading of that. Source: the login note, Decisions and Findings.

**Reversible?** Yes: the numbers are settings in the code. Not recorded how.

**Review:** open.

## 4. When does the login build start, relative to the recipes feature?

Source: from the autopilot question, 2026-12-08 05:03.

**Decision:** after the first recipes pull request is merged. Roel, 2026-12-08 05:03.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **After the first recipes pull request (chosen, recommended)** | The login build waits until the recipes change with the users table and the sign-in setup is merged, then adds to it. | No second users table and no migration to redo. Login stays switched off anyway, so the wait costs nothing anyone sees. |
| In parallel, from main | Both builds start now. Login adds its own users table and sign-in setup. | Faster, but whichever change merges second must redo its migration and merge the shared files: more rework and conflict risk. |
| Login first, recipes on top | The recipes build waits for login, and the recipes design drops its own minimal version. | Changes a design Roel had approved at 23:07 the evening before. |

**Why:** one users table, no rework, no cost to anyone while the login is off. Source: the autopilot question.

**Reversible?** Not applicable: the build is done in this order.

**Review:** open.

## 5. How does the app keep people signed in?

Source: from the autopilot question, 2026-12-08 05:03.

**Decision:** RSipe's own sessions table. Roel, 2026-12-08 05:03.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Own sessions table (chosen, recommended)** | A random token in a cookie that scripts cannot read, also accepted as a bearer token, stored only as a hash. | "Sign out everywhere" works at once, there are no encryption keys to keep on the server, and no new package. Adding passkeys later first needs an extra step: adding the framework's columns to the users table (an additive migration). |
| ASP.NET Core Identity | The framework's own user store and cookie. The code flow stays custom, because its email codes are time-window codes, not single use. | Adds a package and tables. The encryption keys must be kept in the data folder, or every restart signs everyone out. "Sign out everywhere" acts only at the next security check (30 minutes by default). Passkeys later follow Microsoft's documented path. |

**Why:** the plan wants months-long sessions and "sign out everywhere"; the own table does both at once with the least to keep. Source: the autopilot question.

**Reversible?** Mostly: passkeys can be added later with an additive migration. Moving to the framework's store would be a larger change. Not recorded further.

**Review:** open.

## 6. Who may invite new people?

Source: from the autopilot question, 2026-12-08 05:03.

**Decision:** only the admin, for now. Roel, 2026-12-08 05:03, in his own words: "Admin initially". Invites by members may come later. Related, from the build (Claude, 2026-12-08): there is one admin; the admin address is a setting, and the app never removes admin rights. A second admin is out of scope.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Only the admin (chosen, recommended)** | The People page is admin-only; other people ask the admin. | One place decides who gets in. Invite mails stay well inside the app's cap of 10 mails a day. |
| Every member | Every member sees "Invite someone", for example to invite their own parent. The admin still sees every invite and member and can withdraw or remove. | More invite mails count against the shared cap. |

**Why:** one place decides who gets in, and the mail cap stays safe. Source: the autopilot question and the login note, Decisions.

**Reversible?** Yes: "every member" can be added later, as Roel said.

**Review:** open.

## 7. Does the mockup fit as the design of the login screens?

Source: from the autopilot question, 2026-12-08 05:03.

**Decision:** the mockup looks fine and is the design reference. Roel, 2026-12-08 05:03. Small layout choices stay with the build. One change later (Roel, 2026-12-08 15:31): the top bar keeps the layout of the light mode, with the account button added on the right.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Looks fine (chosen, recommended)** | The build follows the mockup (sign-in, account page, deleting an account, the admin's People page and the two mails). | Fast; layout details are left to the build. |
| Change it first | Roel says what should change and the design waits for a second version of the mockup. | A delay before the build. |

**Why:** the mockup was made for phone width, with colour contrast calculated for WCAG 2.2 AA. Source: the autopilot question.

**Reversible?** Yes: it is a design reference.

**Review:** open.

## 8. What does the app keep about people who are not members?

Source: from a note line (login note, Decisions). Both decisions are Claude's, 2026-12-08, made during the build and the review.

**Decision:**
- A sign-in code is stored with a fingerprint (hash) of the mail address, not the address itself. The app also stores a code for an address that is no member, but sends the mail only to members. So a wrong code answers the same for every address, and addresses of non-members are never stored. (Claude, 2026-12-08)
- Withdrawing an invite deletes its record, so the name and address of someone who never joined are not kept. (Claude, 2026-12-08, review fix)

**Alternatives:** not recorded, to fill in with Roel. The note names the earlier design only in passing: the original requirement stored the normalized address, and a "withdrawn" marker on invites.

**Why:** privacy of people who never joined, and no way to tell members from non-members by the answer. Source: the login note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 9. Who may see and change a recipe, and should search engines see the pages?

Source: from a note line (note "Every member sees every recipe", Decisions and Findings; the share links note, Decisions).

**Decision:**
- Every member sees every published recipe. Only the author changes it. Someone else's draft is not found. This was already built and tested before the "Every member sees every recipe" feature. Who decided is not recorded.
- No rule in the site's robots file is added, neither for the app pages nor for the share pages. Every page except the home page tells search engines not to list it. Who decided is not recorded; the date is 2026-12-08 for the app pages and 2026-12-09 for the share pages.

**Alternatives:** not recorded, to fill in with Roel. Rejected, as the notes say: a robots-file rule that forbids crawling.

**Why:** a crawler that may not fetch a page never sees its "do not list" instruction, so the page could still end up listed from links elsewhere. Source: Google Search Central, read 2026-12-08 (every-member note, Decisions).

**Reversible?** Yes.

**Review:** open.

## 10. What should the feature "Every member sees every recipe" build?

Source: from the autopilot question, 2026-12-08 18:43.

**Decision:** fix it here, in one small change. Roel, 2026-12-08 18:43: "Fix it here". On a shared device, the app now forgets the recipe list, the step timers and the half-typed recipe at every end of a session. The last two points show the problem: before this, the next member on the same device could see the last member's draft names, timers or half-typed new recipe.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Fix it here (chosen, recommended)** | One small change: the app forgets the list, the timers and the editor copy at every session end (sign-out, leaving, or any "not signed in" answer), plus tests and docs. Then the row can go Done. | A small build; the leak is closed. |
| Row Done, leaks as a bug row | No build in this feature: mark the row Done and add one open row to "Bugs and changes" for the device leaks. | The leak stays until the bug row is built. |
| Row Done, leave the leaks | Shared devices are rare in the family, and the leak shows only names and typed text until the fresh list loads. No build. | The leak stays for good. |

**Why:** the server already keeps the principle (every member sees every published recipe, only the author changes it); only the shared-device leaks were left. Source: the autopilot question.

**Reversible?** Yes.

**Review:** open.

## 11. When does the app forget a member's data on a shared device?

Source: from a note line (every-member note, Decisions).

**Decision:** at every session end, not only when a different member signs in. Claude, 2026-12-08 18:40. A signed-in member whose save gets "not signed in" also loses the typed text and sees the sign-in form.

**Alternatives:** not recorded, to fill in with Roel. Rejected, as the note says: forgetting only when a different member signs in.

**Why:** one rule, and no member number to keep and compare on the device. The cost is unsaved text after a session ends elsewhere, which is rare. Source: the every-member note, Decisions and Risks.

**Reversible?** Yes.

**Review:** open.

## 12. Should an ingredient typed in a draft show to other members?

Source: from the autopilot question, 2026-12-08 18:43.

**Decision:** hide it until a published recipe uses it. Roel, 2026-12-08 18:43: "Hide until published". Later, in the build (Claude, 2026-12-08): a lookup by ingredient number also hides such ingredients, because a member could otherwise read another member's hidden names by guessing numbers.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Hide until published (chosen, recommended)** | The ingredient picker lists the standard ingredients, ingredients in any published recipe, and those in your own recipes. Saving still reuses the same row by name. | Follows "drafts stay private". Needs one query change and tests. |
| Keep as is | The catalogue stays shared at once: every member's picker suggests it before the draft is published, and it stays after the draft is deleted. Only the ingredient name shows, never the draft itself. | Simplest: no change, but drafts are less private. |

**Why:** it follows "drafts stay private". Source: the autopilot question.

**Reversible?** Yes.

**Review:** open.

## 13. What does a share link open for someone without an account?

Source: from the autopilot question, 2026-12-09 21:47.

**Decision:** a light page that the server draws. Roel, 2026-12-09 21:47.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Light server page (chosen, recommended)** | The server shows the recipe as one small page: name, ingredients, steps, source. | Opens at once in a chat app's browser, with no app download (the app is a 2.4 MB download) and no mode without an account. The words of the screens exist twice (app and page). |
| The app, read-only | The link opens the app in a read-only mode for visitors. | Same look and features as for members, but every visitor downloads the app first, and the app needs a mode without an account. |

**Why:** it opens at once in a chat app's browser and needs no app download or visitor mode. Source: the share links note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 14. Who may make, copy and stop a recipe's share link?

Source: from the autopilot question, 2026-12-09 21:47.

**Decision:** any member. Roel, 2026-12-09 21:47. A recipe has one link, and any member can copy it, change it, stop it or make a new one.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Any member (chosen, recommended)** | Sharing is like reading: any member can share a recipe they see. | Simple, but any member can stop a link the author made. |
| Only the author | Only the author makes and stops the link. Others can copy the link once it exists. | Strictest, but other members cannot share what they see. |
| Any member, author stops | Any member makes the link; only the author (or an admin) can stop it. | The author keeps control, but the rules are more complex. |

**Why:** every member already reads every published recipe, so sharing is like reading. Source: the share links note, Decisions.

**Reversible?** Yes.

**Review:** open.

## 15. Does the public share page show the author's name?

Source: from the autopilot question, 2026-12-09 21:47. Roel answered in his own words, not with one of the two options.

**Decision:** a switch in the share panel, on by default, so members can hide the name. Roel, 2026-12-09 21:47: "I want this as a toggle upon sharing. Default is show, but users can hide". The choice is stored with the link, so it holds for everyone the link was sent to, and the page follows a change at once.

**Alternatives** (the two options the question showed)

| Option | What it is | Trade-off |
|---|---|---|
| No name (recommended) | Outsiders see the recipe and its source badge, but no member's name. | Safest when any member can share someone else's recipe. |
| Show the name | The page shows "By {name}" or "adapted by {name}", as in the app. | Gives credit, but a member's name goes to people outside the app. |

**Why:** Roel wanted credit by default, with a way to hide the name. Source: the autopilot answer and the share links note, Decisions.

**Reversible?** Yes.

**Review:** open.

## 16. Can a visitor scale the amounts on the public page?

Source: from the autopilot question, 2026-12-09 21:47.

**Decision:** no, the amounts are as written. Roel, 2026-12-09 21:47. Scaling can follow later.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **No, as written (chosen, recommended)** | The page shows the amounts for the recipe's own yield (for example "Serves 4"). No script on the page. | Simple, but visitors cannot change the number of people. |
| Yes, small script | A minus and plus stepper with a small script, with the same rounding as the app. | More work, and a script to keep in step with the app's scaling. |

**Why:** simplest, and no script on the page. Source: the autopilot question.

**Reversible?** Yes: scaling can follow later.

**Review:** open.

## 17. How is the share code stored, and does stopping a link work at once?

Source: from a note line (share links note, Decisions). Who decided is not recorded; the date is 2026-12-09.

**Decision:**
- The code is stored as plain text, not as a hash.
- The share page tells browsers and Cloudflare not to keep a copy.

**Alternatives:** not recorded, to fill in with Roel. Rejected, as the note says: storing the code as a hash.

**Why:** the share panel must show the link again, and the code only opens what the recipe page shows anyway (no account, no write). Not keeping a copy means a stop works at once, also through Cloudflare. Source: the share links note, Decisions.

**Reversible?** Not recorded.

**Review:** open.
