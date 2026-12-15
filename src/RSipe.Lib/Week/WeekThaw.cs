using RSipe.Lib.Recipes;

namespace RSipe.Lib.Week;

/// <summary>What the cook moves from the freezer to the fridge.</summary>
public enum ThawKind
{
    /// <summary>Frozen portions of a meal that is eaten on the day.</summary>
    Portions,

    /// <summary>An ingredient of a meal that is cooked on the day, ticked "from the freezer".</summary>
    Ingredient,
}

/// <summary>
/// One thing to move. <see cref="Portions"/> is the number of portions of a recipe counted in people, and 0 for
/// <see cref="ThawKind.Ingredient"/> and for a recipe in pieces or tins.
/// </summary>
public sealed record ThawItem(ThawKind Kind, int RecipeId, string RecipeName, string? IngredientName, int Portions);

/// <summary>The "For tomorrow" list: the one builder for the week page, and for the reminder.</summary>
public static class WeekThaw
{
    /// <summary>
    /// Returns what the cook moves from the freezer to the fridge the evening before <paramref name="day"/>: the frozen
    /// portions of meals eaten that day, then the frozen ingredients of meals cooked that day, each by recipe name.
    /// A meal whose recipe is missing from <paramref name="recipes"/> or not available is left out.
    /// </summary>
    public static IReadOnlyList<ThawItem> ForDay(IEnumerable<WeekMeal> meals, IReadOnlyDictionary<int, WeekRecipe> recipes, DateOnly day)
    {
        var usable = meals
            .Where(meal => recipes.TryGetValue(meal.RecipeId, out var recipe) && recipe.IsAvailable)
            .Select(meal => (Meal: meal, Recipe: recipes[meal.RecipeId]))
            .ToList();
        var comparer = StringComparer.OrdinalIgnoreCase;

        var portions = usable
            .Where(pair => WeekFreeze.IsFromFreezer(pair.Meal, day))
            .OrderBy(pair => pair.Recipe.Name, comparer).ThenBy(pair => pair.Meal.Id)
            .Select(pair => new ThawItem(
                ThawKind.Portions, pair.Recipe.Id, pair.Recipe.Name, null, pair.Recipe.YieldUnit == YieldUnit.People ? pair.Meal.People : 0));
        var ingredients = usable
            .Where(pair => pair.Meal.Day == day)
            .SelectMany(pair => pair.Meal.FrozenIngredientIds
                .Where(pair.Recipe.Ingredients.ContainsKey)
                .Select(id => new ThawItem(ThawKind.Ingredient, pair.Recipe.Id, pair.Recipe.Name, pair.Recipe.Ingredients[id], 0)))
            .OrderBy(item => item.RecipeName, comparer).ThenBy(item => item.IngredientName, comparer);
        return [.. portions, .. ingredients];
    }
}
