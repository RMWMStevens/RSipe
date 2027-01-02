# Download size

Source: the features "Small size cuts", "Fetch client and SIMD", "Cooking statistics", "At home", "More tags and filters" and "Highest spice level in the food rules". Dates: 2026-12-24 and 25. Only Roel's decisions are here. Earlier records on the download budget are on [Start speed and the start animation](20261207-start-speed.md).

## 1. What else is cut from the first download?

**Decision:** five cuts, −50.7 KiB measured locally (Roel, 2026-12-24): strip `dotnet.native.js`'s comments, our own `ResxLocalizer<T>` instead of the localization package, the two 512 px icons move to `/img/`, no fast-write JSON code, and join the screen stylesheets.

**Alternatives**
- **These five (chosen):** no feature lost.
- Own fetch client (−109.4), SIMD off (−36.9): PR 2 of size cuts, needs tests and a phone check.
- Minify, admin pages on demand, link for size: smaller gains, harder debugging or a large job.

**Why:** pays for new features' growth. **Undo:** each cut on its own.

**Replaces** [record 14](20261207-start-speed.md#14-how-does-main-get-back-under-the-download-budget) and [record 15](20261207-start-speed.md#15-how-do-the-clients-css-and-js-ship-without-their-comments) of Start speed and [record 2 of Big file splits](20261214-big-file-splits.md#2-how-is-appcss-split), in part.

## 2. How far does the download budget come down?

**Decision:** to 3160 KiB (2026-12-24). Roel: 3150 while CI's size with the open PRs counted stays under it, and raise the number when the open PRs need it. CI on 2026-12-24 at 22:20: the cuts branch 3127.8, the open PRs +25.8 and +0.7: 3154.3 together, a sum, not one build.

**Alternatives**
- **3160 KiB (chosen, Claude's number):** fits that sum, fails on growth again.
- 3150 KiB: the open PRs together would fail it and stop the deploy.
- 3200 KiB: hides about 40 KiB of new growth.

**Why:** the cuts make room again. **Undo:** one number, its test and the docs.

**Replaces** [record 22 of Start speed](20261207-start-speed.md#22-may-the-download-budget-stay-up-until-the-size-investigation-has-run).

**Replaced by** [record 3](#3-do-our-own-fetch-client-and-simd-off-go-in-too) (2026-12-24), in part: the number is 3010 KiB.

## 3. Do our own fetch client and SIMD off go in too?

**Decision:** both, in a PR of their own after the small cuts (Roel, 2026-12-24, from a note line). The budget comes down with them, to 3010 KiB by the rule of record 2.

**Alternatives**
- **Both (chosen):** 166.6 KiB less, no feature lost; our own code is in the path of every call.
- Only the small cuts: no new code there, 166.6 KiB more to load.
- A shorter list of code compiled ahead of time, or none: 101 to 745 KiB less, but a slower start or a later list.

**Why:** room for new features without a slower start. **Undo:** SIMD is one setting; the client can go back in one PR, no data involved.

**Replaces** [record 2](#2-how-far-does-the-download-budget-come-down), in part.

**Replaced by** [record 4](#4-what-happens-when-a-build-is-over-the-download-budget) (2026-12-24), in part: the number is 3015 KiB.

## 4. What happens when a build is over the download budget?

**Decision:** raise the budget by what the build needs, with a record and without asking or waiting, until the queued size cuts are in (Roel, 2026-12-24, from a note line).

**Alternatives**
- No other options were weighed: Roel's wish.

**Why:** a feature doesn't wait for the size cuts. First used on 2026-12-25, 3010 to 3015 KiB, for the recipes and week plan of [At home](20261223-at-home.md): CI measured 3014.0 KiB. **Undo:** one number, its test and the docs.

**Replaces** [record 3](#3-do-our-own-fetch-client-and-simd-off-go-in-too), in part.

**Replaced by** [record 5](#5-how-far-does-the-budget-go-up-for-statistics) (2026-12-25), in part: the number is 3025 KiB.

## 5. How far does the budget go up for Statistics?

**Decision:** to 3025 KiB (2026-12-25), under the rule of record 4. CI measured 3022.2 KiB with the Statistics page, and 3012.4 on `main`.

**Alternatives**
- **3025 KiB (chosen, Claude's number):** fits, with 2.8 KiB left.
- 3020 KiB: 2.2 KiB too low.
- Cut the page to fit 3015 KiB: not tried, cuts are their own work.

**Why:** the page is needed and the cuts are queued. **Undo:** one number, its test and the docs.

**Replaces** [record 4](#4-what-happens-when-a-build-is-over-the-download-budget), in part.

**Replaced by** [record 6](#6-how-far-does-the-budget-go-up-for-the-cooked-sheets-at-home-part) (2026-12-25), in part: the number is 3035 KiB.

## 6. How far does the budget go up for the Cooked sheet's At home part?

**Decision:** to 3035 KiB (2026-12-25), under the rule of record 4. A local publish with Statistics and this part measured 3023.9 KiB.

**Alternatives**
- **3035 KiB (chosen, Claude's number):** room for CI, which has read up to 8.2 KiB above a local publish ([Deployment](../features/deployment.md#checks-before-a-merge)).
- Keep 3025 KiB: 1.1 KiB above the local number, so CI would fail.
- Cut the part to fit: cuts are their own work.

**Why:** the part is needed and the cuts are queued. **Undo:** one number, its test and the docs.

**Replaces** [record 5](#5-how-far-does-the-budget-go-up-for-statistics), in part.

**Replaced by** [record 7](#7-how-far-does-the-budget-go-up-for-more-tags-and-filters) (2026-12-25), in part: the number is 3045 KiB.

## 7. How far does the budget go up for more tags and filters?

**Decision:** to 3045 KiB (2026-12-25), under the rule of record 4. A local publish with the At home part and these filters measured 3035.4 KiB.

**Alternatives**
- **3045 KiB (chosen, Claude's number):** room for CI, which has read up to 8.2 KiB above a local publish.
- 3040 KiB: 4.6 KiB above the local number, and CI counted 7.0 more on the last build of this branch.
- Cut the filters to fit 3035 KiB: not tried, cuts are their own work.

**Why:** the filters are needed and the cuts are queued. **Undo:** one number, its test and the docs.

**Replaces** [record 6](#6-how-far-does-the-budget-go-up-for-the-cooked-sheets-at-home-part), in part.

**Replaced by** [record 8](#8-how-far-does-the-budget-go-up-for-the-highest-spice-level) (2026-12-25), in part: the number is 3050 KiB.

## 8. How far does the budget go up for the highest spice level?

**Decision:** to 3050 KiB (2026-12-25), under the rule of record 4. CI measured 3047.6 KiB with the highest spice level.

**Alternatives**
- **3050 KiB (chosen, Claude's number):** fits, with 2.4 KiB left.
- Cut the feature to fit 3045 KiB: not tried, cuts are their own work.

**Why:** the warning is needed and the cuts are queued. **Undo:** one number, its test and the docs.

**Replaces** [record 7](#7-how-far-does-the-budget-go-up-for-more-tags-and-filters), in part.

**Replaced by** [record 9](#9-how-far-does-the-budget-go-up-for-the-spice-level-with-the-diet-and-allergen-filters) (2026-12-25), in part: the number is 3055 KiB.

## 9. How far does the budget go up for the spice level with the diet and allergen filters?

**Decision:** to 3055 KiB (2026-12-25), under the rule of record 4. CI measured 3050.2 KiB with both features, and a local publish 3042.5.

**Alternatives**
- **3055 KiB (chosen, Claude's number):** fits, with 4.8 KiB left.
- Keep 3050 KiB: 0.2 KiB too low, so CI fails.
- Cut a feature to fit 3050 KiB: not tried, cuts are their own work.

**Why:** both features are needed and the cuts are queued. **Undo:** one number, its test and the docs.

**Replaces** [record 8](#8-how-far-does-the-budget-go-up-for-the-highest-spice-level), in part.

**Replaced by** [record 10](#10-how-far-does-the-budget-go-up-for-guest-rules) (2026-12-25), in part: the number is 3065 KiB.

## 10. How far does the budget go up for guest rules?

**Decision:** to 3065 KiB (2026-12-25), under the rule of record 4. A local publish with guest rules measured 3055.4 KiB.

**Alternatives**
- **3065 KiB (chosen, Claude's number):** room for the up to 8.2 KiB that CI has measured above a local publish.
- 3057 KiB: fits the local publish, but CI would likely fail.
- Cut a feature to fit 3055 KiB: not tried, cuts are their own work.

**Why:** the feature is needed and the cuts are queued. **Undo:** one number, its test and the docs.

**Replaces** [record 9](#9-how-far-does-the-budget-go-up-for-the-spice-level-with-the-diet-and-allergen-filters), in part.

**Replaced by** [record 11](#11-how-far-does-the-budget-go-up-for-back-and-quitting) (2026-12-25), in part: the number is 3070 KiB.

## 11. How far does the budget go up for Back and quitting?

**Decision:** to 3070 KiB (2026-12-25), under the rule of record 4. CI measured 3068.5 KiB.

**Alternatives**
- **3070 KiB (chosen, Claude's number):** fits what CI measured.
- Cut something to fit 3065 KiB: cuts are their own work.

**Why:** the feature is needed and the cuts are queued. **Undo:** one number, its test and the docs.

**Replaces** [record 10](#10-how-far-does-the-budget-go-up-for-guest-rules), in part.

**Replaced by** [record 12](#12-how-far-does-the-budget-go-up-for-short-texts-with-an-info-button) (2026-12-26), in part: the number is 3075 KiB.

## 12. How far does the budget go up for Short texts with an info button?

**Decision:** to 3075 KiB (2026-12-26), under the rule of record 4: CI measured 3070.1 KiB at `3f35157a` ([Download size](../features/download-size.md)). The autopilot chat's own choice at night; Roel has not confirmed it.

**Alternatives**
- **3075 KiB (chosen):** room for CI, which reads up to 8.2 KiB above a local publish.
- Trim the branch to fit 3070 KiB: the clean trims reach about 0.3 KiB.
- Partial AOT off: saves 674 KiB, costs 52 to 61 ms of cached start; Roel's rule is no slower start.

**Why:** the growth is the feature's own code; no clean cut reaches the room CI needs. **Undo:** one number, its test and the docs.

**Replaces** [record 11](#11-how-far-does-the-budget-go-up-for-back-and-quitting), in part.

**Replaced by** [record 13](#13-how-far-does-the-budget-go-up-for-recipe-clean-up) (2027-01-02), in part: the number is 3090 KiB.

## 13. How far does the budget go up for Recipe clean-up?

**Decision:** to 3090 KiB (2027-01-02), under the rule of record 4: a local publish measured 3077.9 KiB, against 3070.7 for `main`, and CI 3077.4 on the branch. The number is Claude's own, taken at night.

**Alternatives**
- **3090 KiB (chosen, Claude's number):** room for CI, which reads up to 8.2 KiB above a local publish.
- Cut something to fit 3075 KiB: cuts are their own work.

**Why:** the growth is the feature's own code. **Undo:** one number, its test and the docs.

**Replaces** [record 12](#12-how-far-does-the-budget-go-up-for-short-texts-with-an-info-button), in part.

**Replaced by** [record 14](#14-how-far-does-the-budget-go-up-for-wide-screens) (2027-01-02), in part: the number is 3105 KiB.

## 14. How far does the budget go up for wide screens?

**Decision:** to 3105 KiB (2027-01-02), under the rule of record 4: a local publish measured 3094.6 KiB. The number is the autopilot's choice under Roel's standing rule.

**Alternatives**
- **3105 KiB (chosen):** room for CI, which reads up to 8.2 KiB above a local publish.
- Keep 3090 KiB: the local publish is 4.6 KiB above it, so CI would fail.
- Cut the feature to fit: cuts are their own work.

**Why:** the growth is the feature's own code. **Undo:** one number, its test and the docs.

**Replaces** [record 13](#13-how-far-does-the-budget-go-up-for-recipe-clean-up), in part.
