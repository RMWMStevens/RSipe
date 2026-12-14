# Hosting, logging and delivery

Source: notes from 2026-12-06 to 2026-12-11 (first deploy, bug lists, start time, logging, CI, docs; "Small whole-app fixes"). Only decisions Roel made are here.

## Where the app runs

### 1. Which database does RSipe use?

**Decision:** SQLite (Roel, 2026-12-06).

**Alternatives:** not recorded, to fill in with Roel. The note names two rejected routes:
- Pomelo (a MySQL provider): no release for EF Core 10 (the database library), newest 9.0.0, checked 2026-12-06.
- Staying on EF Core 9: out of support since 2026-11-10, with .NET 9.

**Why:** SQLite uses Microsoft's own EF Core 10 provider, needs no database server or password, and a backup is one file.

### 2. Where does the app run, and under which name?

**Decision:** on the existing server that also hosts {other-site}, as its own virtual server with its own user and port, behind Apache and Cloudflare. rsipe.com is the app; rsepi.com redirects to it through Cloudflare (Roel, 2026-12-06, from the product plan).

**Alternatives:** not recorded, to fill in with Roel. The note names one rejected idea: the older server plan for .NET apps, where rsepi.com gets its own app and rsipe.com only redirects to it.

**Why:** the product plan names rsipe.com as the app. The server had room on 2026-12-06 (quiet evening): 6.3 of 7.7 GiB memory free, 7.9 of 96 GB disk used. The app's own memory use was not measured yet.

### 3. Which address is the real one: rsipe.com or www.rsipe.com?

**Decision:** www.rsipe.com redirects to rsipe.com with a 301 at Cloudflare, keeping the path. Roel agreed on 2026-12-07 and can still overrule it.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** the product plan wants one origin; an app installed from www would be a second app with its own storage.

### 4. How do the web server settings get onto the server?

**Decision:** the settings sit in one file that Roel installs by hand; the website in {admin-panel} only holds one line that includes it. Roel agreed on 2026-12-07.

**Alternatives**
- **One file, installed by hand (chosen):** the settings file, service file and deploy script change rarely. A change is one install command and a reload. Roel installs the file again after each change in the repo; {admin-panel} can lose only one line.
- Whole block pasted in {admin-panel}, as {other-site} does: one place less, but every change is a paste in the screen. Not taken.
- The deploy installs the fallback page every time: updates itself, but ties every release to a file that rarely changes. Not taken.

**Why:** fewer risks on a server shared with another site.

### 5. What does a visitor see when the app is stopped or restarting?

**Decision:** the fallback page and the "retrying" banner are part of the first release (Roel, 2026-12-06). Apache shows a plain "RSipe is back in a moment" page with status 503. An installed app keeps running from its cache and shows "Can't reach RSipe, retrying...".

**Alternatives:** not recorded, to fill in with Roel.

**Why:** the plan wants the app to survive a short outage.

### 6. What does a visitor see when the app hangs or crashes?

**Decision:** Cloudflare's own 502 page, not ours (Roel, 2026-12-07).

**Alternatives:** not recorded, to fill in with Roel. The note names one rejected route: a small script that answers 503 instead. It needs scripts switched on for rsipe.com, and Apache's documents do not say it replaces a 502.

**Why:** Apache answers 503 only when the app refuses the connection. For a hang or a crash it answers 502, and Cloudflare's Free plan replaces an origin 502 with its own page. The installed app shows its "retrying" banner in every case.

### 7. Who may reach the server directly?

**Decision:** Apache answers rsipe.com only to Cloudflare's addresses, whether the repo is private or public. Roel picked "option 3" on 2026-12-08.

**Alternatives:** not recorded, to fill in with Roel (the option list was not kept). The note names one rejected route: Cloudflare's "Authenticated Origin Pulls" for the whole zone. It is on the Free plan and would also stop requests from another Cloudflare account, but needs a certificate set up at Cloudflare and in Apache. Left out of scope on 2026-12-08.

**Why:** on 2026-12-08 a call straight to the server IP, skipping Cloudflare, got the app (HTTP 200). Anyone who finds the IP could do that, also with a private repo. A monthly check compares the allowed ranges with Cloudflare's lists (about 1 billed minute), because Cloudflare adds a range to its lists before it uses it. The server steps come after the merge.

### 8. Should app.rsipe.com also work, as a redirect?

**Decision:** yes, only as a redirect to rsipe.com/app: two settings in Cloudflare, no code (Roel, 2026-12-07).

**Alternatives**
- **Include it in this batch (chosen):** a DNS record "app" and a redirect rule (301, path and query kept). The Free plan allows 10 redirect rules per zone and rsipe.com uses 1; the free certificate covers app.rsipe.com. About 3 minutes of clicking for Roel, no merge needed. The docs name it before the settings exist, so a merge before the clicks runs ahead of Cloudflare.
- Keep it deferred: nothing changes now; the row stays open in the plan.

**Why:** it was a deferred row that needs no code. **Undo:** remove the DNS record and the rule.

### 9. Which devices are used for testing?

**Decision:** a Pixel 9 Pro (Chrome) and Windows 11 (Firefox). A family member tests on an iPhone later; Roel has no Apple device. For start-time measurements, Roel's ASUS Zenfone 9 stays connected to his PC (Roel, 2026-12-06 and 2026-12-07).

**Alternatives:** not recorded, to fill in with Roel.

**Why:** the code stays as browser-agnostic as possible. Checks that need an Apple device go in a separate list for someone who has one. **Undo:** easy.

### 10. Which .NET version does the app use?

**Decision:** .NET 10, as the plan says (Roel, 2026-12-06).

**Alternatives:** not recorded, to fill in with Roel. The note says .NET 11 was out by then (EF Core 11.0.0 on NuGet).

**Why:** .NET 10 is a long-term support release, and both .NET 10 and .NET 11 are supported until 2028-11-14 (endoflife.date, read 2026-12-06).

## Speed of the start, and the start screen

### 11. What should the start animation do when the system asks for less motion?

**Decision:** a soft pulse (Roel, 2026-12-07). Background: in Firefox the animation stood still because Windows "Animation effects" is off on Roel's PC, and a cached start there took 248 to 262 ms, so it was on screen about 160 ms.

**Alternatives**
- **Soft pulse under reduce motion (chosen):** the spoon stays still, the "Preparing..." text fades slowly in and out (opacity only). The screen still shows the app is working. A few lines of CSS.
- No code change: works as designed; to see it move, turn Animation effects on in Windows. Showing it longer would slow every start, against the 0.5 s start target.
- Always stir, ignoring the system setting: not advised, people who get dizzy from motion turn that setting on.

**Why:** the pulse changes only opacity, which runs off the main thread (busy at start). The faintest opacity is 0.55: 0.5 gave 4.52:1 contrast, on the 4.5:1 limit; 0.55 gives 5.16:1 (WCAG formula, 2026-12-07). **Undo:** a few lines of CSS.

### 12. How are the app pages laid out on a wide screen?

**Decision:** a centred column of at most 640 px for every app page; text stays left-aligned (Roel, 2026-12-07).

**Alternatives**
- **Centred column, all pages (chosen):** a phone looks the same as now; later pages such as recipes get the same readable width.
- Centre only the About block: Start times and Not found stay on the left.
- Centre the text too: the label and value columns lose their straight left edge.

**Why:** one readable width for all pages. **Undo:** easy.

### 13. Which colour is the spiral in the start animation?

**Decision:** option A, spaghetti yellow (Roel, 2026-12-09, from a mockup). The spiral had turned blue when the app got its blue palette on 2026-12-07.

**Alternatives**
- **A. Spaghetti yellow (chosen):** pale pasta yellow at 90% strength; 3.9:1 contrast on the sauce, clear in both themes.
- B. Golden yellow: deeper yellow at 90% strength; 3.5:1 on the sauce.
- C. As before 7 Dec: the old colour exactly, at 70% strength; shows coral orange, not yellow; 2.0:1 on the sauce.

**Why:** Roel wanted it "yellow again", like food. At 70% strength a yellow mixes with the sauce into ochre. A test now fails if a palette change dims the spiral. **Undo:** easy.

### 35. Should the spiral change to golden yellow?

**Decision:** yes, option B of record 13, golden yellow (Roel, 2026-12-11, from his bug row; the options are those of record 13's mockup). It replaces record 13's choice. Source: the feature "Small whole-app fixes".

**Alternatives**
- **B. Golden yellow (chosen):** deeper yellow (`#f2c14e`) at 90% strength; 3.5:1 on the sauce, above the test's 3:1 floor.
- A. Spaghetti yellow: pale pasta yellow, 3.9:1 on the sauce. Chosen on 2026-12-09.
- C. As before 7 Dec: coral orange at 70% strength; 2.0:1.

**Why:** Roel prefers the deeper yellow, and 3.5:1 still shows clearly on the sauce. **Undo:** easy.

### 14. What was wrong with the ingredient list that Roel checked?

**Decision:** nothing in the data. Roel meant the middle field of the check list, not the aisle column. The list stays; only the wording of the check list changed (Roel, 2026-12-09). Roel had said chorizo seems like meat, a burger bun is bread, and hagelslag and muesli are breakfast spreads.

**Alternatives**
- **The check list's middle field (chosen):** "Allergens" in "chorizo, allergens, ..." had been read as a group. No change to the list; clearer wording so the allergen check can be done again.
- The aisle column: chorizo moves to meat; every row's aisle is checked against a web shop and fixed in a new migration. More work; the 14 aisles stay.
- The allergen values: keep only what the plain product always contains, in a new migration. Brand-specific allergens (soy and milk in chorizo, sesame in the bun) would go.
- A food-type column is missing: a separate group per ingredient next to the aisle. A new catalogue column needs its own design, so the row goes to the ideas inbox.

**Why:** it was a misreading, so it needs no code. **Undo:** easy.

### 15. How big may the first download be?

**Decision:** 2900 KiB, compressed, counted over every file of the app (Roel, 2026-12-07). The check fails the build above it. The first idea was 2 MB; the empty .NET 10 template alone was already over 2 MB.

**Alternatives:** not recorded, to fill in with Roel. Measured and rejected on 2026-12-07:
- the app as it was, 2762 KiB: leaves about 5% before the check fails;
- ignore time zone data, 2696 KiB: local time then shows UTC and the Amsterdam time zone gives an error;
- ignore language data, 1685 KiB (the only one under 2 MB): a Dutch browser gets English text, "1.5" and English dates;
- the strongest trimming, 2666 KiB: the app does not start;
- a check that only reports and never fails: not taken (Roel).

**Why:** the budget catches growth, such as a heavy library loaded at start, not to shrink the app. Only the first visit downloads this; a cached start downloads nothing. Later the language data was dropped after all (record 16) and the whole stack measured 2369 KiB in CI, so 2900 KiB stayed. **Undo:** one number.

### 16. How does the app reach a fast cached start?

**Decision:** partial AOT (the methods that run at start are compiled ahead of time) and no .NET language data; the app sets the Dutch and English formats itself. Roel, 2026-12-07: "Definitely go with this route, but write down in docs or notes why". This replaces "no AOT" and "keep the language data" from record 15.

**Alternatives:** not recorded, to fill in with Roel (it started from Roel's message that a cached start counts more than the first download). Measured on the Zenfone:
- no AOT (main): cached start about 715 ms, first download 2764 KiB;
- full AOT: slower than partial (606 against 540 ms), because its 14 MB of WebAssembly take about 95 ms longer to load.

**Why:** this route gives a cached start of about 535 ms and a first download of 2363 KiB. Roel: "The normal startup performance is much more important than the first time the app loads." A slow first download is covered by the start animation with "Preparing" under it. Costs: without language data, sorting with accents follows character codes and .NET cannot remove accents in the browser; both can use the browser's own functions when recipes need them (Roel: "As long as the result is similar, I have no oppositions"). The start list must be recorded again after bigger changes; a stale list is slower, not wrong. The recorder uses an AOT profiler that Microsoft does not document for apps (an undocumented trick). **Undo:** full AOT or no AOT still work, also if a .NET update breaks the profiler.

### 17. Is the start fast enough to keep Blazor?

**Decision:** yes. The target is met within the measurement noise, so the frontend choice (Blazor WebAssembly) is not revisited (Roel, 2026-12-07).

**Alternatives:** not recorded, to fill in with Roel. The skeleton note says the plan would revisit the frontend choice if the target was missed after tuning.

**Why:** after tuning, the Pixel 9 Pro gave a median of 505 ms for 5 cached starts (installed app, closing and opening it), against 799 ms before and a target under 500 ms. The same build varies by 20 to 30 ms between batches on the Zenfone. ⚠️ UNCERTAIN: the Pixel 9 Pro is a fast phone, so a pass there says nothing about a slower device (requires human review).

### 18. Should every PR have a start-time check?

**Decision:** yes, once a PR leaves draft and again on pushes after that; a draft gets no run. It fails when the PR's median cached start is more than 10% slower than main's (Roel, 2026-12-07, to save Actions minutes). Changed later: since 2026-12-08 the check runs only when a PR gets the label "start-time" (record 32).

**Alternatives:** not recorded, to fill in with Roel. The note names two rejected routes:
- measure 3 starts instead of 10: saves about 1.5 of 6 to 7 minutes, but a median of 3 is too noisy for a 10% limit;
- put the check inside the build job: a noisy result would turn the build red, and a rerun repeats the whole build.

**Why:** both builds are measured on the same runner, in turns, so noise stays low; an absolute limit would be flaky on shared runners. A red check is Roel's call, not a block. **Undo:** easy.

## Logging and monitoring

### 19. Where do the app's logs and traces go?

**Decision:** OpenObserve on the server itself: one open-source program, its own sandboxed service, reachable only from the server (through an SSH tunnel), 30 days of data, no reports to its maker. The app sends it standard OpenTelemetry data (a vendor-neutral format for logs and traces). Roel's product plan (revision 290), handed to the autopilot on 2026-12-07; Roel installed it on 2026-12-08.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** self-hosted and free; changing the backend later only means changing the exporter. It is capped at 512 MiB of memory so it cannot squeeze {other-site} (218 MiB measured right after the start). It has had 5 critical advisories, so it listens on the server's own address only and is updated by hand. Never logged, per the plan: login codes, tokens, email addresses (user numbers instead), allergies and photos. The user agent (browser and phone) stays in request traces; the note lists that as a decision without saying who made it. **Undo:** only the exporter changes.

### 20. How should alerts reach Roel?

**Decision:** push through ntfy, no mail (Roel, 2026-12-08).

**Alternatives**
- **Push via ntfy (chosen):** the free ntfy.sh app, no account, works without Google services. A long random topic name acts as the password (topics are public). Messages say only "RSipe: new errors (3)" or "RSipe down", no log data. Uses no mail.
- Mail via Migadu, capped: as the plan said, at most 4 error mails a day plus down/up mails, from {other-site}. They count toward Migadu's 20 outgoing mails a day shared with {other-site}.
- Push for errors, mail for down/up: down and back-up (a few a month) go by mail. Still uses some of the 20 a day.

**Why:** over 20 mails a day plus 25%, Migadu refuses all outgoing mail that day (migadu.com/pricing, read 2026-12-07), which would stop {other-site}'s mail too. **Undo:** easy.

### 21. Which app errors does the app report to the server?

**Decision:** .NET errors and JavaScript errors (Roel, 2026-12-08). The plan had said only Blazor errors.

**Alternatives**
- **.NET and JavaScript (chosen):** unhandled .NET errors (the "Something went wrong" bar) plus uncaught JavaScript errors and rejected promises. Each distinct error once per start, at most 10 per start. A start where .NET fails to load is reported too.
- Only .NET errors, as the plan said: a start that fails before .NET runs stays unseen.

**Why:** a failed start can only be seen from JavaScript, because .NET never runs then. Known gap: an error in the client's own start code before the app is built is not reported. **Undo:** easy.

### 22. Who may send an error report to the server?

**Decision:** anyone, within limits, also after login ships (Roel, 2026-12-08).

**Alternatives**
- **Anyone, with limits (chosen):** no login needed. Same-site requests only, at most 16 KB a report, at most 20 reports a minute in total. A script could still post junk within the limits: at most about 460 MB a day before compression.
- Signed-in users once login ships: open until then. Errors before sign-in and on the login screen are lost after that.

**Why:** errors on the login screen count too. One limit for all reports, not one per address, because the app sees Cloudflare's address instead of the visitor's. The same-site check is a filter, not a lock: the size cap and the rate limit are the protection. Microsoft warns that hostile users can post errors on purpose. **Undo:** easy.

### 23. Where does the uptime check run?

**Decision:** Uptime Kuma on the home server ({home-server}), as the plan said (Roel, 2026-12-08).

**Alternatives**
- **Uptime Kuma on {home-server} (chosen):** self-hosted. Checks every 60 s that the status is "ok", alerts after 3 misses, sends to ntfy or mail. About 200 MiB; updates by hand. {home-server} runs MX Linux with sysvinit (no systemd), so Roel does the steps himself. No checks while {home-server} or the home internet is down.
- UptimeRobot free plan: hosted in Slovakia (EU), free for any use, nothing to install. Checks every 5 minutes. Alerts by its own phone app or by mail to Roel (incoming mail, not the 20 outgoing). No ntfy on the free plan.

**Why:** nothing on the server itself can report that the server is down. {home-server} restarts every night at {restart-time} (Roel, 2026-12-08); Kuma started again by itself after that (checked 2026-12-09). **Undo:** easy.

### 24. Which OpenTelemetry version does the app use?

**Decision:** pin 1.20.1, and the matching 1.20 versions of the other OpenTelemetry packages (Roel, 2026-12-08). The design had picked 1.21.0.

**Alternatives**
- **Pin 1.20.1 (chosen):** every .NET assembly stays on Ubuntu's patched runtime. Dependabot ignores OpenTelemetry minor and major updates. OpenTelemetry's own fixes wait until the hold is lifted.
- Keep 1.21.0, the newest: one extra Microsoft assembly is updated by Dependabot, like EF Core. But 1.21.0 pulls in a .NET 11 diagnostics package, which the app loads instead of the copy in .NET 10; Ubuntu's automatic .NET patches then no longer cover that assembly.

**Why:** security fixes should keep arriving through Ubuntu's updates. The hold lifts when the app leaves .NET 10 (the note first said .NET 12; the second review found that 1.21.0 has no such dependency for .NET 11). **Undo:** lift the Dependabot ignore.

### 25. Should the app watch for "no data at all"?

**Decision:** yes, a second alert, "RSipe: no data for 15 minutes", through the same ntfy topic (Roel, 2026-12-08).

**Alternatives**
- **Add it (chosen):** one more alert, checked every 5 minutes, quiet for an hour after it fires. Uptime Kuma's health call makes a trace every minute, so there is always data while things work. A day without Uptime Kuma ({home-server} off) also gives this push. It does not cover OpenObserve itself being down: then no alert runs at all.
- No, docs only: the docs already name the gap. If OpenObserve refuses the app's token, telemetry and the error alert stop without any sign.

**Why:** the app's exporter writes its failures to no log, so a wrong token would be silent. **Undo:** easy.

## Delivery and CI

### 26. How does a release reach the server?

**Decision:** every push to main builds, tests and publishes the app, then deploys over SSH with a key that can only run the deploy script. The script unpacks the release into its own folder, runs the database migration, switches to the new release and checks the health call; if the check fails, it switches back. Roel agreed on 2026-12-06 and 2026-12-07; the deploy files follow those of {other-site}.

**Alternatives:** not recorded, to fill in with Roel. The note names three rejected routes:
- a GitHub environment "production": not available on the Free plan for a private repo;
- a rollback drill on production: the CI test of the real deploy script with a fake service, plus the first real deploy, prove the same switch;
- one big wiring PR: reviewed files are safer to install, and the server needed them before the app existed.

**Why:** on the Free plan the deploy uses repository secrets; the real limit stays on the server, because the deploy key can do nothing else. A rollback moves the code back, not the data layout, so every migration must also work with the previous release. After a merge, a revert is the way back.

### 27. Does the server carry its own .NET, or use Ubuntu's?

**Decision:** Ubuntu's ASP.NET Core 10 runtime; the release is "framework-dependent" (it does not carry .NET itself). Roel, 2026-12-07: "I actually want to do the runtime install and auto-updating like you mentioned sooner rather than later". Changed from the first deploy, which carried its own runtime.

**Alternatives** (from the plan's table; no question was recorded)
- **Ubuntu's runtime (chosen):** release 24 MB, tarball about 23 MiB, deploy job 17 s. Ubuntu installs .NET security fixes by itself and restarts the app (fixes reached Ubuntu 0 to 13 days after Microsoft, median 4 days, for 10.0.7 to 10.0.15).
- Own runtime in each release: every release and the migration tool carry .NET. Release 129 MB on disk, tarball 111 MiB, deploy job 45 to 62 s. .NET security fixes arrive only with a new deploy.

**Why:** smaller releases and automatic security fixes. **Undo:** possible, per the plan's undo steps.

### 28. Which .NET SDK does the build use?

**Decision:** pin SDK 10.0.404 (Roel, 2026-12-08). CI had failed since that day because each run installed the newest .NET 10 SDK, and SDK 10.0.405 (out that day) changes three package versions in the lock files (the files that fix package versions).

**Alternatives**
- **Pin 10.0.404 (chosen):** CI installs exactly that SDK and the matching workload. No lock file changes, so CI is green at once. The runner image and Roel's PC already have it. The 10.0.16 patch reaches the client with the first SDK update PR.
- Pin 10.0.405: the same pin on that day's patch; the PR regenerates the lock files. Roel's PC then needs SDK 10.0.405, which winget did not offer yet: Microsoft's installer with an admin prompt, or every RSipe build on the PC stops after the merge.
- Keep the newest SDK: no pin; regenerate the lock files and make the error say what to run. Each .NET release (about monthly) breaks every PR and main until a lock file PR merges.

**Why:** Microsoft's advice for lock files is to pin the SDK exactly. **Undo:** easy.

### 29. How do new .NET patches reach the build?

**Decision:** a Dependabot PR (Roel, 2026-12-08).

**Alternatives**
- **Dependabot PR (chosen):** Dependabot checks weekly for a new .NET 10 SDK (major versions ignored) and opens a PR. Its CI fails at the locked restore, with a message that says what to run, until a chat pushes the regenerated lock files to it. The PC needs the new SDK before it merges.
- By hand: a chat moves the SDK when asked. A patch can go unnoticed for a while.

**Why:** with the pin, a new patch reaches CI and the app only through a PR. A workflow that regenerates lock files and pushes them was not an option: it needs a write token on PR code and adds CI minutes. **Undo:** easy.

### 30. What about lock files changed by a Windows publish?

**Decision:** caught by CI (Roel, 2026-12-08). The earlier drift came from a win-x64 publish on Roel's PC for the start-time measurement: a restore rewrites the lock files without a word, and a chat committed them with other work.

**Alternatives**
- **Caught by CI (chosen):** CI's locked restore already fails on such a PR; the new error line says what to run, and the measurement note says to publish from a throwaway worktree. No code beyond the error line.
- Script puts them back: the publish script keeps a copy of each lock file for another runtime and puts it back afterwards (about 10 lines). More code.
- Windows in lock files: add win-x64 to the runtimes of the App and Lib projects. CI restores one more runtime; the extra time is not measured.

**Why:** the cheapest route that still stops the problem. **Undo:** easy.

### 31. Should the repo be public, to get free build minutes?

**Decision:** the repo stays private for now. Roel, 2026-12-08: he picked "public", then reopened it ("I'm not really sure if I want to have the repo public, actually"), then picked the lower-CI route (record 32) instead.

**Alternatives** (from the ask chat's advice of 2026-12-08, not the exact question shown to Roel)
- **Private on Free, less CI (chosen):** stay on Free and run less CI (record 32). The $12 a month of Free compute is a hard limit with no payment method. At the 7 and 8 December pace (arithmetic, not a measured month) it runs out around 11 or 12 December.
- Public: free, unlimited standard runners. Needs fork PR approval for all outside contributors, a ruleset on main, deploy secrets in an environment. A map of the server becomes public for good (host, SSH user, paths, sudo rules, backup design); forks and clones keep it. The ingredient list (206 items with EU-14 allergens, no outside source) would go public unchecked. Scheduled workflows stop after 60 days without repo activity.
- Private, with a payment method and a budget: pay per minute. About $66 for a 30-day month at that pace, so $54 above Free (arithmetic).
- Private, GitHub Pro: about $4 a month (from other sites; GitHub's pages do not show the price). Adds only $6 of compute. Worth it only for branch rules.
- A runner on {home-server}: no Actions charge. Not advised: a bad package would run code on the home network next to the backups; the SSD is 47% worn; it differs from GitHub's runner.

**Why:** on 2026-12-08 RSipe had used 739 billed minutes (CI build 480, start-time 184, deploy 75), about 37% of Free's $12 (about 2,000 Linux minutes); 83% came from PRs. These counts are the chat's own, not GitHub's figure. ⚠️ UNCERTAIN: the docs do not say outright that a Free account's blocked usage resets on the 1st (requires human review). A scan of all 45 refs found no leaked secrets. "Go public anyway, if minutes still run short" stays open. **Undo:** going public is not fully reversible, because forks and clones keep what was public; staying private is.

### 32. How much CI should run?

**Decision:** as little CI as possible while still working. CI runs only on a push to main and by hand, never on a PR. The start-time check runs only when a PR gets the label "start-time". Before a PR leaves draft, the chat runs the build checks on the PC. Roel, 2026-12-08: "I'd really like the CI to be run as little as possible while still being functional. I'm blowing through minutes now and I don't see the value that much". This changes record 18.

**Alternatives:** not recorded, to fill in with Roel. The note names two rejected routes:
- CI on every PR, as before: 429 of the 739 minutes came from CI on PRs and 184 from the start-time check on PRs (the chat's own split, 2026-12-08);
- CI once a PR leaves draft (not taken): still about 5 minutes per PR on top of the build on main.

**Why:** the build on main already stops a broken deploy. The cost: a problem shows after the merge, not before. The start-time check had run 24 times at about 7.2 minutes each. **Undo:** easy.

### 33. How should a known package warning be fixed?

**Decision:** bump the package, never suppress the warning. Roel, 2026-12-10: "fix it". The warning (a high-severity denial-of-service advisory in an ASP.NET Core package, published 2026-12-10) made CI fail on main and every branch.

**Alternatives:** not recorded, to fill in with Roel. The note says a suppression "stays a stopgap and is not wanted".

**Why:** the patched version 10.0.16 exists. **Undo:** easy.

### 34. Should the repo have a docs folder?

**Decision:** yes, a folder with one page per feature or class, with wireframes and sequence diagrams in Mermaid (a text-based diagram format), always updated in the same PR as the change. Only in this project for now. Roel, 2026-12-07: "For other repos leave this out for now until I'm happy with the shape here."

**Alternatives:** not recorded, to fill in with Roel. The note says Roel's reference point is a wiki that publishes a folder of the repo; on GitHub the closest is the repo's folder view, which renders Markdown with Mermaid.

**Why:** wireframes show structure and text, no colours, because the app's colours were still changing. **Undo:** easy.

### 65. Which CI savings come first?

**Decision:** three savings first, in one PR: a faster photo test, no build for a change only in `tools/`, and a light branch run. Roel, 2026-12-14, in his design note, after a review of the pipeline's run times.

**Alternatives**
- **The three savings (chosen):** each saves minutes without weakening a test.
- Five more savings (not now): profile the .NET tests, build the migration bundle without a rebuild, cancel old branch runs, skip the WebAssembly relink, a shorter autopilot watch.

**Why:** GitHub Free's 2,000 minutes may run out around 20 Dec (the review's estimate, from CI run 49214621764: build job 638 s, 11 billed minutes). **Undo:** revert the PR.

### 66. Should a change only in `tools/` start a CI run?

**Decision:** no: `tools/**` is in `paths-ignore` of `ci.yml`, so a push to main that changes only `tools/` builds and deploys nothing. A Dependabot PR only in `tools/` gets no branch run: the chat runs the tool's own tests on the PC. Roel, 2026-12-14, in his design note.

**Alternatives**
- **Ignore `tools/` (chosen):** no project, test or script reads `tools/`; each such merge cost 9 to 12 minutes.
- Keep building on a `tools/` change: the app is the same, so the run proves nothing new.

**Why:** a build of an unchanged app is waste. `start-time.yml` keeps its own `tools/**` trigger. **Undo:** remove one line.

### 67. Can a branch run be cheaper than the full build?

**Decision:** yes: a run by hand takes a choice `checks`: `full` (the default) or `linux`, which runs only shellcheck and the tests of `deploy/` (about 1 billed minute, not 6 to 11). On `main` every run is full. Roel, 2026-12-14, in his design note.

**Alternatives**
- **A choice on `ci.yml` (chosen):** one workflow, one job, so no extra rounded minute.
- Full run only (before): every branch run costs 6 to 11 minutes.
- A separate workflow for the Linux checks: a second file to keep in step with `ci.yml`.

**Why:** most `deploy/` changes need only the Linux checks. A change to `src/RSipe.DAL`, `.github/` or a Dependabot NuGet, SDK or Actions PR still gets the full run. **Undo:** revert the PR.

### 68. Which branch runs may the CI-minutes PR start?

**Decision:** one light run and one full run, about 12 billed minutes. Roel, 2026-12-14, from the autopilot question.

**Alternatives**
- **Light and full run (chosen):** both paths are proven before the merge, and the after times are measured.
- Light run only (about 1 minute): the full path is proven by the first push to `main`.
- No branch runs: both proven after the merge.

**Why:** a change in `.github/` gets one full branch run by the docs' own rule. **Undo:** not applicable (a check, not a setting).

## Code standards

### 64. Braces after an if: change the rule or the code?

**Decision:** designed first, not fixed in the maintenance pass: it is a row in the plan's Bugs and changes table, status Open (Roel, 2026-12-14, from the autopilot question). Source: the maintenance pass of 2026-12-14.

**Alternatives**
- **Design it first (chosen):** decide whether the rule changes to match the code, or one clean-up PR adds the braces everywhere.
- Fix it in the maintenance PR: add braces to the 20 lines in the files the pass covers only, which leaves the rest of the repo mixed.

**Why:** the repo's standards allow an `if` without braces only for return, break, continue and throw, but more than 100 lines in the repo (about 20 in the files of the pass) hold other single statements. The choice is between a rule and over 100 lines of code, so it needs one decision for the whole repo. **Undo:** cheap: nothing is built yet.
