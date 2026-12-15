using RSipe.Lib.Recipes;
using RSipe.Lib.Week;

namespace RSipe.Lib.Tests.Week;

/// <summary>Synthetic meals and recipes for the week plan tests.</summary>
internal static class WeekKit
{
    // Monday 14 December 2026.
    public static readonly DateOnly Monday = new(2026, 12, 14);

    public static WeekMeal Meal(int id, int recipeId, DateOnly day, int days = 1, int people = 4, decimal servings = 4, params int[] frozen) =>
        new(id, 1, recipeId, day, days, people, servings, frozen);

    public static WeekRecipe Recipe(int id, string name, YieldUnit unit = YieldUnit.People, bool available = true, params (int Id, string Name)[] ingredients) =>
        new(id, name, available, unit, ingredients.ToDictionary(line => line.Id, line => line.Name));

    public static Dictionary<int, WeekRecipe> RecipeSet(params WeekRecipe[] recipes) => recipes.ToDictionary(recipe => recipe.Id);
}
