# Look, language and install

Source: the design questions of the features "Light mode" (2026-12-08), "Finish Dutch and English interface" (2026-12-08), "PDF export via print layout" (2026-12-08) and "Dish photo and box photo" (2026-12-10), plus the notes of those features and of the "Install page" (2026-12-07, notes only). Each record says where it comes from: "from the autopilot question" (options complete) or "from a note line" (alternatives missing). A decision marked "Claude" was made by Claude, not by Roel.

## Install page

## 1. When does the install page go live?

**Decision:** as soon as it is built. Roel, 2026-12-07 17:28. The page says RSipe is still being built and is invite-only.

**Alternatives:** not recorded, to fill in with Roel. The note lists nothing as rejected.

**Why:** family and the iPhone tester can then install the early app and try the steps. Source: the install-page note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

**Source:** from a note line.

## 2. What colours does the install page have, and does the rest of the product follow?

**Decision:** a blue accent on a neutral dark background. Roel, 2026-12-07 17:32. The whole product gets the same palette (Roel, 17:56): the app in the same piece of work, the "service down" page as a later follow-up. The placeholder app icons were redrawn in the new colours (Claude, 2026-12-07), and got new file names so an installed app picks them up.

**Alternatives:** not recorded, to fill in with Roel. The note names only what was replaced: orange on a blue-tinted dark background.

**Why:** Roel said the orange "reminds me too much of your color scheme". The text colours were checked with the contrast formula: normal text 15.3:1, muted text 7.2:1, the blue accent 6.7:1 on the dark background. Source: the install-page note, Decisions. Light mode was added later (see section 5).

**Reversible?** Yes: a colour change. An installed phone app shows a changed icon only after it updates, and an iPhone Home Screen icon keeps the old picture until it is added again (note).

**Review:** open.

**Source:** from a note line.

## 3. Should the page also download the app in the background?

**Decision:** yes. Roel, 2026-12-07 17:28 ("Pre-download is part of this piece"). It does not do this on iPhone and iPad, and not when the phone has Data Saver on. Who chose those two exceptions is not recorded: they are in the design's scope.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** the app downloads itself on its first start (2762 KiB on the main version at the time); the page can do it earlier. Source: the install-page note, Feature.

**Reversible?** Not recorded.

**Review:** open.

**Source:** from a note line.

## 4. What steps does the page show for iPhone and iPad, and are they tested?

**Decision:** iPad gets its own steps (Roel, 2026-12-07 17:56: a tablet in the kitchen suits cooking mode, and it costs a few lines of text). iPhone and iPad keep their steps without a test on a real device: "Keep the steps, skip the test" (Roel, 18:08), because nobody can test on an iPhone now. Claude's choice, 2026-12-07: iPhone users add the app from the install page itself, with a safety net that moves a saved page on to the app, and a first step "Open RSipe" only if the iPhone check fails.

**Alternatives:** not recorded, to fill in with Roel. Only the rejected "test on a device first" is named.

**Why:** the steps come from Apple's own help pages. A device check waits until after the release, and any iPhone check goes in the Apple device checks file. Source: the install-page note, Decisions.

**Reversible?** Yes: the steps are text. ⚠️ UNCERTAIN: whether the steps work on a real iPhone or iPad (requires human review).

**Review:** open.

**Source:** from a note line.

## 5. Which small choices did Claude make on the install page?

**Decision (Claude, 2026-12-07):**

- The installed app keeps its start address; opening the install page from an installed app moves on to the app.
- The page has no "is it installed?" check and no detection of in-app browsers (Instagram, Facebook). A line of text covers both.
- Dutch Android text says "startscherm", as Google and Firefox do; the iPhone and iPad text says "beginscherm", as Apple does.

**Alternatives:** not recorded, to fill in with Roel. The note names two rejected options: making the app's area the whole site (every rsipe.com link would then open in the installed app, also pages that cannot work offline), and the two checks above (both need code or a change to the app's install file for small gain).

**Why:** fewer steps and less code for family. Source: the install-page note, Decisions.

**Reversible?** Yes, each is a small change.

**Review:** open.

**Source:** from a note line.

## Light mode

## 6. How does someone pick light mode?

**Decision:** three choices: "Same as device", "Light" and "Dark", with "Same as device" as the default. Roel, 2026-12-08 06:15, in his own words: "Dark/Light/Same as device (phone or computer) and the same as device should be the default (dark in my case)." This replaces the plan's "dark by default". The choice is kept per device.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Dark / light / same as device (chosen, with "same as device" as default)** | Three choices. "Same as device" follows the phone or computer and changes with it. | Needs a small menu instead of a one-tap button. |
| Dark/light switch (recommended in the question) | Dark until you pick light; the phone's own setting is ignored. | Simplest and one tap, but a phone set to light never gets light by itself. |
| Follow the phone only | No switch: light when the phone is set to light. | Most phones in light mode would get light by default, against "dark stays the default". |

**Why:** Roel's answer. Source: the autopilot question and the light-mode note, Decisions.

**Reversible?** Yes: the default and the choices live in one small piece of code.

**Review:** open.

**Source:** from the autopilot question.

## 7. Where does the theme choice go?

**Decision:** in the top bar, at the left, for now. Roel, 2026-12-08 06:15: "Go with your suggestion for now, but later I want to move it to a Settings page." The plan got a later item for the Settings page. With three choices the button opens a small menu.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Top bar, left (chosen, for now)** | A sun or moon button (44 px) in the free left spot. | One tap, on every screen, also before login exists. |
| On "About this version" | A line on that page. | Calmer, but hard to find. The build would wait for the recipes work. |
| On the account page | Next to other personal settings. | The page only exists once login is on, so nobody could use light mode until then. |

**Why:** it works on every screen right away. Source: the autopilot question.

**Reversible?** Yes: Roel already plans the move to a Settings page.

**Review:** open.

**Source:** from the autopilot question.

## 8. Which pages get light mode?

**Decision:** the app only. Roel, 2026-12-08 06:15. The install page and the "service down" page stay dark. The down page's security rules block the script and styles needed to read the choice, and its new palette was already a later follow-up (Roel, 2026-12-07 17:56).

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **The app only (chosen)** | The app follows the choice. | People see the install page once, before they could choose. |
| The app and the install page | The install page reads the same stored choice. | More work: its colours move to a shared palette, and four install views must be tested in both modes. |

**Why:** less work for a page people see once. Source: the autopilot question.

**Reversible?** Yes, at the cost of that extra work.

**Review:** open.

**Source:** from the autopilot question.

## 9. Which light colours does the app use?

**Decision:** the colours as drawn in the mockup. Roel, 2026-12-08 06:15: "I can't see it right now but you can continue and I'll do some steering later. So, approve as drawn." Roel may still change them after he has looked.

**Alternatives** (every text pair at least 4.5:1, computed)

| Option | What it is | Trade-off |
|---|---|---|
| **Approve as drawn (chosen)** | Light grey background, slightly lighter grey bars and cards, no bright white. | The build computes every pair again and runs the accessibility check on every screen in light mode. |
| Lighter background | Closer to white. | Still passes: accent 5.7:1, muted text 6.1:1. |
| Darker grey background | Softer, less glare. | Still passes: accent 4.9:1, muted text 5.4:1. |

**Why:** Roel asked for the same blue accent and no bright white (2026-12-07 22:46). The normal blue is only 2.4:1 on a light background, so text and buttons use a darker shade of the same blue. Source: the autopilot question and the light-mode note.

**Reversible?** Yes: the colours are one block, and a test checks every colour pair.

**Review:** open.

**Source:** from the autopilot question.

## 10. Which small look choices did Claude make for light mode?

**Decision (Claude, 2026-12-08):**

- One accent blue per theme, not a second one for button fills. A darker shade of the same hue works in both roles in light mode.
- Neutral grey, no cream, because of Roel's rule against Claude's own cream palette and his move away from tinted colours.
- The start animation keeps its normal blue in both themes.
- The phone app's own colours (shown in the status bar and while starting) stay dark: one file serves every user, and no way was found to give it a light pair. The status bar of the installed app does follow the choice (checked on one Android phone, 2026-12-08).
- Placeholder text in input fields now uses the muted text colour. The browsers' own grey was under 4.5:1 on light cards. This also changes dark mode in Chromium from 3.41:1 (failing on the main version) to a readable grey: a deliberate change.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** accessibility and a clean look. Source: the light-mode note, Decisions.

**Reversible?** Yes, each is a colour edit.

**Review:** open.

**Source:** from a note line.

## Language

## 11. Which language does the app pick?

**Decision:** the app uses the same rule as the install page: the first Dutch or English entry in the browser's list of languages decides; no match gives English. A browser set to German first and Dutch second gets Dutch in both. Source of the request: Roel's brief, 2026-12-07 22:46. Only people with another language first see a change.

**Alternatives:** not recorded, to fill in with Roel. The note names only the old rule (the browser's first language only), and says a manual language switch is not in the plan.

**Why:** the install page and the app could give different languages for the same browser. Source: the finish-Dutch-and-English note, Feature.

**Reversible?** Yes: a few lines of code.

**Review:** open.

**Source:** from a note line.

## 12. How is the language rule proven, and how much may the tests cost in CI?

**Decision:** a small automatic test of the rule runs in the existing build job, with no new job and no extra installs. Roel, 2026-12-08 06:18: "be sure to keep the running time of the GitHub Actions pipeline down. Don't make it balloon, I'm on a free plan". The pull request names the build job's time before and after.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Automatic test in CI (chosen)** | 9 language cases run by a small Node test after the main tests. Plus one run in Edge and Firefox. | A later change to the rule fails CI. It is the first JavaScript test in CI. |
| Local run only | Only the Edge and Firefox run, once on the branch. | No new CI step, but a later change to the rule is not caught. |
| Shared case list | As the Node test, and the install page's test reads the same case list. | More change: that test moves its cases to a shared file. |

**Why:** a lasting test catches later changes. Source: the autopilot question and the note, Decisions. The same CI-time rule is in the project README, Settled.

**Reversible?** Yes.

**Review:** open.

**Source:** from the autopilot question.

## 13. Which text files must have a Dutch version?

**Decision:** every English text file under the source folder must have a Dutch partner with the same keys, and the other way round. Roel, 2026-12-08 06:18. A missing Dutch text then fails a test, instead of quietly showing English.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Every pair (chosen)** | Each English file needs a Dutch partner. | A later file, for example for login mails, is checked without a test change. About the same code. |
| Only the main texts | Only the one main pair, as the note asked. | A new text file needs its own line in the test. |

**Why:** it covers later files for free. Source: the autopilot question.

**Reversible?** Yes.

**Review:** open.

**Source:** from the autopilot question.

## Printing

## 14. How does a printed recipe look?

**Decision:** layout B: ingredients in a narrow column beside the steps, as in a cookbook. Roel, 2026-12-08 21:46. He chose it against the recommended layout A, on one condition: the design must handle Firefox's column behaviour over a page break and the empty left strip on page 2 of a long recipe, and a print check must prove both.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **B: ingredients beside steps (chosen)** | Ingredients on the left, steps on the right. | Firefox prints side-by-side columns less reliably over a page break (it can leave a gap), and page 2 of a long recipe has an empty left strip. |
| A: one column (recommended) | Name and details, then ingredients in two narrow columns, then the steps at full width. | Reads top to bottom and prints the same in Chrome, Firefox and Safari. A long recipe runs onto page 2 with no empty strip. |

Both fit a usual recipe (14 ingredient lines, 8 steps) on one A4 page.

**Why:** Roel's choice; the checks that came from his condition were built. Source: the autopilot question and the print-layout note, Decisions.

**Reversible?** Yes: print layout is one separate set of rules. Moving from B to A is a rewrite of those rules, not of the app.

**Review:** open.

**Source:** from the autopilot question.

## 15. What does the Print button look like?

**Decision:** a round printer icon (44 px) next to Edit, named "Print" or "Afdrukken" for screen readers and as a tooltip. Roel, 2026-12-08 21:46. It shows for every member and opens the print dialog, where "Save as PDF" is one of the choices.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Printer icon next to Edit (chosen)** | Round icon button. | Fits the top row in both languages. |
| Text button next to Edit | Outline button with the icon and "Print" / "Afdrukken". | Clearest label, but in Dutch the Edit button drops to a second line on a phone. |
| Text button under the steps | A wide "Print or save as PDF" button at the end of the recipe. | Room for a clear label, but people find it only after scrolling past the steps. |

**Why:** on a 390 px phone the top row has about 358 px; Dutch text buttons need about 394 px (estimated, not measured). Source: the autopilot question.

**Reversible?** Yes.

**Review:** open.

**Source:** from the autopilot question.

## 16. What happens in the iPhone or iPad Home Screen app, where printing does nothing?

**Decision:** the button stays. If no print starts within a second, the page says printing does not work in the app yet and to open RSipe in Safari to print. Roel, 2026-12-08 21:46. When Apple fixes iOS, the notice stops by itself.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Notice if no print starts (chosen)** | Shown only in an iPhone or iPad Home Screen app. | Heals itself when Apple fixes iOS. |
| Hide the button in that app | No Print button there; every browser keeps it. | It stays hidden after Apple fixes iOS, until the code changes. |
| Server-made PDF in this feature | PDF generation on the server, so iPhone app users get a PDF too. | Much bigger: a PDF library or a headless browser on the server, with its own design. |
| Leave it | The button does nothing in that app. | Simplest, but a silent failure. |

**Why:** on iOS 27 print does nothing in a Home Screen app (Apple's open bug report, WebKit 327504, open since 13 Oct 2026: no print sheet, no error). Safari on the iPhone still prints. The plan said: if iPhone users report this, add a server-made PDF later. Source: the autopilot question. Roel has no Apple device, so the iPhone check is in the Apple device checks file.

**Reversible?** Yes.

**Review:** open.

**Source:** from the autopilot question.

## 17. Which small print choices were made?

**Decision:**

- A Print button exists at all, not only the browser's menu, because the installed Android app has no browser menu and "Save as PDF" would otherwise be out of reach. It is for every member, because printing only reads the recipe. (Claude, 2026-12-08)
- Timers, cooking-mode buttons and other app screens are left off the paper. This was in Roel's brief (2026-12-08). Buttons that look like links ("New recipe") are hidden too, found in review (Claude, 2026-12-09).
- The page title becomes the recipe's name, so the saved PDF gets a useful file name. (Claude, 2026-12-08)
- No server-made PDF in this feature: the plan makes it a later step. (Claude, 2026-12-08)
- The page title may stay in the browser's history, so a recipe name (also a draft's) may stay there. Accepted in review (Claude, 2026-12-09), kept because the title requirement is decided. Recipe names are not personal data under the privacy rules. ⚠️ UNCERTAIN whether Chrome keeps a title set after navigation (not tested; requires human review). The alternative is to set the title only while printing, which also changes the file-name check.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** see each line. Source: the print-layout note, Decisions.

**Reversible?** Yes, each is a small change.

**Review:** open.

**Source:** from a note line.

## Photos

## 18. Where does the server keep the photos?

**Decision:** in a folder on the server's disk, with a row per photo in the database. Roel, 2026-12-10 09:28, against the recommended option. The folder sits inside the app's data folder, so the app's sandbox needs no change.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **In a folder on disk (chosen)** | As the plan said. | The database stays small. The backup scripts, the copy before each migration and the restore steps must take the photo folder too, with steps for Roel on the VPS and the home server, and a clean-up for files whose recipe is gone. |
| In the database (recommended) | A photo table with the picture bytes. | Backups and restore keep working as they are, with no server steps. The database grows by at most 900 KiB per photo, and every copy (30 on the home server, up to 5 on the VPS) holds all photos. |

**Why:** Roel's choice; the plan already said "on disk". Source: the autopilot question and the dish-photo note, Decisions. Backups of the photos were built in this feature: a nightly photo copy to the home server with a size limit of 2 GiB (Claude, build).

**Reversible?** Not recorded.

**Review:** open.

**Source:** from the autopilot question.

## 19. Where do photos show?

**Decision:** on the recipe page, on the list cards (also in search results), and on the shared page. Not on the printed page. Roel, 2026-12-10 09:28. The shared link's chat preview uses the photo (already in the plan).

**Alternatives** (the question let Roel pick every place)

| Place | Chosen? | What it is, and the trade-off |
|---|---|---|
| Recipe page | Yes | At the top, under the title, at full column width. |
| List cards | Yes | A small square on each card. The browser uploads a small second version for it. Makes the build bigger. |
| Shared page | Yes | At the top of the read-only page, as well as in the chat preview. |
| Printed page | No | The print layout is dark ink on white to save ink, and a photo costs a lot of ink. |

**Why:** Roel's choice. Source: the autopilot question.

**Reversible?** Yes: each place can be added or removed on its own. Photos on the print page can be added later.

**Review:** open.

**Source:** from the autopilot question.

## 20. Is the box photo built now, together with the dish photo?

**Decision:** yes, both now. Roel, 2026-12-10 09:28. The box photo field only shows for a product recipe. A product recipe's card shows the box photo; its page shows both.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Yes, both now (chosen)** | Same table and upload, with a kind. | Small extra effort. |
| Dish photo only | The box photo stays in the plan as its own row for later, for example with the barcode scan. | Less to build now. |

**Why:** small extra effort, same code. Source: the autopilot question.

**Reversible?** Yes.

**Review:** open.

**Source:** from the autopilot question.

## 21. How big may a photo be, and what does it carry?

**Decision:** the browser makes the photo small before upload: at most 1600 px on the long edge, at most 800 KiB; a second version for the cards of at most 320 px and 120 KiB. No location data or other hidden data in the picture. The server checks again and refuses a file that carries any. At most 30 uploads per member per hour. Source of the size and location rule: the product plan ("small enough for a phone and without location data"); the numbers and the limit were chosen in the design (Claude, 2026-12-10).

**Alternatives:** not recorded, to fill in with Roel.

**Why:** a smaller photo costs less storage and mobile data. The upload limit only stops a runaway client. Source: the dish-photo note, Feature and Decisions.

**Reversible?** Yes for the numbers. A photo already stored keeps its size.

**Review:** open.

**Source:** from a note line.

## 22. How long are replaced or removed photos kept?

**Decision:** 30 days, then a daily clean-up deletes them. Claude, 2026-12-10.

**Alternatives:** not recorded, to fill in with Roel. The note names deleting at once as the rejected option.

**Why:** a restored backup then still finds its photos. Source: the dish-photo note, Decisions.

**Reversible?** Yes. Not recorded what changing it costs.

**Review:** open.

**Source:** from a note line.

## 23. Which picture does a shared link's chat preview show?

**Decision:** the dish photo, else the box photo, else the app icon. Claude, 2026-12-10. The plan already settled that the preview uses the photo. A recipe without photos previews as today. A shared photo is never cached by the browser, so a stopped link stops serving at once.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** the fallback keeps recipes without photos looking as they do now. Source: the dish-photo note, Decisions.

**Reversible?** Yes.

**Review:** open.

**Source:** from a note line.

## 24. Where in the editor are the photo fields?

**Decision:** on page 1 of the editor, next to the name and the source, because the box photo belongs with the product source. Claude, 2026-12-10. Only the author sees them. When the author changes a product recipe to another kind of source, the box photo is removed on save, with a note.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** see the decision. Source: the dish-photo note, Decisions and Feature.

**Reversible?** Yes.

**Review:** open.

**Source:** from a note line.

## 25. Do member photos stay in the browser after sign-out?

**Decision:** not decided by Roel. Claude's advice, 2026-12-10 (review round 1): member photos keep their long browser-cache setting, so they stay in the browser's own cache after sign-out. This is written in the photo and login docs, and listed in the notes for Roel as a decision.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** a new photo gets a new name, so a cached photo is never out of date. Source: the dish-photo note, Decisions ("advice, not confirmed by Roel").

**Reversible?** Yes, at the cost of slower photo loading.

**Review:** open.

**Source:** from a note line.
