# Logging and monitoring

Source: project notes and chats, 2026-12-07 to 2026-12-23. Only Roel's decisions are here.

## 1. Where do the app's logs and traces go?

**Decision:** OpenObserve on the server itself: one open-source program, a sandboxed service, reachable only over an SSH tunnel, 30 days of data, no reports to its maker. The app sends OpenTelemetry, a vendor-neutral format. (Roel's product plan, revision 290, 2026-12-07; installed 2026-12-08; alternatives from Roel, 2026-12-18).

**Alternatives**
- **OpenObserve (chosen).**
- No other options were weighed: Roel's wish.

**Why:** self-hosted and free. Capped at 512 MiB (218 MiB right after the start). After 5 critical advisories, it listens on the server's own address only and is updated by hand. Never logged: login codes, tokens, email addresses (user numbers instead), allergies, photos. The user agent stays in request traces. **Undo:** only the exporter changes.

**Replaced by** [record 9](#9-what-happens-when-openobserve-nears-its-memory-limit) (2026-12-18), in part: the cap is 768 MiB.

## 2. How should alerts reach Roel?

**Decision:** push through ntfy, no mail (Roel, 2026-12-08).

**Alternatives**
- **Push via ntfy (chosen):** the free ntfy.sh app, no account, works without Google services. A long random topic name acts as the password (topics are public). Messages say only "RSipe: new errors (3)" or "RSipe down", no log data. Uses no mail.
- Mail via Migadu, capped: as the plan said, at most 4 error mails a day plus down/up mails. They count toward Migadu's 20 outgoing mails a day.
- Push for errors, mail for down/up: down and back-up (a few a month) go by mail. Still uses some of the 20 a day.

**Why:** over 20 mails a day plus 25%, Migadu refuses all outgoing mail that day (migadu.com/pricing, read 2026-12-07), sign-in mails included. **Undo:** easy.

## 3. Which app errors does the app report to the server?

**Decision:** .NET errors and JavaScript errors (Roel, 2026-12-08). The plan had said only Blazor errors.

**Alternatives**
- **.NET and JavaScript (chosen):** unhandled .NET errors (the "Something went wrong" bar) plus uncaught JavaScript errors and rejected promises. Each distinct error once per start, at most 10 per start. A start where .NET fails to load is reported too.
- Only .NET errors, as the plan said: a start that fails before .NET runs stays unseen.

**Why:** a failed start can only be seen from JavaScript, because .NET never runs then. Known gap: an error in the client's own start code before the app is built is not reported. **Undo:** easy.

## 4. Who may send an error report to the server?

**Decision:** anyone, within limits, also after login ships (Roel, 2026-12-08).

**Alternatives**
- **Anyone, with limits (chosen):** no login needed. Same-site requests only, at most 16 KB a report, at most 20 reports a minute in total. A script could still post junk within the limits: at most about 460 MB a day before compression.
- Signed-in users once login ships: open until then. Errors before sign-in and on the login screen are lost after that.

**Why:** errors on the login screen count too. One limit for all reports, not one per address, because the app sees Cloudflare's address instead of the visitor's. The same-site check is a filter, not a lock: the size cap and the rate limit are the protection. Microsoft warns that hostile users can post errors on purpose. **Undo:** easy.

**Replaced by** [record 10](#10-how-many-error-reports-may-one-client-address-send) (2026-12-22), in part: one client address has a limit of its own.

## 5. Where does the uptime check run?

**Decision:** Uptime Kuma on the home server, as the plan said (Roel, 2026-12-08).

**Alternatives**
- **Uptime Kuma on the home server (chosen):** self-hosted. Checks every 60 s that the status is "ok", alerts after 3 misses, sends to ntfy or mail. About 200 MiB; updates by hand. The home server has no systemd, so Roel does the steps himself. No checks while it or the home internet is down.
- UptimeRobot free plan: hosted in Slovakia (EU), free for any use, nothing to install. Checks every 5 minutes. Alerts by its own phone app or by mail to Roel (incoming mail, not the 20 outgoing). No ntfy on the free plan.

**Why:** nothing on the server itself can report that the server is down. The home server restarts every night (Roel, 2026-12-08); Kuma started again by itself after that (checked 2026-12-09). **Undo:** easy.

## 6. Which OpenTelemetry version does the app use?

**Decision:** pin 1.20.1, and the matching 1.20 versions of the other OpenTelemetry packages (Roel, 2026-12-08). The design had picked 1.21.0.

**Alternatives**
- **Pin 1.20.1 (chosen):** every .NET assembly stays on Ubuntu's patched runtime. Dependabot ignores OpenTelemetry minor and major updates. OpenTelemetry's own fixes wait until the hold is lifted.
- Keep 1.21.0, the newest: one extra Microsoft assembly is updated by Dependabot, like EF Core. But 1.21.0 pulls in a .NET 11 diagnostics package, which the app loads instead of the copy in .NET 10; Ubuntu's automatic .NET patches then no longer cover that assembly.

**Why:** security fixes should keep arriving through Ubuntu's updates. The hold lifts when the app leaves .NET 10 (the note first said .NET 12; the second review found that 1.21.0 has no such dependency for .NET 11). **Undo:** lift the Dependabot ignore.

## 7. Should the app watch for "no data at all"?

**Decision:** yes, a second alert, "RSipe: no data for 15 minutes", through the same ntfy topic (Roel, 2026-12-08).

**Alternatives**
- **Add it (chosen):** one more alert, checked every 5 minutes, quiet for an hour after it fires. Uptime Kuma's health call makes a trace every minute, so there is always data while things work. A day without Uptime Kuma (home server off) also gives this push. It does not cover OpenObserve itself being down: then no alert runs at all.
- No, docs only: the docs already name the gap. If OpenObserve refuses the app's token, telemetry and the error alert stop without any sign.

**Why:** the app's exporter writes its failures to no log, so a wrong token would be silent. **Undo:** easy.

## 8. May Apache's access log for rsipe.com keep the query string?

**Decision:** yes, the log stays as it is, search text and `fits=1` included (Roel, 2026-12-14, from a chat question).

**Alternatives**
- **Keep it (chosen):** both `CustomLog` lines of rsipe.com's vhost use the `combined` format, which logs the whole request line, so a search (`?q=…`) and `fits=1` are in the site's access log on the server.
- Leave the query string out for rsipe.com: a log format of its own in the vhost. One more server setting outside the repo, and less to go on when a request goes wrong.

**Why:** the log stays on Roel's own server; the app's logs and OpenObserve already keep the query string out. **Undo:** easy: a log format of its own, used by both `CustomLog` lines of the vhost file, and an Apache reload.

## 9. What happens when OpenObserve nears its memory limit?

**Decision:** raise the limit from 512 to 768 MiB, and keep its two biggest memory budgets at their old size (Roel, 2026-12-18, from a chat question).

**Alternatives**
- **Raise to 768 MiB (chosen):** cheap, as the server has memory to spare, and it buys months.
- **Check again in a week:** no change now, but a restart comes around early January if the growth goes on.
- **Set OpenObserve's own memory settings lower:** test smaller budgets on the PC first. More work, and Roel had parked it on 2026-12-09.

**Why:** its own memory grew from 352 to 395 MiB in a week with no restarts, so it would reach 512 MiB around 6 January (an estimate). Its budgets grow with the limit, so they are fixed to keep the extra room free. **Undo:** easy: the old unit file and a restart.

**Replaces** [record 1](#1-where-do-the-apps-logs-and-traces-go), in part.

## 10. How many error reports may one client address send?

**Decision:** 5 a minute, checked before the shared 20 (Roel, 2026-12-22, from a note line: fix every point the security review advises; alternatives from the note).

**Alternatives**
- **A limit per address too (chosen):** one sender can't use up the shared 20 alone. Homes and mobile networks share an address, so reports from one can be dropped.
- Only the shared limit: nothing to change, and one script can silence every other member's reports.

**Why:** the app reads the visitor's address, and the shared limit still caps a flood from many addresses. **Undo:** easy, one number.

**Replaces** [record 4](#4-who-may-send-an-error-report-to-the-server), in part.

## 11. Do share codes stay in Apache's access log?

**Decision:** yes, while only root and the site's user can read the log; if others can, the codes are masked after all (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Accept if only root and the site's user read it (chosen):** no server change. Both can read the database anyway, and a link opens only a recipe someone chose to share.
- Mask the codes in the log: the log lines of the site are changed by hand in Apache, and the server's control panel may drop the change when it rewrites the site's settings.

**Why:** nobody gains from the log what they can't already read. **Undo:** easy: a log format that cuts `/r/…`, used by both `CustomLog` lines, and an Apache reload.

## 12. Does OpenObserve get a port that other users can't take?

**Decision:** yes: ports 590 and 591, which need a right that only its service has (Roel, 2026-12-23, recommendation picked, from the autopilot question).

**Alternatives**
- **Ports under 1024 now (chosen):** one sitting on the server, but the SSH tunnel command changes and CI must prove the ports first.
- Its own bug later: a smaller change, but a second sitting and restart.
- Leave it: another user could take the port while OpenObserve is down, after a break-in on another site.

**Why:** not asked. **Undo:** easy: the old files.
