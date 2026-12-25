using RSipe.Lib.Food;

namespace RSipe.Lib.Shopping;

/// <summary>
/// The guests of one recipe on the shopping list. The list keeps them beside the recipe on this device, without a name,
/// and reads each meal's rules from the server.
/// </summary>
/// <param name="Rules">
/// The guest filters of the recipe page the recipe came from; <see langword="null"/> for none. Never a meal's rules.
/// </param>
/// <param name="Meals">The week plan meals the recipe is on the list for: their guest rules count.</param>
public sealed record ShoppingGuests(GuestRules? Rules, int[] Meals)
{
    /// <summary>
    /// Returns <paramref name="mine"/> made as strict as <see cref="Rules"/> and the rules of every meal named. A meal
    /// that <paramref name="mealRules"/> lacks adds none.
    /// </summary>
    public FoodRules Stricter(FoodRules mine, IReadOnlyDictionary<int, GuestRules> mealRules) =>
        Meals.Aggregate(Rules ?? GuestRules.None, (sum, meal) => mealRules.TryGetValue(meal, out var rules) ? sum.With(rules) : sum)
            .Stricter(mine);
}
