using Microsoft.EntityFrameworkCore;
using RSipe.App.AtHome;
using RSipe.Lib.AtHome;
using RSipe.Lib.Groups;
using RSipe.Lib.Recipes;

namespace RSipe.App.Recipes;

// The recipes that use something on the At home list.
public sealed partial class RecipeOrchestrator
{
    /// <summary>
    /// The published recipes that use an ingredient of the caller's At home list (the default group's, or their own
    /// without one), from the start screen's recipes and from other members', each marked for who's eating as in the
    /// recipe list. Those that use the most items come first, then the newest. Which items a recipe uses counts its
    /// lines as written, not a variation's. Returns <see langword="null"/> for a <paramref name="pick"/> the caller may not make.
    /// </summary>
    public async Task<AtHomeRecipes?> AtHomeRecipesAsync(int me, EatingPick? pick, CancellationToken cancellationToken)
    {
        var group = await AtHomeOrchestrator.DefaultListAsync(database, me, cancellationToken);
        var ids = await database.AtHomeItems.AsNoTracking()
            .Where(row => (group == null ? row.OwnerId == me : row.GroupId == group) && row.IngredientId != null)
            .Select(row => row.IngredientId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);

        var visible = RecipeVisibility.Visible(database.Recipes, me).AsNoTracking();
        var start = Filter(visible, me, RecipeQuery.Home);
        var found = ids.Count == 0
            ? []
            : await visible
                .Where(r => r.PublishedAt != null && r.Ingredients.Any(line => EF.Parameter(ids).Contains(line.IngredientId)))
                .Select(r => new
                {
                    r.Id,
                    r.PublishedAt,
                    OnStart = start.Any(other => other.Id == r.Id),
                    Uses = r.Ingredients.Where(line => ids.Contains(line.IngredientId)).Select(line => line.IngredientId).ToList(),
                })
                .ToListAsync(cancellationToken);
        var shown = found
            .GroupBy(recipe => recipe.OnStart)
            .SelectMany(kind => kind
                .OrderByDescending(recipe => recipe.Uses.Distinct().Count())
                .ThenByDescending(recipe => recipe.PublishedAt)
                .ThenByDescending(recipe => recipe.Id)
                .Take(AtHomeRules.RecipesMax))
            .ToList();

        // The list call also checks the pick, so it runs when nothing is at home too.
        if (await ListAsync(me, RecipeQuery.Empty, pick, [.. shown.Select(recipe => recipe.Id)], variations: true, cancellationToken) is not { } answer)
            return null;

        var names = await database.Ingredients.AsNoTracking().Where(ingredient => ids.Contains(ingredient.Id))
            .Select(RecipeMapping.NameExpression).ToDictionaryAsync(ingredient => ingredient.Id, cancellationToken);
        var byId = answer.Recipes.ToDictionary(summary => summary.Id);

        // A recipe that was deleted or became a draft between the two reads is left out.
        AtHomeRecipe[] Of(bool onStart) =>
        [
            .. shown.Where(recipe => recipe.OnStart == onStart && byId.ContainsKey(recipe.Id))
                .Select(recipe => new AtHomeRecipe(byId[recipe.Id], [.. recipe.Uses.Distinct().Select(id => names[id])])),
        ];

        return new AtHomeRecipes(Of(true), Of(false));
    }
}
