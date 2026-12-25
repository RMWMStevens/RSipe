using Microsoft.EntityFrameworkCore;
using RSipe.App.Food;
using RSipe.DAL.Entities;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Recipes;

// The list's marks for recipes that open in a variation for the food rules.
public sealed partial class RecipeOrchestrator
{
    /// <summary>
    /// Returns <paramref name="list"/> with the marks of the recipes that the recipe page opens in a variation for these
    /// rules (<see cref="FitVariation"/>): <see cref="RecipeSummary.FitsWithVariation"/> when no line is left to leave out
    /// there that no swap fixes, and in every case no <see cref="RecipeSummary.FitsWithSwaps"/>. Only the recipes that
    /// break the rules and have a variation with one of <paramref name="codes"/> get their lines read.
    /// </summary>
    private async Task<RecipeSummary[]> WithVariationMarksAsync(
        RecipeSummary[] list, RuleLookup rules, int me, VariationCode[] codes, CancellationToken cancellationToken)
    {
        var breaking = list.Where(recipe => recipe.BreaksRules).Select(recipe => recipe.Id).ToArray();
        if (breaking.Length == 0 || await ReadFitDataAsync(breaking, me, codes, cancellationToken) is not { } data)
            return list;

        return
        [
            .. list.Select(recipe =>
            {
                // Lines are read only for breaking recipes that have a variation to check.
                if (!data.Lines.Contains(recipe.Id))
                    return recipe;

                var (number, lineLeft) = FitVariation.Check(rules.Rules, [.. data.Lines[recipe.Id]], data.CandidatesFor(recipe.Id), rules.HasSwap);
                return number == RecipeVariations.Original ? recipe : recipe with { FitsWithSwaps = false, FitsWithVariation = !lineLeft };
            }),
        ];
    }

    /// <summary>
    /// Returns <paramref name="list"/> without the recipes that the Diet and Without allergens filters
    /// (<paramref name="filter"/>) leave out, each other with its <see cref="RecipeSummary.FilterFit"/>. The list query
    /// has already dropped the recipes with a blocking line and no variation of <paramref name="codes"/>; here only the
    /// recipes with a breaking or a blocking line are looked at, and a variation decides for those that have one.
    /// </summary>
    private async Task<RecipeSummary[]> WithFilterFitAsync(
        RecipeSummary[] list, RuleLookup filter, int me, VariationCode[] codes, CancellationToken cancellationToken)
    {
        if (list.Length == 0)
            return list;

        var breaks = filter.Breaks();
        var blocks = filter.BlocksFilter();
        var ids = list.Select(recipe => recipe.Id).ToArray();
        // The flag says whether the recipe as written is blocked.
        var flagged = await database.Recipes.AsNoTracking()
            .Where(recipe => EF.Parameter(ids).Contains(recipe.Id)
                && (recipe.Ingredients.AsQueryable().Any(breaks) || recipe.Ingredients.AsQueryable().Any(blocks)))
            .Select(recipe => new { recipe.Id, Blocked = recipe.Ingredients.AsQueryable().Any(blocks) })
            .ToDictionaryAsync(row => row.Id, row => row.Blocked, cancellationToken);
        if (flagged.Count == 0)
            return list;

        var data = codes.Length == 0 ? null : await ReadFitDataAsync([.. flagged.Keys], me, codes, cancellationToken);
        var kept = new List<RecipeSummary>(list.Length);
        foreach (var recipe in list)
        {
            if (!flagged.TryGetValue(recipe.Id, out var blocked))
            {
                kept.Add(recipe);
                continue;
            }

            var fit = data?.Lines.Contains(recipe.Id) == true
                ? FitVariation.Filtered(filter.Rules, [.. data.Lines[recipe.Id]], data.CandidatesFor(recipe.Id), filter.HasSwap)
                : blocked ? null : RecipeFilterFit.Swaps;
            if (fit is { } value)
            {
                kept.Add(recipe with { FilterFit = value });
            }
        }

        return [.. kept];
    }

    // What the variations of some recipes need for the check: the recipes' lines and the variations that can open,
    // only for the recipes that have one.
    private sealed record FitData(
        ILookup<int, RecipeIngredientLine> Lines, ILookup<int, FitCandidate> Authors, ILookup<int, FitCandidate> Members)
    {
        public IEnumerable<FitCandidate> CandidatesFor(int recipe) => Authors[recipe].Concat(Members[recipe]);
    }

    private async Task<FitData?> ReadFitDataAsync(int[] breaking, int me, VariationCode[] codes, CancellationToken cancellationToken)
    {
        var authors = await database.Set<Variation>().AsNoTracking()
            .Where(variation => EF.Parameter(breaking).Contains(variation.RecipeId) && codes.Contains(variation.Code))
            .Select(variation => new
            {
                variation.RecipeId,
                variation.Position,
                variation.Code,
                Changes = variation.Changes.OrderBy(change => change.Position)
                    .Select(change => new ChangeRow(change.Kind, change.FromLine, change.IngredientId, change.Ingredient!.Diet, change.Ingredient.Allergens, change.Section))
                    .ToList(),
            })
            .ToListAsync(cancellationToken);
        var members = await database.Contributions.AsNoTracking()
            .Where(contribution => EF.Parameter(breaking).Contains(contribution.RecipeId) && codes.Contains(contribution.Code) && contribution.NeedsUpdateSince == null)
            .Select(contribution => new
            {
                contribution.Id,
                contribution.RecipeId,
                contribution.CreatorId,
                contribution.CreatedAt,
                contribution.Code,
                Changes = contribution.Changes.OrderBy(change => change.Position)
                    .Select(change => new ChangeRow(change.Kind, change.FromLine, change.IngredientId, change.Ingredient!.Diet, change.Ingredient.Allergens, change.Section))
                    .ToList(),
            })
            .ToListAsync(cancellationToken);
        var ids = authors.Select(variation => variation.RecipeId).Union(members.Select(contribution => contribution.RecipeId)).ToArray();
        if (ids.Length == 0)
            return null;

        var lines = (await database.Set<RecipeIngredient>().AsNoTracking()
                .Where(line => EF.Parameter(ids).Contains(line.RecipeId))
                .OrderBy(line => line.RecipeId).ThenBy(line => line.Position)
                .Select(line => new { line.RecipeId, line.IngredientId, line.Ingredient.Diet, line.Ingredient.Allergens, line.Section })
                .ToListAsync(cancellationToken))
            .ToLookup(line => line.RecipeId, line => LineFor(line.IngredientId, line.Diet, line.Allergens, line.Section));

        // The order between members' variations is by rating, also between the reader's own, so ratings are read only
        // where a recipe has two of them.
        var rated = members
            .GroupBy(contribution => contribution.RecipeId)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToArray();
        var ratings = rated.Length == 0
            ? null
            : await RecipeRatingOrchestrator.ReadByContributionAsync(database, rated, cancellationToken);

        var authorsOf = authors.OrderBy(variation => variation.Position)
            .ToLookup(variation => variation.RecipeId, variation => new FitCandidate(variation.Position + 1, variation.Code, ChangesOf(variation.Changes)));
        var membersOf = ContributionMapper.BestFirst(members, contribution => contribution.Id, contribution => contribution.CreatedAt, ratings)
            .ToLookup(
                contribution => contribution.RecipeId,
                contribution => new FitCandidate(
                    ContributedVariation.NumberOf(contribution.Id), contribution.Code, ChangesOf(contribution.Changes), contribution.CreatorId == me));
        return new FitData(lines, authorsOf, membersOf);
    }

    // A change of a variation as the check reads it: the ingredient it brings in with the labels the rules look at.
    private sealed record ChangeRow(VariationChangeKind Kind, int? FromLine, int? IngredientId, DietLevel? Diet, Allergens? Allergens, string? Section);

    private static RecipeVariationChange[] ChangesOf(IEnumerable<ChangeRow> rows) =>
        [.. rows.Select(row => new RecipeVariationChange(
            row.Kind, row.FromLine, row.IngredientId is { } id ? LineFor(id, row.Diet, row.Allergens, row.Section) : null))];

    // A line with only what the check reads: no names and no amount.
    private static RecipeIngredientLine LineFor(int ingredientId, DietLevel? diet, Allergens? allergens, string? section) =>
        new(null, default, new IngredientName(ingredientId, null, null, null, null, diet, allergens), section, null, false);
}
