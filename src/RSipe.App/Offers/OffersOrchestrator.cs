using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RSipe.App.Recipes;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Groups;
using RSipe.Lib.Offers;
using RSipe.Lib.Recipes;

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
    private readonly TimeZoneInfo _amsterdam = TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");

    /// <summary>The page: the pick, every chain, and the recipes with a main ingredient on offer, most euros off first.</summary>
    public async Task<OffersPageResponse> PageAsync(int me, EatingPick? pick, CancellationToken cancellationToken)
    {
        var picked = await PickedAsync(me, cancellationToken);
        var chains = StoreChainList.All.Select(chain => new OfferChainInfo(chain.Key, chain.Name, logos.IsAvailable(chain.Key), chain.Flag)).ToArray();
        if (picked == StoreChains.None)
        {
            return new OffersPageResponse(picked, chains, [], [], Fresh(picked));
        }

        var list = await recipes.ListAsync(me, RecipeQuery.Home, pick, cancellationToken) ?? [];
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
        var recipe = await RecipeVisibility.Visible(database.Recipes, me)
            .Where(row => row.Id == recipeId)
            .Select(row => new { row.Id, row.Language })
            .FirstOrDefaultAsync(cancellationToken);
        if (recipe is null)
        {
            return null;
        }

        var picked = await PickedAsync(me, cancellationToken);
        var choices = await ChoicesAsync([recipeId], picked, cancellationToken);
        var lines = new List<RecipeOfferLine>();
        if (choices.TryGetValue(recipeId, out var perIngredient))
        {
            foreach (var (ingredientId, choice, ingredient, _) in perIngredient.OrderBy(entry => entry.Position))
            {
                var chain = StoreChainList.OfKey(choice.Deal.ChainKey);
                lines.Add(new RecipeOfferLine(
                    ingredientId,
                    RecipeMapping.NameIn(ingredient, recipe.Language),
                    choice.Deal.ChainKey,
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

    public async Task<StorePickResponse> ReadPickAsync(int me, CancellationToken cancellationToken) =>
        new(await PickedAsync(me, cancellationToken));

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

    // Per recipe, per ingredient: the chosen offer, the ingredient and the position of its first line.
    private async Task<Dictionary<int, List<(int IngredientId, OfferPricing.OfferChoice Choice, Ingredient Ingredient, int Position)>>> ChoicesAsync(
        int[] recipeIds,
        StoreChains picked,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<int, List<(int, OfferPricing.OfferChoice, Ingredient, int)>>();
        if (recipeIds.Length == 0 || picked == StoreChains.None)
        {
            return result;
        }

        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), _amsterdam).DateTime);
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
                Ingredient = line.Ingredient,
            })
            .ToListAsync(cancellationToken);

        foreach (var group in lines.GroupBy(line => line.RecipeId))
        {
            var perIngredient = new List<(int, OfferPricing.OfferChoice, Ingredient, int)>();
            foreach (var ingredientGroup in group.GroupBy(line => line.IngredientId))
            {
                if (!deals.TryGetValue(ingredientGroup.Key, out var ingredientDeals))
                {
                    continue;
                }

                var ingredient = ingredientGroup.First().Ingredient;
                var catalogue = new OfferIngredient(
                    ingredient.Id,
                    ingredient.NameNl,
                    ingredient.PluralNl,
                    ingredient.ShortNames,
                    ingredient.Section,
                    ingredient.IsStaple == true,
                    ingredient.GramsPerPiece);
                // The main lines of the ingredient, summed per unit: the packs are counted over the whole amount.
                var amounts = ingredientGroup
                    .Where(line => MainIngredient.IsMain(catalogue, line.Amount, line.Unit))
                    .GroupBy(line => line.Unit)
                    .Select(unitGroup => (unitGroup.Sum(line => line.Amount ?? 0), unitGroup.Key))
                    .ToList();
                if (amounts.Count == 0)
                {
                    continue;
                }

                var choice = OfferPricing.BestOffer(amounts, ingredient.GramsPerPiece, ingredientDeals);
                if (choice is not null)
                {
                    perIngredient.Add((ingredientGroup.Key, choice, ingredient, ingredientGroup.Min(line => line.Position)));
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
