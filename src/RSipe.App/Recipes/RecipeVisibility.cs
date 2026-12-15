using Microsoft.EntityFrameworkCore;
using RSipe.DAL.Entities;

namespace RSipe.App.Recipes;

/// <summary>
/// Which recipes a member may see: a published recipe is seen by every member, a draft only by its
/// author. Also the query that loads a recipe with what its details need.
/// </summary>
internal static class RecipeVisibility
{
    /// <summary>The recipes of <paramref name="recipes"/> that <paramref name="me"/> may see: published ones and their own drafts.</summary>
    internal static IQueryable<Recipe> Visible(IQueryable<Recipe> recipes, int me) =>
        recipes.Where(r => r.PublishedAt != null || r.AuthorId == me);

    /// <summary>
    /// Loads what <see cref="RecipeMapping.ToDetails"/> reads, except the variations: the author, the lines with their
    /// ingredients, the steps and the photos. The shared page uses it as it is, so it shows the recipe as written;
    /// <see cref="RecipeOrchestrator.LoadAsync"/> adds the variations.
    /// </summary>
    internal static IQueryable<Recipe> WithDetails(IQueryable<Recipe> recipes) => recipes
        .Include(r => r.Author)
        .Include(r => r.Ingredients).ThenInclude(line => line.Ingredient)
        .Include(r => r.Steps)
        .Include(r => r.Photos)
        .AsSplitQuery();

    internal static bool CanSee(Recipe recipe, int me) => recipe.PublishedAt is not null || recipe.AuthorId == me;
}
