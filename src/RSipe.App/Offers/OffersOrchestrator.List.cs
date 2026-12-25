using Microsoft.EntityFrameworkCore;
using RSipe.App.Hosting;
using RSipe.Lib.Offers;

namespace RSipe.App.Offers;

// The offers of the lines of a shopping list.
public sealed partial class OffersOrchestrator
{
    /// <summary>
    /// The offer of each line that has one: of a main ingredient (<see cref="MainIngredient.IsMain"/> on the line's total),
    /// the offer that costs least for the total, among those that run today and still on the line's day (at least today).
    /// An offer without a last day counts only for today.
    /// </summary>
    public async Task<RecipeOffersResponse> ListOffersAsync(int me, OffersListRequest request, CancellationToken cancellationToken)
    {
        var picked = await PickedAsync(me, cancellationToken);
        var today = AmsterdamTime.Today(clock);
        var now = clock.GetUtcNow().UtcDateTime;
        var deals = snapshot.Chains
            .Where(chain => StoreChainList.OfKey(chain.Key) is { } info && picked.HasFlag(info.Flag) && OfferFreshness.IsYoung(chain.FetchedAt, now))
            .SelectMany(chain => chain.Offers)
            .Where(offer => OfferFreshness.RunsOn(offer.Deal.ValidFrom, offer.Deal.ValidUntil, today))
            .GroupBy(offer => offer.IngredientId)
            .ToDictionary(group => group.Key, group => group.Select(offer => offer.Deal).ToList());

        var ids = request.Lines.Select(line => line.IngredientId).Where(deals.ContainsKey).ToArray();
        var ingredients = await database.Ingredients.AsNoTracking()
            .Where(ingredient => ids.Contains(ingredient.Id))
            .Select(ingredient => new OfferIngredient(
                ingredient.Id,
                ingredient.NameNl,
                ingredient.PluralNl,
                ingredient.ShortNames,
                ingredient.Section,
                ingredient.IsStaple == true,
                ingredient.GramsPerPiece))
            .ToDictionaryAsync(ingredient => ingredient.Id, cancellationToken);

        var lines = new List<RecipeOfferLine>();
        foreach (var line in request.Lines)
        {
            if (!ingredients.TryGetValue(line.IngredientId, out var ingredient))
            {
                continue;
            }

            var amounts = line.Amounts
                .Where(amount => MainIngredient.IsMain(ingredient, amount.Value, amount.Unit))
                .Select(amount => (amount.Value, amount.Unit))
                .ToList();
            var day = line.Day is { } asked && asked > today ? asked : today;
            var running = deals[line.IngredientId]
                .Where(deal => deal.ValidUntil is { } last ? last >= day : day == today)
                .ToList();
            if (amounts.Count == 0 || OfferPricing.BestOffer(amounts, ingredient.GramsPerPiece, running) is not { } choice)
            {
                continue;
            }

            var deal = choice.Deal;
            lines.Add(new RecipeOfferLine(
                line.IngredientId,
                StoreChainList.OfKey(deal.ChainKey)?.Name ?? deal.ChainKey,
                deal.ProductName,
                deal.Price,
                deal.NormalPrice,
                deal.LoyaltyProgram,
                deal.MultiBuyQuantity,
                deal.MultiBuyPrice,
                deal.ValidUntil));
        }

        return new RecipeOffersResponse([.. lines], Fresh(picked));
    }
}
