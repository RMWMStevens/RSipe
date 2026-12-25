using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RSipe.DAL;
using RSipe.Lib.Offers;
using RSipe.Lib.Week;

namespace RSipe.App.Offers;

/// <summary>
/// The euros off of a recipe on a day gone by, for the amount a Cooked save keeps (docs/features/statistics.md).
/// The sum is the offers page's (<see cref="OffersOrchestrator"/>), over the supermarkets of everyone who ate and
/// the offers that ran on the last shopping day up to the cooked day, those the snapshot keeps for earlier days
/// included. The 24-hour rule of the offers page is about prices shown as current and does not count here.
/// </summary>
public sealed class OfferSavings(RSipeDbContext database, OfferSnapshot snapshot, IOptions<OffersOptions> options)
{
    /// <summary>
    /// Returns the euros off in cents for <paramref name="recipeId"/> cooked on <paramref name="day"/> by
    /// <paramref name="saver"/> and <paramref name="people"/>. 0 while the feature is off, with no supermarket picked
    /// or with no offer.
    /// </summary>
    public async Task<int> CentsAsync(int recipeId, int saver, int[] people, DateOnly day, CancellationToken cancellationToken)
    {
        if (!options.Value.Enabled)
        {
            return 0;
        }

        int[] ids = [saver, .. people];
        var users = await database.Users.AsNoTracking()
            .Where(user => ids.Contains(user.Id))
            .Select(user => new { user.Id, user.StoreChains, user.ShoppingDays })
            .ToListAsync(cancellationToken);
        var picked = users.Aggregate(StoreChains.None, (all, user) => all | user.StoreChains);
        if (picked == StoreChains.None)
        {
            return 0;
        }

        // The shopping days of the saver's default group, while they are an accepted member of it, else their own.
        var groupDays = await database.Groups.AsNoTracking()
            .Where(group => database.Users.Any(user => user.Id == saver && user.DefaultGroupId == group.Id)
                && database.GroupMembers.Any(member => member.GroupId == group.Id && member.UserId == saver && member.AcceptedAt != null))
            .Select(group => (ShoppingDays?)group.ShoppingDays)
            .FirstOrDefaultAsync(cancellationToken);
        var buyingDay = WeekFresh.BuyingDay(day, groupDays ?? users.Single(user => user.Id == saver).ShoppingDays);

        var offers = snapshot.Chains
            .Where(chain => StoreChainList.OfKey(chain.Key) is { } info && picked.HasFlag(info.Flag))
            .SelectMany(chain => chain.Offers.Concat(chain.Past ?? []));
        var choices = await OffersOrchestrator.ChoicesAsync(database, [recipeId], offers, buyingDay, cancellationToken);
        return choices.TryGetValue(recipeId, out var chosen)
            ? (int)Math.Round(chosen.Sum(entry => entry.Choice.Saving) * 100, MidpointRounding.AwayFromZero)
            : 0;
    }
}
