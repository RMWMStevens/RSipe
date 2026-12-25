using RSipe.Lib.Recipes;
using RSipe.Lib.Shopping;

namespace RSipe.Lib.Week;

/// <summary>What <see cref="WeekShopping.AddTo"/> did, by recipe. <see cref="NotAdded"/> holds the names of the recipes the full list had no room for.</summary>
public sealed record WeekShoppingResult(int Added, int Changed, int Same, IReadOnlyList<string> NotAdded);

/// <summary>"Add to shopping list" of the week page.</summary>
public static class WeekShopping
{
    /// <summary>
    /// Puts each recipe cooked from <paramref name="from"/> to <paramref name="to"/> onto the shopping list at its
    /// servings, through <paramref name="set"/> (<see cref="ShoppingList.Set(int, decimal, DateOnly?)"/>): a recipe cooked twice gets the sum. One that is on the list already takes these servings and keeps its variation
    /// and swaps state; a new one reads "as the recipe opens". Recipes go on in the order they are
    /// cooked. A meal whose recipe is missing from <paramref name="recipes"/> or not available is left out.
    /// With <paramref name="shopping"/> days, a recipe keeps the last one on or before its cooking day, of the first time
    /// it is cooked; a day before <paramref name="today"/> is not kept.
    /// For each recipe on the list, <paramref name="guests"/> gets the ids of its meals with guest rules, also when none.
    /// </summary>
    public static WeekShoppingResult AddTo(
        Func<int, decimal, DateOnly?, ShoppingSet> set,
        IEnumerable<WeekMeal> meals,
        IReadOnlyDictionary<int, WeekRecipe> recipes,
        DateOnly from,
        DateOnly to,
        ShoppingDays shopping,
        DateOnly today,
        Action<int, int[]>? guests = null)
    {
        var added = 0;
        var changed = 0;
        var same = 0;
        var notAdded = new List<string>();
        var cooked = meals
            .Where(meal => meal.Day >= from && meal.Day <= to && recipes.TryGetValue(meal.RecipeId, out var recipe) && recipe.IsAvailable)
            .OrderBy(meal => meal.Day).ThenBy(meal => meal.Id)
            .GroupBy(meal => meal.RecipeId);
        foreach (var recipeMeals in cooked)
        {
            var servings = Math.Min(recipeMeals.Sum(meal => meal.Servings), RecipeRules.YieldMax);
            // The meals are in cooking order, so the first one gives the earliest day.
            var day = ShopDay(shopping, recipeMeals.First().Day);
            var result = set(recipeMeals.Key, servings, day >= today ? day : null);
            if (result != ShoppingSet.Full)
            {
                guests?.Invoke(recipeMeals.Key, [.. recipeMeals.Where(meal => meal.Guests is not null).Select(meal => meal.Id)]);
            }

            switch (result)
            {
                case ShoppingSet.Added:
                    added++;
                    break;
                case ShoppingSet.Changed:
                    changed++;
                    break;
                case ShoppingSet.Same:
                    same++;
                    break;
                default:
                    notAdded.Add(recipes[recipeMeals.Key].Name);
                    break;
            }
        }

        return new WeekShoppingResult(added, changed, same, notAdded);
    }

    // The last shopping day on or before the day, or null without shopping days.
    private static DateOnly? ShopDay(ShoppingDays shopping, DateOnly day)
    {
        if ((shopping & WeekTrips.All) == 0)
        {
            return null;
        }

        while (!WeekTrips.IsShoppingDay(shopping, day))
        {
            day = day.AddDays(-1);
        }

        return day;
    }
}
