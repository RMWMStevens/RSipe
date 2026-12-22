# Delivery and CI

Source: project notes, the features "Bug list 2026-12-13" and "CI minutes: faster tests and fewer runs", "Seen nearby: CI, tools and tests", "Dependabot: dotnet-sdk 10.0.405", "CI: skip the .NET tests and the format check on main", "Speed review: faster tests and format check", "Speed review: smaller download and precompiled server" and "Seen nearby: deploy script and CI". Dates: 2026-12-06 to 2026-12-22. Only Roel's decisions are here. Later CI decisions are in [CI runs and runners](20261222-ci-runs.md).

## 1. How does a release reach the server?

**Decision:** every push to main builds, tests, publishes and deploys over SSH with a key that runs only the deploy script. The script unpacks the release into a new folder, migrates, switches and checks health, switching back on failure (Roel, 2026-12-06 and 2026-12-07; alternatives from Roel, 2026-12-18).

**Alternatives**
- **Deploy over SSH from CI (chosen).**
- No other options were weighed: Roel's wish.
- Turned down: a GitHub environment (not on Free for private repos), a rollback drill (CI's script test proves the same switch), one big wiring PR (reviewed files are safer).

**Why:** the deploy key can do nothing else, so the server is the limit. Rollback moves only code, so migrations must work with the previous release. **Undo:** new job and script.

**Replaced by** [record 19](#19-does-a-push-to-main-still-run-the-net-tests-and-the-format-check) (2026-12-21), in part: a push to main no longer runs the .NET tests or the format check.

## 2. Does the server carry its own .NET, or use Ubuntu's?

**Decision:** Ubuntu's ASP.NET Core 10 runtime; the release is "framework-dependent" (it does not carry .NET itself). Roel, 2026-12-07: "I actually want to do the runtime install and auto-updating like you mentioned sooner rather than later". Changed from the first deploy, which carried its own runtime.

**Alternatives** (from the plan's table; no question was recorded)
- **Ubuntu's runtime (chosen):** release 24 MB, tarball about 23 MiB, deploy job 17 s. Ubuntu installs .NET security fixes by itself and restarts the app (fixes reached Ubuntu 0 to 13 days after Microsoft, median 4 days, for 10.0.7 to 10.0.15).
- Own runtime in each release: every release and the migration tool carry .NET. Release 129 MB on disk, tarball 111 MiB, deploy job 45 to 62 s. .NET security fixes arrive only with a new deploy.

**Why:** smaller releases and automatic security fixes. **Undo:** possible, per the plan's undo steps.

## 3. Should the repo have a docs folder?

**Decision:** yes, a folder with one page per feature or class, with wireframes and sequence diagrams in Mermaid (a text-based diagram format), always updated in the same PR as the change. Only in this project for now. Roel, 2026-12-07: "For other repos leave this out for now until I'm happy with the shape here." Alternatives from Roel, 2026-12-18.

**Alternatives**
- **A docs folder in the repo (chosen):** GitHub shows its Markdown with Mermaid, and a PR updates it with the code. It is the closest to Roel's reference point, a wiki that publishes a folder of the repo.
- **GitHub's own wiki:** built into GitHub, but a separate repo, so a PR cannot update it with the code.

**Why:** wireframes show structure and text, no colours, because the app's colours were still changing. **Undo:** easy.

## 4. Which .NET SDK does the build use?

**Decision:** pin SDK 10.0.404 (Roel, 2026-12-08). CI had failed since that day because each run installed the newest .NET 10 SDK, and SDK 10.0.405 (out that day) changes three package versions in the lock files.

**Alternatives**
- **Pin 10.0.404 (chosen):** CI installs exactly that SDK and the matching workload. No lock file changes, so CI is green at once. The runner image and Roel's PC already have it. The 10.0.16 patch reaches the client with the first SDK update PR.
- Pin 10.0.405: the PR regenerates the lock files. Roel's PC then needs SDK 10.0.405, which winget did not offer yet: Microsoft's installer with an admin prompt, or RSipe builds on the PC stop.
- Keep the newest SDK: no pin; regenerate the lock files and make the error say what to run. Each .NET release (about monthly) breaks every PR and main until a lock file PR merges.

**Why:** Microsoft's advice for lock files is to pin the SDK exactly. **Undo:** easy.

## 5. How do new .NET patches reach the build?

**Decision:** a Dependabot PR (Roel, 2026-12-08).

**Alternatives**
- **Dependabot PR (chosen):** Dependabot checks weekly for a new .NET 10 SDK (major versions ignored) and opens a PR. Its CI fails at the locked restore, with a message that says what to run, until a chat pushes the regenerated lock files to it. The PC needs the new SDK before it merges.
- By hand: a chat moves the SDK when asked. A patch can go unnoticed for a while.

**Why:** with the pin, a new patch reaches CI and the app only through a PR. A workflow that regenerates lock files and pushes them was not an option: it needs a write token on PR code and adds CI minutes. **Undo:** easy.

**Replaced by** [record 18](#18-how-is-dependabots-net-sdk-pr-applied) (2026-12-14), in part: the lock files go on an own branch. The PR gets no CI run by itself ([record 8](#8-how-much-ci-should-run)).

## 6. What about lock files changed by a Windows publish?

**Decision:** caught by CI (Roel, 2026-12-08). The earlier drift came from a win-x64 publish on Roel's PC for the start-time measurement: a restore rewrites the lock files without a word, and a chat committed them with other work.

**Alternatives**
- **Caught by CI (chosen):** CI's locked restore already fails on such a PR; the new error line says what to run, and the measurement note says to publish from a throwaway worktree. No code beyond the error line.
- Script puts them back: the publish script keeps a copy of each lock file for another runtime and puts it back afterwards (about 10 lines). More code.
- Windows in lock files: add win-x64 to the runtimes of the App and Lib projects. CI restores one more runtime; the extra time is not measured.

**Why:** the cheapest route that still stops the problem. **Undo:** easy.

## 7. Should the repo be public, to get free build minutes?

**Decision:** private for now (Roel, 2026-12-08). He reopened "public", then picked less CI ([record 8](#8-how-much-ci-should-run)).

**Alternatives**
- **Private on Free, less CI (chosen):** Free's $12 of compute is a hard limit; at the pace of 7 and 8 Dec (arithmetic) it runs out around 11 or 12 Dec.
- Public: free, unlimited runners; the server's map and the 206 unchecked ingredients go public for good.
- Private, paid usage: about $66 a 30-day month, $54 above Free.
- Private, GitHub Pro: about $4 a month, $6 more compute.
- Runner on {home-server}: no Actions charge; a bad package runs beside the backups.

**Why:** 739 billed minutes used by 2026-12-08, about 37% of Free's $12. ⚠️ UNCERTAIN: a reset of blocked usage on the 1st is undocumented (requires human review). **Undo:** going public can't be fully undone.

**Replaced by** [record 14](#14-should-the-repo-go-public-later-if-build-minutes-run-short) (2026-12-14): for good.

## 8. How much CI should run?

**Decision:** as little CI as possible while still working (Roel, 2026-12-08; alternatives from the note). CI runs only on a push to main and by hand, never on a PR. The start-time check runs only when a PR gets the label "start-time". Before a PR leaves draft, the chat runs the build checks on the PC.

**Alternatives**
- **Only on main and by hand (chosen):** the fewest minutes.
- **CI on every PR:** the state before. 429 of the 739 minutes came from CI on PRs and 184 from the start-time check on PRs (the chat's own split, 2026-12-08).
- **CI once a PR leaves draft:** still about 5 minutes per PR on top of the build on main.

**Why:** the build on main already stops a broken deploy. The cost: a problem shows after the merge, not before. The start-time check had run 24 times at about 7.2 minutes each. **Undo:** easy.

**Replaces** [record 5 of Start speed and the start animation](20261207-start-speed.md#5-should-every-pr-have-a-start-time-check).

## 9. How should a known package warning be fixed?

**Decision:** bump the package, never suppress the warning. Roel, 2026-12-10: "fix it". The warning (a high-severity denial-of-service advisory in an ASP.NET Core package, published 2026-12-10) made CI fail on main and every branch. Alternatives from the note.

**Alternatives**
- **Bump to 10.0.16 (chosen):** the patched version.
- **Suppress the advisory:** CI is green at once, but the note calls it a stopgap that "is not wanted".
- **Turn the audit off:** no failures from new advisories, but new advisories go unseen too.

**Why:** the patched version 10.0.16 exists. **Undo:** easy.

## 10. Which CI savings come first?

**Decision:** three savings first, in one PR: a faster photo test, no build for a change only in `tools/`, and a light branch run (Roel, 2026-12-14, in his design note, after a review of the pipeline's run times).

**Alternatives**
- **The three savings (chosen):** each saves minutes without weakening a test.
- Five more savings (not now): profile the .NET tests, build the migration bundle without a rebuild, cancel old branch runs, skip the WebAssembly relink, a shorter autopilot watch.

**Why:** GitHub Free's 2,000 minutes may run out around 20 Dec (the review's estimate, from CI run 49214621764: build job 638 s, 11 billed minutes). **Undo:** revert the PR.

## 11. Should a change only in `tools/` start a CI run?

**Decision:** no: `ci.yml` leaves out `tools/**`, so a push to main that changes only `tools/` builds and deploys nothing. A Dependabot PR only in `tools/` gets no branch run: the chat runs the tool's own tests on the PC (Roel, 2026-12-14, in his design note).

**Alternatives**
- **Ignore `tools/` (chosen):** no project, test or script reads `tools/`; each such merge cost 9 to 12 minutes.
- Keep building on a `tools/` change: the app is the same, so the run proves nothing new.

**Why:** a build of an unchanged app is waste. `start-time.yml` keeps its own `tools/**` trigger. **Undo:** remove one line.

## 12. Can a branch run be cheaper than the full build?

**Decision:** yes: a run by hand takes a choice `checks`: `full` (the default) or `linux`, only shellcheck and the tests of `deploy/` (about 1 billed minute, not 6 to 11). On main every run is full (Roel, 2026-12-14, in his design note).

**Alternatives**
- **A choice on `ci.yml` (chosen):** one workflow, one job, so no extra rounded minute.
- Full run only (before): every branch run costs 6 to 11 minutes.
- A separate workflow: a second file to keep in step with `ci.yml`.

**Why:** most `deploy/` changes need only the Linux checks. Changes to `src/RSipe.DAL`, `.github/` or a Dependabot NuGet, SDK or Actions PR still get the full run. **Undo:** revert the PR.

**Replaced by** [record 19](#19-does-a-push-to-main-still-run-the-net-tests-and-the-format-check) (2026-12-21) and [record 1 of CI runs and runners](20261222-ci-runs.md#1-do-runs-by-hand-run-the-tests-and-format-check) (2026-12-22), in part: what a run does.

## 13. Which branch runs may the CI-minutes PR start?

**Decision:** one light run and one full run, about 12 billed minutes (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **Light and full run (chosen):** both paths are proven before the merge, and the after times are measured.
- Light run only (about 1 minute): the full path is proven by the first push to main.
- No branch runs: both proven after the merge.

**Why:** a change in `.github/` gets one full branch run by the docs' own rule. **Undo:** not applicable (a check, not a setting).

## 14. Should the repo go public later, if build minutes run short?

**Decision:** no, RSipe stays private, also when build minutes run short (Roel, 2026-12-14, from a chat message).

**Alternatives**
- **Stay private (chosen):** CI has to fit in Free's $12 a month, with the savings of [record 8](#8-how-much-ci-should-run), [record 10](#10-which-ci-savings-come-first), [record 11](#11-should-a-change-only-in-tools-start-a-ci-run) and [record 12](#12-can-a-branch-run-be-cheaper-than-the-full-build).
- Go public when minutes run short: free runners, but the server's map and the unchecked ingredient list become public for good, as [record 7](#7-should-the-repo-be-public-to-get-free-build-minutes) says.

**Why:** Roel, 2026-12-14: "I won't make RSipe public, drop that suggestion." **Undo:** going public later is possible but can't be fully undone.

**Replaces** [record 7](#7-should-the-repo-be-public-to-get-free-build-minutes).

## 15. How does CI lock the restore without stopping Dependabot?

**Decision:** the commands lock the restore (`--locked-mode` in `ci.yml`, `RestoreLockedMode` in `publish-app.sh`), and `Directory.Build.props` no longer does when `GITHUB_ACTIONS` is true (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **Lock in the commands (chosen):** CI stays as strict. Dependabot's updater also runs as an Actions job, so it can change lock files again.
- Skip only for Dependabot: GitHub does not document which variable its updater sets, so it may not work.
- Leave it: its weekly NuGet run failed 12 times with `NU1004` (2026-12-14), so each patch is bumped by hand.

**Why:** the weekly NuGet PR opens again. **Undo:** easy, put the line back.

## 16. How do we find why the .NET Test step grew from 109 s to 247 s?

**Decision:** profile the tests per class once on the PC with xUnit's own `-result-xml`, and change nothing in CI (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **Profile locally once (chosen):** no package, no CI minutes. A shared test host is proposed afterwards for Roel to pick.
- A TRX report in CI: needs the package `Microsoft.Testing.Extensions.TrxReport` and makes each run longer.
- Drop it.

**Why:** the test host start cost shows locally. **Undo:** easy, nothing in CI changes.

## 17. Should CI's Build skip the WebAssembly relink?

**Decision:** no, it stays (Roel, 2026-12-14, from the autopilot question). The relink takes about 20 s in Build.

**Alternatives**
- **Drop the idea (chosen).**
- Set `InvariantGlobalization` and `RunAOTCompilation` for publish only: saves the 20 s.

**Why:** tests and dev builds would then behave differently from the published app. **Undo:** easy, it can be built later.

**Replaced by** [record 4 of CI runs and runners](20261222-ci-runs.md#4-where-does-the-build-skip-the-webassembly-link-step) (2026-12-22), in part: CI's build of the app skips it.

## 18. How is Dependabot's .NET SDK PR applied?

**Decision:** on an own branch with the bump and the regenerated lock files, once the other PRs that change NuGet versions have merged; Dependabot then closes its PR by itself (Roel, 2026-12-14, from a note line).

**Alternatives**
- **Own branch (chosen):** the lock files are regenerated once, after the other NuGet changes. It also holds the `start-time.yml` change that the base needs.
- Push the lock files to Dependabot's branch: works too, and stays the documented route in [The .NET SDK](../dotnet-sdk.md) when no other PR is in the way.

**Why:** one regeneration instead of one per merged PR. **Undo:** easy, the next SDK PR can use the other route.

**Replaces** [record 5](#5-how-do-new-net-patches-reach-the-build), in part: where the lock files go.

## 19. Does a push to main still run the .NET tests and the format check?

**Decision:** no: the `Test` and `Check formatting` steps run only by hand; the PC checks before a merge are the test and format run (Roel, 2026-12-21, in the feature note).

**Alternatives**
- **Skip both on main (chosen):** a push to main takes about 5 min 15 s instead of 14 min 55 s (estimate, run 50805419806).
- A deploy-only main run plus a size-only branch run: not chosen.
- Leave as is: a push to main costs about 15 min.

**Why:** too few Actions minutes. Risk: two PRs that pass alone can break each other, untested; a compile error still fails. **Undo:** drop the two `if`s.

**Replaces** [record 1](#1-how-does-a-release-reach-the-server) and [record 12](#12-can-a-branch-run-be-cheaper-than-the-full-build), in part.

**Replaced by** [record 1 of CI runs and runners](20261222-ci-runs.md#1-do-runs-by-hand-run-the-tests-and-format-check) (2026-12-22), in part: by hand only when asked.

## 20. Does the first speed change also move `ci.yml` to the whitespace check?

**Decision:** no, the later CI change (speed review points 5 to 8) changes the format step (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Leave it to the CI change (chosen):** no CI run now, a run by hand keeps the full format check until then, and the faster tests are not tried on Linux before this merge.
- Change it here too: the PC and CI do the same at once and Linux runs the tests before the merge, for about 15 billed minutes extra.

**Why:** the CI change needs its own full run anyway. **Undo:** easy, one line in `ci.yml`.

## 21. Is the server published precompiled (ReadyToRun)?

**Decision:** yes, together with the request delegate generator (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Precompile (chosen):** the first calls after a deploy are faster; each release takes about 20 MB more, and CI takes some more time.
- Leave it: smaller releases, the same speed once warm.

**Why:** the first visitors after a deploy wait less. **Undo:** one setting.

## 22. Which gaps in the deploy script get fixed?

**Decision:** all three: a stopped GitHub job, two deploys at once, a failed release (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **All three (chosen):** as in {other-site}. A failed release's files are removed; its logs stay.
- Only the first two: a failed release stays, and counts as one of the 3 kept.
- None: no install step.

**Why:** a sick release must not stay live, or push out good ones. **Undo:** install the old script.

## 23. What does the server do when the GitHub job stops after the upload?

**Decision:** it finishes the deploy (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Finish (chosen):** live when healthy, else rolled back. GitHub can show "cancelled" for a live release.
- Stop before the switch: cancelling works longer, but a migration may have run and half-done files stay.

**Why:** the server always ends in a known state. **Undo:** a few lines and an install.

## 24. What does a second deploy do while one is running?

**Decision:** it stops at once and changes nothing (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Stop at once (chosen):** as in {other-site}. That run is red; running its deploy job again fixes it.
- Wait up to 2 minutes, then fail: fewer red runs.

**Why:** it is rare, because runs on `main` wait for each other. **Undo:** one line and an install.

## 25. Where is the new deploy script tested on Linux?

**Decision:** on the server, in the install step; the PR may merge before that (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **On the server (chosen):** fake releases in a temporary folder; installed only when all tests pass.
- Wait for GitHub: the PR stays a draft until jobs start again.

**Why:** GitHub starts no jobs now, and the merge doesn't change the deploy script on the server. **Undo:** not needed, this PR only.
