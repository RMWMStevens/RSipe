using Microsoft.EntityFrameworkCore.Migrations;

namespace RSipe.DAL.Seed;

/// <summary>
/// Raises <c>Recipes.ContentStamp</c> from a migration that changes what a recipe shows of its ingredients, so offline copies
/// load it again (docs/features/offline-recipes.md). The admin's page does the same for its own changes.
/// </summary>
public static class RecipeStamps
{
    /// <summary>
    /// Raises the stamp of each recipe that uses an ingredient the SQL condition <paramref name="ingredients"/> matches (a
    /// condition on the table <c>Ingredients</c>), in its lines, a variation's change or a contributed variation's change.
    /// Each recipe goes up by one. Call it before the change: the condition may look at the values that are about to change.
    /// </summary>
    public static void Raise(MigrationBuilder migrationBuilder, string ingredients)
    {
        var ids = $"SELECT \"Id\" FROM \"Ingredients\" WHERE {ingredients}";
        migrationBuilder.Sql(
            "UPDATE \"Recipes\" SET \"ContentStamp\" = \"ContentStamp\" + 1 WHERE \"Id\" IN ("
            + $"SELECT \"RecipeId\" FROM \"RecipeIngredients\" WHERE \"IngredientId\" IN ({ids}) "
            + "UNION SELECT v.\"RecipeId\" FROM \"VariationChanges\" c JOIN \"Variations\" v ON v.\"Id\" = c.\"VariationId\" "
            + $"WHERE c.\"IngredientId\" IN ({ids}) "
            + "UNION SELECT k.\"RecipeId\" FROM \"ContributedVariationChanges\" c JOIN \"ContributedVariations\" k ON k.\"Id\" = c.\"ContributionId\" "
            + $"WHERE c.\"IngredientId\" IN ({ids}) OR c.\"WasIngredientId\" IN ({ids}));");
    }
}
