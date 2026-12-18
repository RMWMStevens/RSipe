using Microsoft.EntityFrameworkCore;
using RSipe.DAL;
using RSipe.DAL.Entities;

namespace RSipe.App.Ingredients;

/// <summary>One place a recipe uses an ingredient: a line, a variation's change, or a contributed variation's change (then <see cref="ContributionId"/> is set).</summary>
public readonly record struct IngredientUse(int IngredientId, int RecipeId, int? ContributionId);

/// <summary>Finds where recipes use ingredients: lines, variation changes and the two ingredient columns of contributed changes.</summary>
public static class IngredientUses
{
    /// <summary>
    /// Returns every use of <paramref name="ingredient"/> (any ingredient when <see langword="null"/>) in the recipes
    /// <paramref name="recipes"/> (any recipe when <see langword="null"/>), each once.
    /// </summary>
    public static async Task<List<IngredientUse>> FindAsync(
        RSipeDbContext database, int? ingredient, IReadOnlyCollection<int>? recipes, CancellationToken cancellationToken)
    {
        var anyIngredient = ingredient is null;
        var anyRecipe = recipes is null;
        var recipeIds = recipes?.ToArray() ?? [];
        var id = ingredient ?? 0;

        var lines = await database.Set<RecipeIngredient>().AsNoTracking()
            .Where(line => (anyIngredient || line.IngredientId == id) && (anyRecipe || recipeIds.Contains(line.RecipeId)))
            .Select(line => new { line.IngredientId, line.RecipeId })
            .ToListAsync(cancellationToken);
        var variations = await (
            from change in database.Set<VariationChange>().AsNoTracking()
            join variation in database.Set<Variation>() on change.VariationId equals variation.Id
            where change.IngredientId != null && (anyIngredient || change.IngredientId == id) && (anyRecipe || recipeIds.Contains(variation.RecipeId))
            select new { IngredientId = change.IngredientId!.Value, variation.RecipeId })
            .ToListAsync(cancellationToken);
        var contributed = await (
            from change in database.Set<ContributionChange>().AsNoTracking()
            join contribution in database.Contributions on change.ContributionId equals contribution.Id
            where (anyIngredient || change.IngredientId == id || change.WasIngredientId == id) && (anyRecipe || recipeIds.Contains(contribution.RecipeId))
            select new { change.IngredientId, change.WasIngredientId, contribution.RecipeId, ContributionId = contribution.Id })
            .ToListAsync(cancellationToken);

        var uses = new HashSet<IngredientUse>();
        foreach (var line in lines)
        {
            uses.Add(new(line.IngredientId, line.RecipeId, null));
        }
        foreach (var change in variations)
        {
            uses.Add(new(change.IngredientId, change.RecipeId, null));
        }
        foreach (var change in contributed)
        {
            foreach (var used in new[] { change.IngredientId, change.WasIngredientId }.OfType<int>())
            {
                if (anyIngredient || used == id)
                {
                    uses.Add(new(used, change.RecipeId, change.ContributionId));
                }
            }
        }

        return [.. uses];
    }
}
