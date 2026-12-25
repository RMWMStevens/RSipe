using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RSipe.App.Offers;
using RSipe.App.Recipes;
using RSipe.DAL;
using RSipe.Lib.Offers;
using RSipe.Lib.Statistics;

namespace RSipe.App.Statistics;

/// <summary>
/// The numbers of the Statistics page (docs/features/statistics.md), over the members who accepted the caller's
/// default group, the caller included; without one, over the caller. A meal is one recipe on one day, once, however
/// many of them ate it; when its rows hold different amounts, the highest counts. The answer holds sums and recipes
/// only, and a recipe the caller may not see counts in the sums but is not listed.
/// </summary>
public sealed class StatisticsOrchestrator(
    RSipeDbContext database,
    RecipeOrchestrator recipes,
    IOptions<OffersOptions> offers)
{
    /// <summary>The most recipes a list holds.</summary>
    public const int ListMax = 5;

    /// <summary>The statistics up to <paramref name="today"/>, the caller's device's day.</summary>
    public async Task<CookingStatistics> ReadAsync(int me, DateOnly today, CancellationToken cancellationToken)
    {
        // No pick is the default group, which the caller may always ask for, so the people are never null.
        var people = (await CookedAudience.ReadPeopleAsync(database, me, null, cancellationToken))!;
        var ids = people.Select(person => person.Id).ToArray();
        var groupName = ids.Length == 1
            ? null
            : await database.Groups.AsNoTracking()
                .Where(group => database.Users.Any(user => user.Id == me && user.DefaultGroupId == group.Id))
                .Select(group => group.Name)
                .SingleAsync(cancellationToken);
        var picked = await database.Users.AsNoTracking().Where(user => user.Id == me)
            .Select(user => user.StoreChains)
            .SingleAsync(cancellationToken);

        var months = StatisticsPeriods.Months(today);
        var weeks = StatisticsPeriods.Weeks(today);
        // The first month lies inside the 12 months the rows are kept, also before the sweep has run.
        var since = months[0];
        var meals = await database.CookedMeals.AsNoTracking()
            .Where(row => ids.Contains(row.UserId) && row.Day >= since)
            .GroupBy(row => new { row.RecipeId, row.Day })
            .Select(meal => new { meal.Key.RecipeId, meal.Key.Day, Cents = meal.Max(row => row.SavedCents) })
            .ToListAsync(cancellationToken);

        var perMonth = new int[StatisticsPeriods.Count];
        var perWeek = new int[StatisticsPeriods.Count];
        var saved = new int[StatisticsPeriods.Count];
        foreach (var meal in meals)
        {
            if (StatisticsPeriods.MonthOf(months, meal.Day) is var month and >= 0)
            {
                perMonth[month]++;
                saved[month] += meal.Cents;
            }

            if (StatisticsPeriods.WeekOf(weeks, meal.Day) is var week and >= 0)
            {
                perWeek[week]++;
            }
        }

        var cooked = meals.Where(meal => StatisticsPeriods.MonthOf(months, meal.Day) >= 0)
            .GroupBy(meal => meal.RecipeId)
            .ToDictionary(group => group.Key, group => (Times: group.Count(), Last: group.Max(meal => meal.Day)));
        var ratings = await database.RecipeRatings.AsNoTracking()
            .Where(rating => rating.UserId == me)
            .Select(rating => new { rating.RecipeId, rating.WouldMakeAgain, rating.UpdatedAt })
            .ToListAsync(cancellationToken);
        var stars = ratings.ToDictionary(rating => rating.RecipeId, rating => rating.WouldMakeAgain);

        var listed = (await recipes.NamesAndPhotosAsync(me, [.. cooked.Keys.Union(stars.Keys)], cancellationToken))
            .ToDictionary(recipe => recipe.Id);
        StatisticsRecipe Listed(int id)
        {
            var recipe = listed[id];
            return new StatisticsRecipe(id, recipe.Name, recipe.Language, recipe.TranslatedName, recipe.PhotoName,
                cooked.TryGetValue(id, out var found) ? found.Times : 0, stars.GetValueOrDefault(id));
        }

        var mostCooked = cooked.Where(entry => listed.ContainsKey(entry.Key))
            .OrderByDescending(entry => entry.Value.Times)
            .ThenByDescending(entry => entry.Value.Last)
            .ThenByDescending(entry => entry.Key)
            .Take(ListMax)
            .Select(entry => Listed(entry.Key))
            .ToArray();
        var bestRated = ratings.Where(rating => listed.ContainsKey(rating.RecipeId))
            .OrderByDescending(rating => rating.WouldMakeAgain)
            .ThenByDescending(rating => cooked.TryGetValue(rating.RecipeId, out var found) ? found.Times : 0)
            .ThenByDescending(rating => rating.UpdatedAt)
            .Take(ListMax)
            .Select(rating => Listed(rating.RecipeId))
            .ToArray();

        return new CookingStatistics(groupName, ids.Length, people[0].Keeps, picked != StoreChains.None,
            perMonth, perWeek, offers.Value.Enabled ? saved : null, mostCooked, bestRated);
    }
}
