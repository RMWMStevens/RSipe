using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RSipe.App.Groups;
using RSipe.App.Hosting;
using RSipe.App.Recipes;
using RSipe.DAL;
using RSipe.Lib.Groups;
using RSipe.Lib.Offers;
using RSipe.Lib.Recipes;
using RSipe.Lib.Week;

namespace RSipe.App.Offers;

/// <summary>
/// The offers page and a recipe's offer block. The recipes are the start screen's (own, pinned, added and the
/// groupmates' published ones), without drafts and without recipes that break the caller's food rules as written.
/// Per ingredient the offer that costs least for the packs the recipe needs counts, over the member's chains; the
/// euros off are the packs times the difference between the normal price and the offer price. An offer counts only
/// while its dates include today (Amsterdam) and its chain was fetched less than 24 hours ago.
/// </summary>
public sealed class OffersOrchestrator(
    RSipeDbContext database,
    OfferSnapshot snapshot,
    LogoFiles logos,
    RecipeOrchestrator recipes,
    TimeProvider clock,
    ILogger<OffersOrchestrator> logger)
{
    /// <summary>The page: the pick, every chain, and the recipes with a main ingredient on offer, most euros off first.
    /// Null for a pick the caller may not make (the member left the group): the endpoint answers 404, as the recipe list does.</summary>
    public async Task<OffersPageResponse?> PageAsync(int me, EatingPick? pick, CancellationToken cancellationToken)
    {
        var picked = await PickedAsync(me, cancellationToken);
        var chains = StoreChainList.All.Select(chain => new OfferChainInfo(chain.Key, chain.Name, logos.IsAvailable(chain.Key), chain.Flag)).ToArray();
        if (picked == StoreChains.None)
        {
            return new OffersPageResponse(picked, chains, [], [], Fresh(picked));
        }

        var list = await recipes.ListAsync(me, RecipeQuery.Home, pick, cancellationToken);
        if (list is null)
        {
            return null;
        }

        var candidates = list.Where(recipe => !recipe.IsDraft && !recipe.BreaksRules).ToArray();
        var sums = await SumsAsync(candidates.Select(recipe => recipe.Id).ToArray(), picked, cancellationToken);
        var cards = candidates
            .Where(recipe => sums.ContainsKey(recipe.Id))
            .OrderByDescending(recipe => sums[recipe.Id].EurosOff)
            .ThenByDescending(recipe => recipe.ListedAt)
            .ToArray();
        return new OffersPageResponse(picked, chains, cards, [.. cards.Select(recipe => sums[recipe.Id])], Fresh(picked));
    }

    /// <summary>The offer block of one recipe, in the order of its ingredient lines. Null when the recipe is not visible to the caller.</summary>
    public async Task<RecipeOffersResponse?> RecipeOffersAsync(int me, int recipeId, CancellationToken cancellationToken)
    {
        if (!await RecipeVisibility.Visible(database.Recipes, me).AnyAsync(row => row.Id == recipeId, cancellationToken))
        {
            return null;
        }

        var picked = await PickedAsync(me, cancellationToken);
        var choices = await ChoicesAsync([recipeId], picked, cancellationToken);
        var lines = new List<RecipeOfferLine>();
        if (choices.TryGetValue(recipeId, out var perIngredient))
        {
            foreach (var (ingredientId, choice, _) in perIngredient.OrderBy(entry => entry.Position))
            {
                var chain = StoreChainList.OfKey(choice.Deal.ChainKey);
                lines.Add(new RecipeOfferLine(
                    ingredientId,
                    chain?.Name ?? choice.Deal.ChainKey,
                    choice.Deal.ProductName,
                    choice.Deal.Price,
                    choice.Deal.NormalPrice,
                    choice.Deal.LoyaltyProgram,
                    choice.Deal.MultiBuyQuantity,
                    choice.Deal.MultiBuyPrice,
                    choice.Deal.ValidUntil));
            }
        }

        return new RecipeOffersResponse([.. lines], Fresh(picked));
    }

    public async Task<StorePick> ReadPickAsync(int me, CancellationToken cancellationToken) =>
        new(await PickedAsync(me, cancellationToken));

    /// <summary>
    /// The week plan's offer line: the first day one of the plan's offers ends, and whether the data is fresh.
    /// The meals are those of the plan that cover a day from today (Amsterdam) to 6 days on. Null for a group the
    /// caller is not in: the endpoint answers 404, as the week plan's own calls do.
    /// </summary>
    public async Task<WeekOfferLineResponse?> WeekLineAsync(int me, int? groupId, CancellationToken cancellationToken)
    {
        if (groupId is { } group && !await GroupOrchestrator.IsMemberAsync(database, group, me, cancellationToken))
        {
            return null;
        }

        var picked = await PickedAsync(me, cancellationToken);
        if (picked == StoreChains.None)
        {
            return new WeekOfferLineResponse(null, false);
        }

        var today = AmsterdamTime.Today(clock);
        var from = today;
        var to = today.AddDays(WeekRules.DaysMax - 1);
        // A meal that started up to DaysMax - 1 days before today can still cover one of the days.
        var earliest = from.AddDays(1 - WeekRules.DaysMax);
        var meals = await database.PlannedMeals.AsNoTracking()
            .Where(meal => groupId == null ? meal.OwnerId == me : meal.GroupId == groupId)
            .Where(meal => meal.Day >= earliest && meal.Day <= to)
            .Select(meal => new { meal.RecipeId, meal.Day, meal.Days })
            .ToArrayAsync(cancellationToken);
        var recipeIds = meals
            .Where(meal => meal.Day.AddDays(meal.Days - 1) >= from)
            .Select(meal => meal.RecipeId)
            .Distinct()
            .ToArray();
        if (recipeIds.Length == 0)
        {
            return new WeekOfferLineResponse(null, Fresh(picked));
        }

        var choices = await ChoicesAsync(recipeIds, picked, cancellationToken);
        DateOnly? endsOn = null;
        foreach (var perIngredient in choices.Values)
        {
            foreach (var (_, choice, _) in perIngredient)
            {
                if (choice.Deal.ValidUntil is { } until && (endsOn is null || until < endsOn))
                {
                    endsOn = until;
                }
            }
        }

        return new WeekOfferLineResponse(endsOn, Fresh(picked));
    }

    /// <summary>Saves the pick; false when it holds a bit that is not a chain.</summary>
    public async Task<bool> SetPickAsync(int me, StoreChains picked, CancellationToken cancellationToken)
    {
        if (!StoreChainList.IsKnown(picked))
        {
            return false;
        }

        await database.Users.Where(user => user.Id == me)
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.StoreChains, picked), cancellationToken);
        logger.LogInformation("Store pick of user {UserId} set", me);
        return true;
    }

    private async Task<StoreChains> PickedAsync(int me, CancellationToken cancellationToken) =>
        await database.Users.Where(user => user.Id == me).Select(user => user.StoreChains).SingleAsync(cancellationToken);

    // True when at least one picked chain has offers younger than 24 hours.
    private bool Fresh(StoreChains picked)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        return snapshot.Chains.Any(chain =>
            StoreChainList.OfKey(chain.Key) is { } info
            && picked.HasFlag(info.Flag)
            && OfferFreshness.IsYoung(chain.FetchedAt, now));
    }

    // The euros off per recipe: per ingredient the offer that costs least for the packs its main lines need.
    private async Task<Dictionary<int, RecipeOfferSum>> SumsAsync(int[] recipeIds, StoreChains picked, CancellationToken cancellationToken)
    {
        var choices = await ChoicesAsync(recipeIds, picked, cancellationToken);
        var sums = new Dictionary<int, RecipeOfferSum>();
        foreach (var (recipeId, perIngredient) in choices)
        {
            var count = perIngredient.Count;
            var eurosOff = perIngredient.Sum(entry => entry.Choice.Saving);
            sums[recipeId] = new RecipeOfferSum(recipeId, count, eurosOff);
        }

        return sums;
    }

    // Per recipe, per ingredient: the chosen offer and the position of the ingredient's first line.
    private async Task<Dictionary<int, List<(int IngredientId, OfferPricing.OfferChoice Choice, int Position)>>> ChoicesAsync(
        int[] recipeIds,
        StoreChains picked,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<int, List<(int, OfferPricing.OfferChoice, int)>>();
        if (recipeIds.Length == 0 || picked == StoreChains.None)
        {
            return result;
        }

        var today = AmsterdamTime.Today(clock);
        var now = clock.GetUtcNow().UtcDateTime;
        var deals = snapshot.Chains
            .Where(chain => StoreChainList.OfKey(chain.Key) is { } info && picked.HasFlag(info.Flag) && OfferFreshness.IsYoung(chain.FetchedAt, now))
            .SelectMany(chain => chain.Offers)
            .Where(offer => OfferFreshness.RunsOn(offer.Deal.ValidFrom, offer.Deal.ValidUntil, today))
            .GroupBy(offer => offer.IngredientId)
            .ToDictionary(group => group.Key, group => group.Select(offer => offer.Deal).ToList());
        if (deals.Count == 0)
        {
            return result;
        }

        var dealIds = deals.Keys.ToArray();
        var lines = await database.Recipes.AsNoTracking()
            .Where(recipe => recipeIds.Contains(recipe.Id))
            .SelectMany(recipe => recipe.Ingredients)
            .Where(line => dealIds.Contains(line.IngredientId))
            .OrderBy(line => line.Position)
            .Select(line => new
            {
                line.RecipeId,
                line.IngredientId,
                line.Amount,
                line.Unit,
                line.Position,
                Ingredient = new OfferIngredient(
                    line.Ingredient.Id,
                    line.Ingredient.NameNl,
                    line.Ingredient.PluralNl,
                    line.Ingredient.ShortNames,
                    line.Ingredient.Section,
                    line.Ingredient.IsStaple == true,
                    line.Ingredient.GramsPerPiece),
            })
            .ToListAsync(cancellationToken);

        foreach (var group in lines.GroupBy(line => line.RecipeId))
        {
            var perIngredient = new List<(int, OfferPricing.OfferChoice, int)>();
            foreach (var ingredientGroup in group.GroupBy(line => line.IngredientId))
            {
                // The query keeps only lines whose ingredient is in deals, so the lookup cannot fail.
                var ingredientDeals = deals[ingredientGroup.Key];
                var ingredient = ingredientGroup.First().Ingredient;
                var amounts = ingredientGroup
                    .Where(line => MainIngredient.IsMain(ingredient, line.Amount, line.Unit))
                    .Select(line => (line.Amount ?? 0, line.Unit))
                    .ToList();
                if (amounts.Count == 0)
                {
                    continue;
                }

                var choice = OfferPricing.BestOffer(amounts, ingredient.GramsPerPiece, ingredientDeals);
                if (choice is not null)
                {
                    perIngredient.Add((ingredientGroup.Key, choice, ingredientGroup.Min(line => line.Position)));
                }
            }

            if (perIngredient.Count > 0)
            {
                result[group.Key] = perIngredient;
            }
        }

        return result;
    }
}
