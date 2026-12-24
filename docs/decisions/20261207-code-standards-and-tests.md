# Code standards and tests

Source: project notes, the maintenance pass of 2026-12-14, "Bug list 2026-12-15 B", "Tests: in-memory SQLite database", "Seen nearby 2026-12-21", "Speed review: faster tests and format check", the maintenance pass of 2026-12-22 (record 12) and "Load-proof the SMTP silent handshake test" (records 13 and 14). Dates: 2026-12-07 to 2026-12-24. Only Roel's decisions are here.

## 1. Braces after an if: change the rule or the code?

**Decision:** designed first, not fixed in the maintenance pass: it is a row in the plan's Bugs and changes table, status Open (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **Design it first (chosen):** decide whether the rule changes to match the code, or one clean-up PR adds the braces everywhere.
- Fix it in the maintenance PR: add braces to the 20 lines in the files the pass covers only, which leaves the rest of the repo mixed.

**Why:** the repo's standards allow an `if` without braces only for return, break, continue and throw, but more than 100 lines in the repo (about 20 in the files of the pass) hold other single statements. The choice is between a rule and over 100 lines of code, so it needs one decision for the whole repo. **Undo:** cheap: nothing is built yet.

**Replaced by** [record 3](#3-braces-after-an-if-add-them-or-change-the-rule) (2026-12-15): the braces are added, the rule stays.

## 2. Should code check non-nullable parameters for null?

**Decision:** no. No `ArgumentNullException.ThrowIfNull` or similar where nullable reference types already warn; a value is checked once where it enters the code, as `Program.cs` does for the connection string (Roel, 2026-12-07, from a note line; alternatives from Roel, 2026-12-18). It was removed in all 7 places.

**Alternatives**
- **Check once where a value enters (chosen).**
- No other options were weighed: Roel's wish.

**Why:** the compiler already warns about null for these parameters. **Undo:** none: a coding habit.

## 3. Braces after an if: add them, or change the rule?

**Decision:** add them: one clean-up PR puts braces on every one-line body the rule does not allow, and the rule stays (Roel, 2026-12-15, from the autopilot question).

**Alternatives**
- **Add the braces (chosen):** 510 bodies in `src` and `tests` (408 in `.cs`, 102 in `.razor`), no change in behaviour.
- Change the rule in RS.AI for all projects (Claude's advice): no code change.
- Change the rule for RSipe only.
- Braces on every body, `return` too: the build checks it, but 502 more bodies change (437 in `.cs`, 65 in `.razor`, line scan of main).

**Why:** Roel's pick. **Undo:** costly once merged (a big diff), but no change in behaviour.

**Replaces** [record 1](#1-braces-after-an-if-change-the-rule-or-the-code).

## 4. Should a test guard the brace rule?

**Decision:** yes: `BracesTests` reads every `.cs` and `.razor` file under `src` and `tests`, without `Migrations`, and names the file and line of each body without braces that is not a `return`, `break`, `continue`, `throw` or `yield break` on the line below its condition (Roel, 2026-12-15, from the autopilot question).

**Alternatives**
- **A scan test, like `LoadingTests` (chosen):** a new body without braces fails the tests.
- Review only: a new one can slip through between reviews.

**Why:** the build's IDE0011 cannot tell the allowed bodies apart. **Undo:** easy, delete the test.

## 5. Where do the tests keep their database?

**Decision:** each `AppFactory` runs on its own in-memory SQLite database, and one connection that the factory holds open keeps it alive until the factory is disposed (Roel, 2026-12-17, from a note line).

**Alternatives**
- **In-memory database (chosen):** no database file is written. One test makes a tiny file, to hold something that is not a database. The in-memory database locks per table and a file locks the whole file, so a race can fail differently than on the server.
- A temp file per factory, as before: every test applied all migrations and the seed data to a new file, which wrote a lot to the SSD.
- A RAM disk for the temp folder: no file writes to the SSD, but it needs an extra tool and holds RAM all the time.
- A migrated template file, copied per test: fewer writes, but still a file per test.

**Why:** Roel wants the tests to leave his SSD alone and the PC's memory use low. **Undo:** easy, one constructor in `AppFactory`.

## 6. How do the admin Ingredients page's open-forms rules get a test?

**Decision:** a plain C# class in `src/RSipe.Client` that the page calls, with unit tests (Roel, 2026-12-21, from the autopilot question).

**Alternatives**
- **A plain class with unit tests (chosen):** no new test dependency, and the page's behaviour stays.
- Add bUnit, a new test dependency that renders components: the page is tested as it renders, but it is a new dependency.
- Leave the rules untested: no new code, but a change can break them without a test noticing.

**Why:** Roel's pick: no new dependency and the behaviour stays. **Undo:** easy, the class and its tests go again.

## 7. Do the photo tests keep writing to the temp folder?

**Decision:** yes, on disk (Roel, 2026-12-21, from the autopilot question).

**Alternatives**
- **On disk (chosen):** a few KB per test, removed after each one.
- A fake store: the tests would stop proving the real file code (renames, sweep by last write).
- An in-memory photo store behind an interface in `src/`: no disk writes, but the real file code is not tested.

**Why:** the tests must prove the real file code. **Undo:** a design later.

## 8. Are the brace-only edits of PR 101 and the 9 CSS files of PR 99 read again in full?

**Decision:** no, dropped (Roel, 2026-12-21, from the autopilot question).

**Alternatives**
- **No, dropped (chosen):** merged 6 days earlier, two maintenance passes since, no flaw known.
- Read them again in full: certain, but the passes already read the code.

**Why:** two maintenance passes since the merge found no flaw. **Undo:** easy, read them at the next maintenance pass.

## 9. Do the seed readers share a SQL helper and a separator setting?

**Decision:** no, dropped (Roel, 2026-12-21, from the autopilot question).

**Alternatives**
- **No, dropped (chosen):** no flaw, and the code is what the migrations already ran.
- Share a SQL helper and a separator setting: less repeated code, but it changes code that migrations already ran.

**Why:** no flaw, and migrations already ran this code. **Undo:** easy, a small server PR.

## 10. What does the format check before a merge look at?

**Decision:** whitespace only before each merge, and the full `dotnet format` once in each maintenance pass (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Whitespace, full in maintenance (chosen):** 7 to 8 s instead of 51 s, no extra code, but a wrong `using` order, an extra `this.` or `Int32` can sit on `main` until that pass.
- Whitespace plus those three rules: 32 s, nothing slips through, most of the gain is gone.
- Whitespace plus a text-scan test like `BracesTests`: 7 to 8 s, nothing slips through, about 40 lines (estimate) to maintain.
- Whitespace only: 7 to 8 s, nobody checks the three rules.

**Why:** the build reports every other style rule that was tried, and these three change nothing in how the app works. **Undo:** easy, one command in the docs.

## 11. Which points of the speed review are done?

**Decision:** every point marked "do it", none marked unsure or skip (Roel, 2026-12-22, from a note line).

**Alternatives**
- **The "do it" points (chosen):** among them the request delegate generator, one migrated test database per run and a short telemetry export time-out.
- The unsure points, such as more paid build minutes or a runner at home: not done.
- The skip points, such as one shared app per test class or other garbage collection settings: more risk or no measured gain.

**Why:** Roel's pick. **Undo:** easy, each point is its own change.

## 12. Do the removed code comments go back into the source?

**Decision:** yes, restore them in the seven JS and CSS files they were taken from on 2026-12-21 to fit the download budget (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Yes, restore them (chosen):** the source explains itself again; comments that no longer match the code are fixed.
- No, keep them out: the pick of 2026-12-21 stands, and the files stay without them.

**Why:** the publish now strips comments by itself ([record 15 of Start speed and the start animation](20261207-start-speed.md#15-how-do-the-clients-css-and-js-ship-without-their-comments)), so the shipped size no longer depends on them. **Undo:** easy, remove the comments again.

## 13. How does the mail sender's test with a silent server stay green on a busy PC?

**Decision:** a fake clock: `SmtpMailSender` takes its `TimeProvider` from outside and the test moves it by hand, so the test proves the real times (2 s per address, 12 s per try, 25 s per mail) instead of measuring the wall clock (Roel, 2026-12-24, from the autopilot question).

**Alternatives**
- **A fake clock (chosen):** the test drives every wait, so load cannot fail it and the app's own times are what it proves.
- Longer times and wider limits, only the test changed: a loaded PC still fails it, and the run where both timers were late (the server saw 1 connection instead of 2) stays unfixed.

**Why:** the test failed whenever the PC was loaded (0.95 to 3.98 s against a 0.95 s bound) and sometimes in CI, while the code was right. **Undo:** cheap, one constructor parameter and the tests.

## 14. Which other tests that can fail on a busy PC are fixed in the same PR?

**Decision:** all three groups offered: the import speed test gets a longer text (2,000,000 characters) with a 10 s limit, `ApiStatus` gets an optional clock for the two retry-wait tests, and the short waiting limits of 2 to 5 s become 10 s (Roel, 2026-12-24, from the autopilot question).

**Alternatives**
- **All three groups (chosen):** the same flaw, though no failure of these is recorded; each group is cheap on its own.
- Only the mail sender's tests: leaves the same flaw in the other tests.

**Why:** Roel's pick; the connection check costs a start-time comparison on the Zenfone before the PR leaves draft. **Undo:** cheap, each group on its own.
