# Supermarket offers

Source: the features "Supermarket offers in RSipe", "Fetch offers at startup when none are saved" and "Store names for offers on the shopping list" (records 15 to 20), 2026-12-23 and 2026-12-24. Only Roel's decisions are here.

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

**Replaced by** [record 17](#17-what-does-a-tap-on-a-shopping-list-line-show-about-the-offer) (2026-12-24, in part): an opened shopping list line shows details too.

## 3. What is it called?

**Decision:** the page "On offer this week", the button "Offers", in Dutch "Acties" (Roel, 2026-12-23, from a note line).

**Alternatives**
- **"On offer this week" / "Offers" / "Acties" (chosen).**
- "Good value this week": trade-off not recorded.
- "Cheapest this week": not always true.
- "Aanbiedingen": trade-off not recorded.

**Why:** Roel's words. **Undo:** cheap, resource texts only.

**Replaced by** [record 21](#21-what-does-the-wide-home-offers-button-say-in-dutch) (2027-01-02, in part): the wide Home button uses "Aanbiedingen".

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

## 15. Does the shopping list name a store for an offer?

**Decision:** yes: the marked store with the cheapest offer, after a dot at the end of the line, "500 g chicken breast · Lidl" (Roel, 2026-12-24, from a note line).

**Alternatives**
- **The store's name on the line (chosen):** short, no date or price.
- With "until Sun 27 Dec": the line gets long.
- "Lidl, not Jumbo": Roel finds the "not" unnecessary.
- No names, as the offers design had it: nothing to see while shopping.

**Why:** Roel and his partner go to more than one store anyway. **Undo:** cheap.

## 16. What happens when the offer ends before you shop?

**Decision:** the name drops off by itself when the shopping day is after the offer's last day (Roel, 2026-12-24, from a note line).

**Alternatives**
- **The name drops off (chosen):** nothing to read, but each recipe on the list keeps a shopping day on the device.
- Show the last day on the line: the cook works it out.

**Why:** Roel does not need the date. **Undo:** cheap; the kept days stay on devices.

## 17. What does a tap on a shopping list line show about the offer?

**Decision:** the product, the price and the deal (Roel, 2026-12-24, from the autopilot question).

**Alternatives**
- **Product, price and deal (chosen, recommended):** which product to take, whether it needs a card, whether the match is right.
- The product without the price: no price on the list.
- Nothing, as before: a wrong match cannot be seen.

**Why:** it shows what to pick up. **Undo:** cheap.

**Replaces** [record 2](#2-where-do-the-offers-show), in part.

## 18. Which shopping list lines get a name?

**Decision:** main ingredients only, as on the offers page, counted on the line's total (Roel, 2026-12-24, from the autopilot question).

**Alternatives**
- **Main ingredients, on the total (chosen, recommended):** as record 11.
- Every line with an offer: often for a few cents, and more wrong matches.

**Why:** a name should be worth a second store. **Undo:** cheap.

## 19. Does the week plan's "offers end before you shop" line stay?

**Decision:** yes (Roel, 2026-12-24, from the autopilot question).

**Alternatives**
- **Keep it (chosen, recommended):** says that shopping earlier gets the offers, and why the list then has no names.
- Remove it: one line less on the week page.

**Why:** the list alone does not say why a name is gone. **Undo:** cheap.

## 20. Does the shared shopping text name PrijsProfeet?

**Decision:** no link and no credit in the copied or shared text (Roel, 2026-12-24, from a note line).

**Alternatives**
- **No credit in the text (chosen):** the text is for the user, who saw the credit in the app.
- The credit link under the list: PrijsProfeet's terms ask for it where their data shows. Roel was told.

**Why:** the text is for the user only. **Undo:** cheap, one line of text.

## 21. What does the wide Home Offers button say in Dutch?

**Decision:** "Aanbiedingen" on wide Home, while the phone keeps "Acties" (Roel, 2027-01-02, from the approved wide-layout mockup).

**Alternatives**
- **"Aanbiedingen" on wide Home and "Acties" on the phone (chosen):** matches the approved wide design and leaves the phone unchanged.
- "Acties" at both sizes: keeps one word, but differs from the wide mockup.
- "Aanbiedingen" at both sizes: keeps one word, but changes the phone.

**Why:** the approved wide mockup uses "Aanbiedingen"; the phone layout stays as it was. **Undo:** easy, resource texts only.

**Replaces** [record 3](#3-what-is-it-called), in part.
