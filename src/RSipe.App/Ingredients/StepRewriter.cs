using Microsoft.EntityFrameworkCore;
using RSipe.App.Recipes;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Recipes;

namespace RSipe.App.Ingredients;

/// <summary>
/// Swaps an ingredient's old words for its new ones in the steps that name it: a recipe's steps, its variations' steps, and its
/// contributed variations' steps with their copy of the recipe's step (<c>WasText</c>), so a contributed variation still fits.
/// The other ingredients of each recipe are passed to <see cref="StepWords"/>, so their own words are left alone.
/// </summary>
internal sealed class StepRewriter(RSipeDbContext database)
{
    /// <summary>
    /// Rewrites the steps of the recipes <paramref name="recipes"/> and saves. A recipe whose steps changed is marked for a new
    /// translation, as is a contributed variation whose steps changed. Returns the ids of the recipes whose steps changed.
    /// The change tracker is cleared at the end.
    /// </summary>
    public async Task<HashSet<int>> RewriteAsync(
        IReadOnlyCollection<int> recipes, int ingredientId, IReadOnlyList<WordSwap> swaps, CancellationToken cancellationToken)
    {
        var changed = new HashSet<int>();
        if (swaps.Count == 0 || recipes.Count == 0)
            return changed;

        var uses = await IngredientUses.FindAsync(database, null, recipes, cancellationToken);
        var usedIds = uses.Select(use => use.IngredientId).Distinct().ToArray();
        var recipeIds = recipes.ToArray();
        var catalogue = await database.Ingredients.AsNoTracking()
            .Where(ingredient => usedIds.Contains(ingredient.Id))
            .ToDictionaryAsync(ingredient => ingredient.Id, cancellationToken);
        var loaded = await database.Recipes
            .Include(recipe => recipe.Steps)
            .Include(recipe => recipe.Variations).ThenInclude(variation => variation.Steps)
            .Include(recipe => recipe.Contributions).ThenInclude(contribution => contribution.Steps)
            .AsSplitQuery()
            .Where(recipe => recipeIds.Contains(recipe.Id))
            .ToListAsync(cancellationToken);

        foreach (var recipe in loaded)
        {
            var others = uses.Where(use => use.RecipeId == recipe.Id && use.IngredientId != ingredientId)
                .Select(use => use.IngredientId).Distinct()
                .Where(catalogue.ContainsKey)
                .Select(id => CoverageIngredient.Of(RecipeMapping.NameOf(catalogue[id])))
                .ToList();
            // A word that both slots of the old ingredient have takes the swap of the language of the text.
            Func<string, string> SwapIn(string? language)
            {
                var own = swaps.OrderBy(swap => swap.Language == language ? 0 : 1).ToList();
                return text => StepWords.Replace(text, own, others);
            }

            var inRecipe = SwapIn(recipe.Language);

            var recipeChanged = false;
            foreach (var step in recipe.Steps)
            {
                recipeChanged |= Set(step.Text, inRecipe, text => step.Text = text);
            }
            foreach (var step in recipe.Variations.SelectMany(variation => variation.Steps))
            {
                recipeChanged |= Set(step.Text, inRecipe, text => step.Text = text);
            }

            foreach (var contribution in recipe.Contributions)
            {
                var contributionChanged = false;
                var inContribution = SwapIn(contribution.Language ?? recipe.Language);
                foreach (var step in contribution.Steps)
                {
                    contributionChanged |= Set(step.Text, inContribution, text => step.Text = text);
                    if (step.WasText is { } was)
                    {
                        // The copy of the recipe's own step is in the recipe's language.
                        contributionChanged |= Set(was, inRecipe, text => step.WasText = text);
                    }
                }

                if (contributionChanged)
                {
                    // The sweep translates a contributed variation again when its translated time differs from its changed time.
                    contribution.TranslatedFor = null;
                    changed.Add(recipe.Id);
                }
            }

            if (recipeChanged)
            {
                // The sweep translates a recipe again when its translated version differs from its version.
                recipe.TranslatedVersion = null;
                changed.Add(recipe.Id);
            }
        }

        await database.SaveChangesAsync(cancellationToken);
        database.ChangeTracker.Clear();
        return changed;
    }

    // Returns whether the text changed.
    private static bool Set(string text, Func<string, string> swap, Action<string> assign)
    {
        var swapped = swap(text);
        if (swapped == text)
            return false;

        assign(swapped);
        return true;
    }
}
