# Hosting, logging and delivery

Source: the walking skeleton (first deploy, 2026-12-06 and 2026-12-07), the start-time work, the two bug lists (2026-12-07 and 2026-12-09), logging, the docs folder, the public repo and build minutes question, the CI restore fix, the package warning bump and the Edge launch helper. Per record:

- From the autopilot question (options complete): 14 to 17 (bug lists), 23 to 28 (logging), 32 to 34 (SDK pin, SDK updates, Windows lock files).
- From a note line (alternatives missing, to fill in with Roel): 1 to 13, 18 to 22, 29 to 31, 35 to 40. Where the note says what was rejected, that is listed.

Who decided is named per record. "Claude" means Claude chose it on its own and Roel can still overrule it, unless the record says Roel agreed.

## Where the app runs

### 1. Which database does RSipe use?

**Decision:** SQLite. Roel, 2026-12-06.

**Alternatives:** not recorded, to fill in with Roel. The note names two rejected routes: the Pomelo database provider (a MySQL provider; it had no release for EF Core 10, newest 9.0.0, checked 2026-12-06) and staying on EF Core 9 (out of support since 2026-11-10, with .NET 9).

**Why:** SQLite uses Microsoft's own EF Core 10 provider, needs no database server or password, and a backup is one file. Source: the walking skeleton note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

### 2. Where does the app run, and under which name?

**Decision:** on the existing server that also hosts {other-site}, as its own virtual server with its own user and its own port, behind Apache and Cloudflare. rsipe.com is the app; rsepi.com redirects to it through Cloudflare. Roel, 2026-12-06 (the product plan says so).

**Alternatives:** not recorded, to fill in with Roel. The note only says this reverses an older idea in the server plan for .NET apps: there, rsepi.com would get its own app and rsipe.com would only redirect to it.

**Why:** the product plan names rsipe.com as the app. The server had room: on 2026-12-06 at 23:02, 6.3 of 7.7 GiB of memory was free (quiet evening) and 7.9 of 96 GB of disk was used. The app's own memory use was not measured yet. Source: the walking skeleton note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

### 3. How much disk may RSipe use on the shared server?

**Decision:** a quota of 50 GiB for rsipe.com. Roel asked for a high quota; Claude picked the number. 2026-12-07.

**Alternatives:** not recorded, to fill in with Roel. The note says an earlier quota of 2 GiB was left on by mistake. {other-site} has no quota.

**Why:** a quota stays, so RSipe cannot fill the disk that {other-site} shares. Source: the server plan for rsipe.com, Decisions.

**Reversible?** Not recorded.

**Review:** open.

### 4. How strict is the secure link between Cloudflare and the server?

**Decision:** Cloudflare on "Full (strict)" for rsipe.com. Claude, 2026-12-06, as an assumption in the skeleton note.

**Alternatives:** not recorded, to fill in with Roel. The note says {other-site} is still on plain "Full".

**Why:** the server gets a valid certificate (Let's Encrypt), so strict works, and security comes first. Source: the walking skeleton note, Assumptions.

**Reversible?** Not recorded.

**Review:** open.

### 5. Which address is the real one: rsipe.com or www.rsipe.com?

**Decision:** www.rsipe.com redirects to rsipe.com with a 301 at Cloudflare, keeping the path. Claude proposed it on 2026-12-06; Roel agreed the plan on 2026-12-07 and can still overrule it.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** the product plan wants one origin, and an app installed from www would be a second app with its own storage. Source: the server plan for rsipe.com, Proposals.

**Reversible?** Not recorded.

**Review:** open.

### 6. How do the web server settings get onto the server?

**Decision:** the settings sit in one file that Roel installs by hand, and the website in {admin-panel} only holds one line that includes it. Claude proposed it on 2026-12-06; Roel agreed the plan on 2026-12-07.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **One file, installed by hand (chosen)** | The settings file, the service file and the deploy script are installed by hand and change rarely. A change is one install command and a reload. | Roel installs the file again after each change in the repo. {admin-panel} can lose only one line. |
| Whole block pasted in {admin-panel} | As {other-site} does it. | One place less, but every change is a paste in the screen. Not taken. |
| The deploy installs the fallback page every time | Each deploy puts the page on the server. | Updates itself, but ties every release to a file that rarely changes. Not taken. |

**Why:** fewer risks on a server shared with another site. Source: the server plan for rsipe.com, Proposals and Simpler routes weighed.

**Reversible?** Not recorded.

**Review:** open.

### 7. What does a visitor see when the app is stopped or restarting?

**Decision:** the fallback page and the "retrying" banner are part of the first release. Apache shows a plain "RSipe is back in a moment" page with status 503. An app that is already installed keeps running from its cache and shows "Can't reach RSipe, retrying...". Roel, 2026-12-06.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** the plan wants the app to survive a short outage. The Apache settings went in during the same server session. Source: the walking skeleton note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

### 8. What does a visitor see when the app hangs or crashes?

**Decision:** Cloudflare's own 502 page, not ours. Roel, 2026-12-07.

**Alternatives:** not recorded, to fill in with Roel. The note names one rejected route: a small script that answers 503 instead. It needs scripts switched on for rsipe.com, and Apache's documents do not say it replaces a 502.

**Why:** Apache answers 503 only when the app refuses the connection. For a hang or a crash it answers 502, and Cloudflare's Free plan replaces an origin 502 with its own page. The installed app shows its "retrying" banner in every case. Source: the server plan for rsipe.com, Decisions and Found while planning, points 2 and 7.

**Reversible?** Not recorded.

**Review:** open.

### 9. Who may reach the server directly?

**Decision:** Apache answers rsipe.com only to Cloudflare's addresses, whether the repo is private or public. Roel picked this at 2026-12-08 23:15 ("option 3").

**Alternatives:** not recorded, to fill in with Roel (the question's option list was not kept). The note names one rejected route: Cloudflare's "Authenticated Origin Pulls" for the whole zone. It is on the Free plan and would also stop requests from another Cloudflare account, but it needs a certificate set up at Cloudflare and in Apache. Claude judged it out of scope, 2026-12-08 23:33.

**Why:** on 2026-12-08, a call that skipped Cloudflare and went straight to the server IP got the app (HTTP 200). Anyone who finds the IP could do that, also with a private repo. A monthly check compares the allowed ranges with Cloudflare's lists (about 1 billed minute), because Cloudflare adds a range to its lists before it uses it. The server steps come after the merge. Source: the public repo note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

### 10. Should app.rsipe.com also work, as a redirect?

**Decision:** yes, only as a redirect to rsipe.com/app. Two settings in Cloudflare, no code. Roel, 2026-12-07.

**Alternatives** (from the bug list question, 2026-12-07)

| Option | What it is | Trade-off |
|---|---|---|
| **Include it in this batch (chosen)** | A DNS record "app" and a redirect rule (301, path and query kept). The Free plan allows 10 redirect rules per zone and rsipe.com uses 1; the free certificate covers app.rsipe.com. | About 3 minutes of clicking for Roel in Cloudflare, any time, no merge needed. The docs line names it before the settings exist, so a merge before the clicks runs ahead of Cloudflare. |
| Keep it deferred | Nothing changes now. | The row stays open in the plan. |

**Why:** it was a deferred row that needs no code. Source: the first bug list note, Decisions.

**Reversible?** Yes: remove the DNS record and the rule.

**Review:** open.

### 11. Is there a separate test environment?

**Decision:** no, for now. Claude's advice of 2026-12-07 after Roel's question (15:43). Not recorded as a decision by Roel; the deploy on every merge stayed.

**Alternatives:** not recorded, to fill in with Roel. Claude's note says a second virtual server, service and database would double the upkeep on the server that {other-site} shares.

**Why:** CI already builds, tests, measures the size and runs the migration on every PR, and the deploy checks health and rolls back. The real risk comes with user data: a migration that damages it cannot be rolled back. So a copy of the database before each migration was added later (see the database backups page). Source: the walking skeleton note, Open questions.

**Reversible?** Yes, a test environment can be added later.

**Review:** open.

### 12. Which devices are used for testing?

**Decision:** a Pixel 9 Pro (Chrome) and Windows 11 (Firefox). A family member tests on an iPhone later; Roel has no Apple device. For start-time measurements, Roel's ASUS Zenfone 9 stays connected to his PC. Roel, 2026-12-06 and 2026-12-07 17:16.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** the code stays as browser-agnostic as possible. Checks that need an Apple device go in a separate list for someone who has one. Source: the walking skeleton note, Decisions; the project's settled list.

**Reversible?** Yes.

**Review:** open.

### 13. Which .NET version does the app use?

**Decision:** .NET 10, as the plan says. Roel, 2026-12-06.

**Alternatives:** not recorded, to fill in with Roel. The note says .NET 11 was out by then (EF Core 11.0.0 on NuGet).

**Why:** .NET 10 is a long-term support release, and both .NET 10 and .NET 11 are supported until 2028-11-14 (endoflife.date, read 2026-12-06). Source: the walking skeleton note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## Speed of the start, and the start screen

### 14. What should the start animation do when the system asks for less motion?

**Decision:** a soft pulse. Roel, 2026-12-07.

**Alternatives** (from the autopilot question; the Firefox animation stood still because Windows "Animation effects" is off on Roel's PC, and a cached start in Firefox took 248 to 262 ms, so the animation was on screen about 160 ms)

| Option | What it is | Trade-off |
|---|---|---|
| **Soft pulse under reduce motion (chosen)** | With "reduce motion" on, the spoon stays still, but the "Preparing..." text fades slowly in and out (opacity only). A few lines of CSS. | The screen still shows the app is working. |
| No code change | It works as designed. To see it move: turn Animation effects on in Windows. | Showing it longer would make every start slower, against the 0.5 s start target. |
| Always stir | Ignore the system setting and stir anyway. | Not advised: people who get dizzy from motion turn that setting on. |

**Why:** the pulse changes only opacity, which runs off the main thread (that thread is busy at start). The faintest opacity is 0.55: 0.5 gave 4.52:1 contrast, on the limit of 4.5:1, and 0.55 gives 5.16:1 (WCAG formula, 2026-12-07 22:14). Source: the first bug list note, Decisions.

**Reversible?** Yes, a few lines of CSS.

**Review:** open.

### 15. How are the app pages laid out on a wide screen?

**Decision:** a centred column of at most 640 px for every app page; text stays left-aligned. Roel, 2026-12-07.

**Alternatives** (from the autopilot question)

| Option | What it is | Trade-off |
|---|---|---|
| **Centred column, all pages (chosen)** | Every app page sits in a column of at most 640 px in the middle. A phone looks the same as now. | Later pages, such as recipes, get the same readable width. |
| Centre only the About block | Only the home page's title, table and link sit in the middle as one block. | Start times and Not found stay on the left. |
| Centre the text too | Title, each table row and the link are centred line by line. | The label and value columns lose their straight left edge. |

**Why:** it gives one readable width for all pages. Source: the first bug list note, Decisions.

**Reversible?** Yes.

**Review:** open.

### 16. Which colour is the spiral in the start animation?

**Decision:** option A, spaghetti yellow. Roel, 2026-12-09, from a mockup. The spiral had turned blue when the app got its blue palette on 2026-12-07.

**Alternatives** (from the autopilot question)

| Option | What it is | Trade-off |
|---|---|---|
| **A. Spaghetti yellow (chosen)** | A pale pasta yellow, at 90% strength. | 3.9:1 contrast on the sauce, clear in both themes. |
| B. Golden yellow | A deeper yellow, at 90% strength. | 3.5:1 on the sauce. |
| C. As before 7 Dec | The old colour exactly, at 70% strength. | It shows coral orange, not yellow; 2.0:1 on the sauce. |

**Why:** Roel wanted it "yellow again", like food. At 70% strength a yellow mixes with the sauce into ochre. A test now checks that a palette change cannot dim the spiral without a failing check. Source: the second bug list note, Decisions.

**Reversible?** Yes.

**Review:** open.

### 17. What was wrong with the ingredient list that Roel checked?

**Decision:** nothing in the data. Roel meant the middle field of the check list, not the aisle column. The list stays; only the wording of the check list changed. Roel, 2026-12-09.

**Alternatives** (from the autopilot question; Roel had said chorizo seems like meat, a burger bun is bread, and hagelslag and muesli are breakfast spreads)

| Option | What it is | Trade-off |
|---|---|---|
| **The check list's middle field (chosen)** | Claude had read "allergens" in "chorizo, allergens, ..." as a group. | No change to the list; the check list gets clearer wording so the allergen check can be done again. |
| The aisle column | Chorizo moves to meat; every row's aisle is checked against a web shop and fixed in a new migration. | More work; the 14 aisles stay. |
| The allergen values | Only what the plain product always contains, fixed in a new migration. | Brand-specific allergens (soy and milk in chorizo, sesame in the bun) would go. |
| A food-type column is missing | A separate group per ingredient next to the aisle. | A new catalogue column: its own design, so the row goes to the ideas inbox. |

**Why:** it was a misreading, so it needs no code. Source: the second bug list note, Decisions.

**Reversible?** Yes.

**Review:** open.

### 18. How big may the first download be?

**Decision:** 2900 KiB (compressed, counted over every file of the app). Roel, 2026-12-07. The check fails the build above it. The first idea was 2 MB; the empty .NET 10 template alone was already over 2 MB.

**Alternatives:** not recorded, to fill in with Roel. The note lists what was measured and rejected (2026-12-07, one switch per publish):

- the app as it was, 2762 KiB: leaves about 5% before the check fails;
- ignore time zone data, 2696 KiB: the local time then shows UTC and the Amsterdam time zone gives an error;
- ignore language data, 1685 KiB (the only one under 2 MB): a Dutch browser gets English text, "1.5" and English dates;
- the strongest trimming, 2666 KiB: the app does not start;
- a check that only reports and never fails: weighed and not taken (Roel, 2026-12-07).

**Why:** the budget is there to catch growth, such as a heavy library loaded at start, not to shrink the app. Only the first visit downloads this; a cached start downloads nothing. Source: the walking skeleton note, Decisions. Changed later: on 2026-12-07 the language data was dropped after all (see record 19), and the whole stack measured 2369 KiB in CI, so the 2900 KiB limit stayed.

**Reversible?** Yes, one number.

**Review:** open.

### 19. How does the app reach a fast cached start?

**Decision:** partial AOT (the methods that run at start are compiled ahead of time), and no .NET language data; the app sets the Dutch and English formats itself. Roel, 2026-12-07 17:03: "Definitely go with this route, but write down in docs or notes why". This replaces "no AOT" and "keep the language data" from record 18.

**Alternatives:** not recorded, to fill in with Roel (the start of the discussion was Roel's 16:03 message: a cached start counts more than the first download). The note lists measurements on the Zenfone:

- no AOT (main): a cached start of about 715 ms, first download 2764 KiB;
- full AOT: slower than partial (606 against 540 ms), because its 14 MB of WebAssembly take about 95 ms longer to load.

**Why:** with this route the cached start is about 535 ms and the first download 2363 KiB. Roel: "The normal startup performance is much more important than the first time the app loads." A slow first download is covered by the start animation with "Preparing" under it. Costs: without language data, sorting with accents follows character codes, and .NET cannot remove accents in the browser; both can use the browser's own functions when recipes need them (Roel, 16:30: "As long as the result is similar, I have no oppositions"). The start list must be recorded again after bigger changes; a stale list is slower, not wrong. Undocumented trick: the recorder uses an AOT profiler that Microsoft does not document for apps (an undocumented trick); if a .NET update breaks it, full AOT or no AOT still work. Source: the start time note, Decisions.

**Reversible?** Yes: full AOT or no AOT still work.

**Review:** open.

### 20. Is the start fast enough to keep Blazor?

**Decision:** yes. The target is met within the measurement noise, so the frontend choice (Blazor WebAssembly) is not revisited. Roel, 2026-12-07 18:08.

**Alternatives:** not recorded, to fill in with Roel. The skeleton note says the plan would revisit the frontend choice if the target was missed after tuning.

**Why:** after the tuning, the Pixel 9 Pro gave a median of 505 ms for 5 cached starts (installed app, closing and opening it), against 799 ms before and a target under 500 ms. The same build varies by 20 to 30 ms between batches on the Zenfone. ⚠️ UNCERTAIN: the Pixel 9 Pro is a fast phone, so a pass there says nothing about a slower device (requires human review). Source: the walking skeleton note, Decisions and Risks.

**Reversible?** Not recorded.

**Review:** open.

### 21. Should every PR have a start-time check?

**Decision:** yes, once a PR leaves draft, and again on pushes after that; a draft gets no run. It fails when the PR's median cached start is more than 10% slower than main's. Roel, 2026-12-07 18:28, to save Actions minutes. Changed later: on 2026-12-08 at 23:16 the check runs only when a PR gets the label "start-time" (see record 30).

**Alternatives:** not recorded, to fill in with Roel. The note lists what was weighed: measuring 3 starts instead of 10 saves about 1.5 of 6 to 7 minutes, but a median of 3 is too noisy for a 10% limit (not taken); putting the check inside the build job (not taken: a noisy result would turn the build red, and a rerun repeats the whole build).

**Why:** both builds are measured on the same runner, in turns, so the noise stays low; an absolute limit would be flaky on shared runners. A red check is Roel's call, not a block. Source: the CI start checks plan, Decisions.

**Reversible?** Yes.

**Review:** open.

## Logging and monitoring

### 22. Where do the app's logs and traces go?

**Decision:** OpenObserve on the server itself: one open-source program, its own sandboxed service, reachable only from the server (opened through an SSH tunnel), 30 days of data, no reports to its maker. The app sends it standard OpenTelemetry data. Roel's product plan (revision 290), handed to the autopilot on 2026-12-07; installed by Roel on 2026-12-08 (16:20 to 18:26).

**Alternatives:** not recorded, to fill in with Roel.

**Why:** self-hosted and free; OpenTelemetry is vendor-neutral, so changing the backend later only means changing the exporter. The program is capped at 512 MiB of memory so it cannot squeeze {other-site} (it measured 218 MiB right after the start). It has had 5 critical advisories, so it listens on the server's own address only and is updated by hand. The plan's list of what is never logged: login codes, tokens, email addresses (user numbers instead), allergies and photos. The user agent (the browser and phone) stays in request traces; the note lists that as a decision without saying who made it. Source: the logging note, Decisions and Research.

**Reversible?** Yes, per the plan: only the exporter changes.

**Review:** open.

### 23. How should alerts reach Roel?

**Decision:** push through ntfy, no mail. Roel, 2026-12-08.

**Alternatives** (from the autopilot question)

| Option | What it is | Trade-off |
|---|---|---|
| **Push via ntfy (chosen)** | Free ntfy.sh app on the phone, no account, works without Google services. A long random topic name acts as the password (topics are public). Messages say only "RSipe: new errors (3)" or "RSipe down", no log data. | Uses no mail. |
| Mail via Migadu, capped | As the plan said: at most 4 error mails a day plus down/up mails, from {other-site}. | They count toward Migadu's 20 outgoing mails a day shared with {other-site}. |
| Push for errors, mail for down/up | Errors go to ntfy; down and back-up (a few a month) go by mail. | Still uses some of the 20 a day. |

**Why:** over 20 mails a day plus 25%, Migadu refuses all outgoing mail that day (migadu.com/pricing, read 2026-12-07), which would stop {other-site}'s mail too. Source: the logging note, Decisions.

**Reversible?** Yes.

**Review:** open.

### 24. Which app errors does the app report to the server?

**Decision:** .NET errors and JavaScript errors. Roel, 2026-12-08. The plan had said only Blazor errors.

**Alternatives** (from the autopilot question)

| Option | What it is | Trade-off |
|---|---|---|
| **.NET and JavaScript (chosen)** | Unhandled .NET errors (the "Something went wrong" bar) plus uncaught JavaScript errors and rejected promises. Each distinct error once per start, at most 10 per start. | A start where .NET fails to load is reported too. |
| Only .NET errors | As the plan said. | A start that fails before .NET runs stays unseen. |

**Why:** a failed start can only be seen from JavaScript, because .NET never runs then. Known gap: an error in the client's own start code before the app is built is not reported. Source: the logging note, Decisions.

**Reversible?** Yes.

**Review:** open.

### 25. Who may send an error report to the server?

**Decision:** anyone, within limits, also after login ships. Roel, 2026-12-08.

**Alternatives** (from the autopilot question)

| Option | What it is | Trade-off |
|---|---|---|
| **Anyone, with limits (chosen)** | No login needed. Same-site requests only, at most 16 KB a report, at most 20 reports a minute in total. | A script could still post junk within the limits: at most about 460 MB a day before compression. |
| Signed-in users once login ships | Open until login ships, then only signed-in users. | Errors before sign-in and on the login screen are lost after that. |

**Why:** errors on the login screen count too. One limit for all reports, not one per address, because the app sees Cloudflare's address instead of the visitor's. The same-site check is a filter, not a lock: the size cap and the rate limit are the protection. Microsoft warns that hostile users can post errors on purpose. Source: the logging note, Decisions.

**Reversible?** Yes.

**Review:** open.

### 26. Where does the uptime check run?

**Decision:** Uptime Kuma on the home server ({home-server}), as the plan said. Roel, 2026-12-08.

**Alternatives** (from the autopilot question)

| Option | What it is | Trade-off |
|---|---|---|
| **Uptime Kuma on {home-server} (chosen)** | Self-hosted. Checks every 60 s that the status is "ok", alerts after 3 misses, sends to ntfy or mail. About 200 MiB on {home-server}; updates by hand. {home-server} runs MX Linux with sysvinit (no systemd), so Roel does the steps himself. | No checks while {home-server} or the home internet is down. |
| UptimeRobot free plan | Hosted in Slovakia (EU), free for any use, nothing to install. Checks every 5 minutes. Alerts by its own phone app or by mail to Roel (incoming mail, not the 20 outgoing). | No ntfy on the free plan. |

**Why:** nothing on the server itself can report that the server is down. {home-server} restarts every night at {restart-time} (Roel, 2026-12-08 11:49), and Kuma starts again by itself after that restart (checked 2026-12-09 12:29). Source: the logging note, Decisions and Build status.

**Reversible?** Yes.

**Review:** open.

### 27. Which OpenTelemetry version does the app use?

**Decision:** pin 1.20.1 (and the matching 1.20 versions of the other OpenTelemetry packages). Roel, 2026-12-08. The design had picked 1.21.0.

**Alternatives** (from the autopilot question, 2026-12-08 11:48)

| Option | What it is | Trade-off |
|---|---|---|
| Keep 1.21.0 | The newest version. One extra Microsoft assembly is updated by Dependabot, like EF Core. | Version 1.21.0 pulls in a .NET 11 diagnostics package, which the app loads instead of the copy in .NET 10; Ubuntu's automatic .NET patches then no longer cover that one assembly. |
| **Pin 1.20.1 (chosen)** | Every .NET assembly stays on Ubuntu's patched runtime. Dependabot ignores OpenTelemetry minor and major updates. | OpenTelemetry's own fixes wait until the hold is lifted. |

**Why:** security fixes should keep arriving through Ubuntu's updates. The hold lifts when the app leaves .NET 10 (the note first said .NET 12; the second review found that 1.21.0 has no such dependency for .NET 11). Source: the logging note, Decisions.

**Reversible?** Yes, by lifting the Dependabot ignore.

**Review:** open.

### 28. Should the app watch for "no data at all"?

**Decision:** yes, a second alert: "RSipe: no data for 15 minutes", through the same ntfy topic. Roel, 2026-12-08.

**Alternatives** (from the autopilot question)

| Option | What it is | Trade-off |
|---|---|---|
| **Add it (chosen)** | One more alert, checked every 5 minutes, quiet for an hour after it fires. Uptime Kuma's health call makes a trace every minute, so there is always data while things work. | A day without Uptime Kuma ({home-server} off) also gives this push. It does not cover OpenObserve itself being down: then no alert runs at all. |
| No, docs only | The docs already name the gap. | If OpenObserve refuses the app's token, telemetry and the error alert stop without any sign. |

**Why:** the app's exporter writes its failures to no log, so a wrong token would be silent. Source: the logging note, Decisions.

**Reversible?** Yes.

**Review:** open.

### 29. Does the journal stay, and does telemetry always run?

**Decision:** the server's own journal stays next to OpenTelemetry. The app sends telemetry only when an endpoint is set. The note lists both as decisions without naming who made them (build of 2026-12-08).

**Alternatives:** not recorded, to fill in with Roel.

**Why:** logs survive when OpenObserve is down or not installed yet. Tests, CI and local runs send nothing and fail nothing, and the PR could merge and deploy before Roel installed OpenObserve. Source: the logging note, Decisions.

**Reversible?** Yes.

**Review:** open.

## Delivery and CI

### 30. How does a release reach the server?

**Decision:** every push to main builds, tests and publishes the app, then deploys over SSH with a key that can only run the deploy script. The script unpacks the release into its own folder, runs the database migration, switches to the new release and checks the health call; if the check fails, it switches back. Roel agreed the plan on 2026-12-06 and 2026-12-07; the deploy files follow those of {other-site}.

**Alternatives:** not recorded, to fill in with Roel. The note lists what was weighed and not taken: a GitHub environment "production" (not available on the Free plan for a private repo); a rollback drill on production (the CI test of the real deploy script with a fake service, plus the first real deploy, prove the same switch); one big wiring PR (reviewed files are safer to install, and the server needed them before the app existed).

**Why:** on the Free plan the deploy uses repository secrets; the real limit stays on the server, because the deploy key can do nothing else. A rollback moves the code back, not the data layout, so every migration must also work with the previous release. After a merge, a revert is the way back. Source: the server plan for rsipe.com, Found while planning and Proposals; the project's settled list.

**Reversible?** Not recorded.

**Review:** open.

### 31. Does the server carry its own .NET, or use Ubuntu's?

**Decision:** Ubuntu's ASP.NET Core 10 runtime; the release is "framework-dependent". Roel, 2026-12-07 14:52: "I actually want to do the runtime install and auto-updating like you mentioned sooner rather than later". Changed from the first deploy, which carried its own runtime.

**Alternatives** (from the plan's table; no question was recorded)

| Option | What it is | Trade-off |
|---|---|---|
| Own runtime in each release | Self-contained: every release and the migration tool carry .NET. | A release is 129 MB on disk (24 MB with Ubuntu's), the tarball 111 MiB, the deploy job 45 to 62 s. .NET security fixes arrive only with a new deploy. |
| **Ubuntu's runtime (chosen)** | Framework-dependent. | A release is 24 MB, the tarball about 23 MiB, the deploy job 17 s. Ubuntu installs .NET security fixes by itself and restarts the app (fixes reached Ubuntu 0 to 13 days after Microsoft, median 4 days, for 10.0.7 to 10.0.15). |

**Why:** smaller releases and automatic security fixes. Source: the walking skeleton note, Agreements; the .NET runtime plan, What and why.

**Reversible?** Yes, per the plan's undo steps.

**Review:** open.

### 32. Which .NET SDK does the build use?

**Decision:** pin SDK 10.0.404. Roel, 2026-12-08.

**Alternatives** (from the autopilot question). CI had failed since 20:37 on 2026-12-08 because each run installed the newest .NET 10 SDK, and SDK 10.0.405 (out that day) changes three package versions in the lock files.

| Option | What it is | Trade-off |
|---|---|---|
| **Pin 10.0.404 (chosen)** | CI installs exactly that SDK and the matching workload. No lock file changes, so CI is green at once. | The runner image and Roel's PC already have it. Today's 10.0.16 patch reaches the client with the first SDK update PR. |
| Pin 10.0.405 | The same pin on today's patch. The PR regenerates the lock files. | Roel's PC then needs SDK 10.0.405, which winget did not offer yet (23:07): Microsoft's installer with an admin prompt, or every RSipe build on the PC stops after the merge. |
| Keep the newest SDK | No pin; regenerate the lock files and make the error say what to run. | Each .NET release (about monthly) breaks every PR and main again until a lock file PR merges. |

**Why:** Microsoft's advice for lock files is to pin the SDK exactly. Source: the CI restore note, Decisions.

**Reversible?** Yes.

**Review:** open.

### 33. How do new .NET patches reach the build?

**Decision:** a Dependabot PR. Roel, 2026-12-08.

**Alternatives** (from the autopilot question)

| Option | What it is | Trade-off |
|---|---|---|
| **Dependabot PR (chosen)** | Dependabot checks weekly for a new .NET 10 SDK (major versions ignored) and opens a PR. | Its CI fails at the locked restore, with a message that says what to run, until a chat pushes the regenerated lock files to it. The PC needs the new SDK before it merges. |
| By hand | No automation. A chat moves the SDK when asked. | A patch can go unnoticed for a while. |

**Why:** the pin means a new patch reaches CI and the app only through a PR. A workflow that regenerates lock files and pushes them was not an option: it needs a write token on PR code and adds CI minutes. Source: the CI restore note, Decisions.

**Reversible?** Yes.

**Review:** open.

### 34. What about lock files changed by a Windows publish?

**Decision:** caught by CI. Roel, 2026-12-08.

**Alternatives** (from the autopilot question). The earlier drift came from a win-x64 publish on Roel's PC for the start-time measurement: a restore rewrites the lock files without a word, and a chat committed them with other work.

| Option | What it is | Trade-off |
|---|---|---|
| **Caught by CI (chosen)** | CI's locked restore already fails on such a PR; the new error line says what to run, and the measurement note says to publish from a throwaway worktree. | No code beyond the error line. |
| Script puts them back | The publish script keeps a copy of each lock file for another runtime and puts it back afterwards (about 10 lines). | More code. |
| Windows in lock files | Add win-x64 to the runtimes of the App and Lib projects. | CI restores one more runtime; the extra time is not measured. |

**Why:** the cheapest route that still stops the problem. Source: the CI restore note, Decisions.

**Reversible?** Yes.

**Review:** open.

### 35. Should the repo be public, to get free build minutes?

**Decision:** the repo stays private for now. Roel, 2026-12-08: he picked "public" at 22:57, reopened it at 23:05 ("I'm not really sure if I want to have the repo public, actually") and at 23:15 picked the changes in records 9 and 36 instead.

**Alternatives** (as listed in the ask chat's advice of 2026-12-08, not the exact question shown to Roel)

| Option | What it is | Trade-off |
|---|---|---|
| Public, after the step in record 9 | Free and unlimited standard runners. Fork PR approval for all outside contributors, a ruleset on main, deploy secrets in an environment. | A map of the server becomes public for good: host, SSH user, paths, sudo rules and the backup design. Forks and clones keep what was public. The ingredient list (206 items with EU-14 allergens, no outside source) would go public unchecked. Scheduled workflows stop after 60 days without repo activity. |
| **Private on Free, less CI (chosen)** | Stay on Free; run less CI (record 36). | The $12 a month of Free compute is a hard limit with no payment method. At the 7 and 8 December pace (arithmetic, not a measured month), it runs out around 11 or 12 December. |
| Private, with a payment method and a budget | Pay per minute. | About $66 for a 30-day month at that pace, so $54 above Free (arithmetic). |
| Private, GitHub Pro | About $4 a month (other sites; GitHub's pages do not show the price). | Adds only $6 of compute. Worth it only for branch rules. |
| A runner on {home-server} | No Actions charge. | Not advised: a bad package would run code on the home network next to the backups; the SSD is 47% worn; it differs from GitHub's runner. |

**Why:** minutes used on 2026-12-08 at 22:51: 739 billed minutes in RSipe (CI build 480, start-time 184, deploy 75), about 37% of Free's $12 (about 2,000 Linux minutes); 83% came from PRs. These counts are the chat's own, not GitHub's figure. ⚠️ UNCERTAIN: the docs do not say outright that a Free account's blocked usage resets on the 1st (requires human review). Secrets: a scan of all 45 refs found no leaks. The option "go public anyway, if minutes still run short" stays open. Source: the public repo note.

**Reversible?** Going public is not fully reversible: forks and clones keep what was public. Staying private is.

**Review:** open.

### 36. How much CI should run?

**Decision:** CI runs only on a push to main and by hand, never on a PR. The start-time check runs only when a PR gets the label "start-time". Before a PR leaves draft, the chat runs the build checks on the PC. Roel, 2026-12-08 23:16: "I'd really like the CI to be run as little as possible while still being functional. I'm blowing through minutes now and I don't see the value that much". This changes record 21.

**Alternatives:** not recorded, to fill in with Roel. The note lists:

- CI on every PR, as before: 429 of the 739 minutes came from CI on PRs and 184 from the start-time check on PRs (this chat's own split, 2026-12-08 23:06);
- CI once a PR leaves draft (Claude, 23:18: not taken): it would still cost about 5 minutes per PR on top of the build on main.

**Why:** the build on main already stops a broken deploy. The cost: a problem shows after the merge, not before. The start-time check had run 24 times at about 7.2 minutes each. Source: the public repo note, Decisions; the project's settled list.

**Reversible?** Yes.

**Review:** open.

### 37. How should a known package warning be fixed?

**Decision:** bump the package, never suppress the warning. Roel, 2026-12-10 16:10: "fix it". The warning (a high-severity denial-of-service advisory in an ASP.NET Core package, published 2026-12-10) made CI fail on main and every branch.

**Alternatives:** not recorded, to fill in with Roel. The note says a suppression "stays a stopgap and is not wanted".

**Why:** the patched version 10.0.16 exists. Source: the NU1903 note, Decisions.

**Reversible?** Yes.

**Review:** open.

### 38. How wide is the bump?

**Decision:** bump only the one package that pulls in the vulnerable one, not the whole 10.0 family. Claude, 2026-12-10 16:12.

**Alternatives:** not recorded, to fill in with Roel. The note says other updates are out of scope.

**Why:** the other updates were not needed to fix the warning. The lock files were regenerated for the bump only. Source: the NU1903 note, Decisions.

**Reversible?** Yes.

**Review:** open.

### 39. Should the repo have a docs folder?

**Decision:** yes, a folder with one page per feature or class, with wireframes and sequence diagrams in Mermaid, always updated in the same PR as the change. Only in this project for now. Roel, 2026-12-07 17:03: "For other repos leave this out for now until I'm happy with the shape here."

**Alternatives:** not recorded, to fill in with Roel. The note says Roel's reference point is a wiki that publishes a folder of the repo; on GitHub, the closest is the repo's folder view, which renders Markdown with Mermaid.

**Why:** wireframes show structure and text, no colours, because the app's colours were still changing. Source: the docs folder note.

**Reversible?** Yes.

**Review:** open.

### 40. How do check scripts start Edge?

**Decision:** with a small helper that starts Edge with its sign-in test already answered, not with the plain Playwright start. Claude, 2026-12-09 (written in the project's settled list; who chose is not recorded).

**Alternatives:** not recorded, to fill in with Roel. The rejected route is the plain Playwright start of Edge.

**Why:** every new Edge profile tests for an empty Windows password with a real sign-in attempt. On 2026-12-09, parallel check runs logged failed sign-ins and locked Roel's account twice. With the helper: no failed sign-ins in 2 runs, against 1 in 1 run without it (Edge 158, Playwright 1.65.2). Firefox and WebKit starts are not affected. Source: the project's settled list.

**Reversible?** Yes.

**Review:** open.
