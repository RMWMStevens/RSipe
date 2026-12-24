# Supermarket offers

Source: the features "Supermarket offers in RSipe" and "Fetch offers at startup when none are saved" (the notes' decision lines), 2026-12-23 and 2026-12-24. Only Roel's decisions are here.

## 1. What does the page rank on?

**Decision:** most euros off, for the packs the recipe needs, no percentages (Roel, 2026-12-23, from a note line).

**Alternatives**
- **Most euros off for the packs the recipe needs (chosen):** compares recipes, not bills.
- Most ingredients on offer: €0.10 off a lemon counts as much as €5 off salmon.
- A real total through the paid plan (about €49 a month, never Lidl): the free source has offers only.

**Why:** the free source has offers only, so a real total is not reachable. **Undo:** cheap, the ranking in one method.

## 2. Where do the offers show?

**Decision:** on a page of its own, details only when the recipe is opened, and only the button on the start screen (Roel, 2026-12-23, from a note line).

**Alternatives**
- **A page of its own, details on the recipe (chosen):** keeps the app clean.
- A sort order on the start screen: "really distracting".

**Why:** Roel: the start screen must stay clean. **Undo:** cheap, the app only.

## 3. What is it called?

**Decision:** the page "On offer this week", the button "Offers", in Dutch "Acties" (Roel, 2026-12-23, from a note line).

**Alternatives**
- **"On offer this week" / "Offers" / "Acties" (chosen).**
- "Good value this week": trade-off not recorded.
- "Cheapest this week": not always true.
- "Aanbiedingen": trade-off not recorded.

**Why:** Roel's words. **Undo:** cheap, resource texts only.

## 4. One store or all?

**Decision:** all the stores the member marked, added up (Roel, 2026-12-23, from a note line).

**Alternatives**
- **All the marked stores, added up (chosen):** the amount can need more than one trip.
- The best single store per recipe: one trip gets the amount shown.

**Why:** Roel's choice. **Undo:** cheap, the sum in one method.

## 5. Which stores?

**Decision:** every chain with usable data, SPAR included, largest first (Roel, 2026-12-23, from a note line; replaces his 10:45 answer of Albert Heijn, Aldi, Dirk, Jumbo, Lidl, PLUS).

**Alternatives**
- **Every chain with usable data, largest first (chosen):** 16 tiles to pick from.
- Only Albert Heijn, Jumbo and Lidl: fewer tiles, other shoppers left out.
- Alphabetical order: trade-off not recorded.

**Why:** Roel: "If we have the data, we can use it." **Undo:** cheap, the chain list in one file.

## 6. What does a member without a pick see?

**Decision:** the stores to pick from first (Roel, 2026-12-23, from a note line).

**Alternatives**
- **The stores to pick from first (chosen):** one step before any offer shows.
- Offers of the three biggest with a banner to pick your own: something shows at once.

**Why:** Roel's choice. **Undo:** cheap, the page's first branch.

## 7. Logos or names in the top row, and where do the files come from?

**Decision:** logos; the server fetches them from Wikimedia Commons (Roel, 2026-12-23, from a note line).

**Alternatives**
- **Logos from Wikimedia Commons (chosen):** no logo in the repo, no step by hand.
- The files in the public repo: simplest, but hands out copies to everyone.
- Names only: lowest risk.

**Why:** no logo in the repo, no step by hand. **Undo:** cheap, one line per chain; a store that objects keeps its name.

## 8. What does the button under the stores say?

**Decision:** "Find" (Roel, 2026-12-23, from a note line).

**Alternatives**
- **"Find" (chosen):** trade-off not recorded.
- "Search": trade-off not recorded.
- "Show recipes": he looks for discounts, not recipes.

**Why:** Roel's word. **Undo:** cheap, resource texts only.

## 9. Deals for more than one?

**Decision:** they count at the price per piece, and the deal is shown (Roel, 2026-12-23, from a note line).

**Alternatives**
- **Count at the price per piece, show the deal (chosen):** too high when the recipe needs fewer than the deal.
- Only when the recipe needs that many: most AH and Jumbo offers drop out.

**Why:** Roel's choice. **Undo:** cheap, the pricing in one method.

## 10. Which recipes?

**Decision:** those on the start screen, without drafts and recipes that break your food rules (Roel, 2026-12-23, from a note line).

**Alternatives**
- **The start screen's recipes, no drafts, no rule-breakers (chosen):** only recipes you already see.
- Other members' recipes under them: more to choose from, a longer page.

**Why:** Roel's choice. **Undo:** cheap, the candidate list in one method.

## 11. Which ingredients count?

**Decision:** main ingredients only, nothing like spices (Roel, 2026-12-23, from a note line).

**Alternatives**
- No other options were weighed: Roel's wish.

**Why:** Roel's wish. **Undo:** cheap, the main-ingredient rule in one method.

## 12. Which day, and what does the week plan say?

**Decision:** today's offers with their end date; the week plan says which day is best to shop, or that the offers may change before it (Roel, 2026-12-23, from a note line; also touches [the week plan](20261215-week-plan.md)).

**Alternatives**
- **Today's offers with their end date (chosen):** an offer can end before you shop.
- The prices of your next shopping day: often a nearly empty page.

**Why:** Roel's choice. **Undo:** cheap, the week plan's line is its own PR.

## 13. When does the server fetch the offers?

**Decision:** around 06:00 and 18:00, and at a start for what is missing: stores without fresh offers and missing logos (Roel, 2026-12-24, from a note line and the autopilot question).

**Alternatives**
- **Finish the rest at a start (chosen):** a second deploy or a crash halfway still ends with all stores, but a store that keeps failing is asked again at each restart.
- Fetch at a start only when no store is fresh: fewest calls, but after half a fetch the other stores and logos wait until 06:00 or 18:00.
- Only 06:00 and 18:00, as before: a first deploy shows no offers until then.

**Why:** offers must be there right after a deploy, for testing, and a restart with everything there must not call the source again. **Undo:** cheap, one setting.

## 14. Where does the fetch at startup run?

**Decision:** only on the server (Roel, 2026-12-24, from the autopilot question).

**Alternatives**
- **Only on the server (chosen):** local runs, tools and CI keep 06:00 and 18:00; a setting turns it on for a local run.
- Local runs too: offers on the PC within minutes, but each new worktree asks for everything (about 95 requests) and two runs at once go over the source's 30 a minute.

**Why:** the wish is about a deploy. **Undo:** cheap, one setting.
