using Microsoft.EntityFrameworkCore;
using RSipe.App.Groups;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.App.Recipes;

/// <summary>
/// The ratings of recipes (docs/features/ratings.md). A member reads their own stars and those of the members who
/// share an accepted group with them; the averages and the count take every rating. Every read of a rating goes
/// through here, so who reads whose stars is decided in one place: the share page and the save answers of a recipe
/// read none. A rating changes neither the recipe's version nor its content stamp.
/// </summary>
public sealed class RecipeRatingOrchestrator(RSipeDbContext database, TimeProvider clock)
{
    /// <summary>The ratings of the recipe as <paramref name="me"/> gets them, or <see langword="null"/> when there are none.</summary>
    internal static async Task<RecipeRatingsView?> ReadAsync(RSipeDbContext database, int recipeId, int me, CancellationToken cancellationToken)
    {
        var rows = await (
            from rating in database.RecipeRatings.AsNoTracking()
            where rating.RecipeId == recipeId
            join user in database.Users on rating.UserId equals user.Id
            select new { rating.UserId, user.DisplayName, rating.WouldMakeAgain, rating.Taste, rating.TimeRight, rating.Ease })
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
            return null;

        var groupmates = (await GroupmateIds.Of(database, me).ToListAsync(cancellationToken)).ToHashSet();
        var others = rows.Where(row => row.UserId != me && groupmates.Contains(row.UserId)).OrderByName(row => row.DisplayName, row => row.UserId);
        return new RecipeRatingsView(
            RecipeRatingRules.Average(rows.Sum(row => row.WouldMakeAgain), rows.Count)!.Value,
            rows.Count,
            RecipeRatingRules.Average(rows.Select(row => row.Taste)),
            RecipeRatingRules.Average(rows.Select(row => row.TimeRight)),
            RecipeRatingRules.Average(rows.Select(row => row.Ease)),
            [
                .. rows.Where(row => row.UserId == me)
                    .Concat(others)
                    .Select(row => new MemberRating(row.UserId == me ? null : row.DisplayName, row.WouldMakeAgain, row.Taste, row.TimeRight, row.Ease)),
            ]);
    }

    /// <summary>
    /// The ratings given with each contributed variation of the recipe, by the variation's id, as the average of
    /// Would make again (one decimal, as elsewhere) and the count; <see langword="null"/> when there are none.
    /// A rating on the original or an author's variation has no contributed variation and counts for none.
    /// </summary>
    internal static Task<IReadOnlyDictionary<int, (double Average, int Count)>?> ReadByContributionAsync(RSipeDbContext database, int recipeId, CancellationToken cancellationToken) =>
        ReadByContributionAsync(database, [recipeId], cancellationToken);

    /// <summary>The same for the contributed variations of several recipes, in one query.</summary>
    internal static async Task<IReadOnlyDictionary<int, (double Average, int Count)>?> ReadByContributionAsync(RSipeDbContext database, int[] recipeIds, CancellationToken cancellationToken)
    {
        var rows = await database.RecipeRatings.AsNoTracking()
            .Where(rating => EF.Parameter(recipeIds).Contains(rating.RecipeId) && rating.ContributedVariationId != null)
            .Select(rating => new { rating.ContributedVariationId, rating.WouldMakeAgain })
            .ToListAsync(cancellationToken);
        return rows.Count == 0 ? null : rows
            .GroupBy(row => row.ContributedVariationId!.Value)
            .ToDictionary(group => group.Key, group => (RecipeRatingRules.Average(group.Sum(row => row.WouldMakeAgain), group.Count())!.Value, group.Count()));
    }

    /// <summary>
    /// Counts the ratings of <paramref name="recipes"/> again into <see cref="Recipe.RatingCount"/> and
    /// <see cref="Recipe.RatingSum"/>, which the list reads. Call it in every transaction that writes or deletes ratings.
    /// </summary>
    internal static Task<int> RecountAsync(RSipeDbContext database, IQueryable<Recipe> recipes, CancellationToken cancellationToken) =>
        recipes.ExecuteUpdateAsync(set => set
            .SetProperty(recipe => recipe.RatingCount, recipe => database.RecipeRatings.Count(rating => rating.RecipeId == recipe.Id))
            .SetProperty(recipe => recipe.RatingSum, recipe => database.RecipeRatings.Where(rating => rating.RecipeId == recipe.Id).Sum(rating => rating.WouldMakeAgain)), cancellationToken);

    /// <summary>
    /// Saves the caller's rating on a published recipe they may see, in place of the one they had. It keeps the
    /// variation they picked: a contributed one by its id, an author's one by its name. Of two saves at the same
    /// time the last one stays. Ok gives the ratings the caller reads on the recipe now.
    /// </summary>
    public async Task<(RecipeOutcome Outcome, IReadOnlyList<RuleError> Errors, RecipeRatingsView? Ratings)> SaveAsync(
        int id, RecipeRatingSave save, int me, CancellationToken cancellationToken)
    {
        var errors = RecipeRatingRules.Check(save);
        if (errors.Count > 0)
            return (RecipeOutcome.Invalid, errors, null);

        // BEGIN IMMEDIATE, so of two sends the second waits and finds the first one's row.
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        if (!await RecipeVisibility.Visible(database.Recipes, me).AnyAsync(recipe => recipe.Id == id && recipe.PublishedAt != null, cancellationToken))
            return (RecipeOutcome.NotFound, [], null);

        // The picked variation must belong to the recipe; a rating keeps it even after it is gone.
        if (save.ContributedVariationId is { } contributionId && !await database.Contributions.AnyAsync(
                contribution => contribution.Id == contributionId && contribution.RecipeId == id, cancellationToken))
        {
            return (RecipeOutcome.Invalid, [new RuleError(RecipeRatingRules.ContributedVariationField, RecipeRule.UnknownValue)], null);
        }

        if (save.AuthorVariationName is { } name && !await database.Set<Variation>().AnyAsync(
                variation => variation.RecipeId == id && variation.Name == name, cancellationToken))
        {
            return (RecipeOutcome.Invalid, [new RuleError(RecipeRatingRules.AuthorVariationField, RecipeRule.UnknownValue)], null);
        }

        var rating = await database.RecipeRatings.FirstOrDefaultAsync(row => row.RecipeId == id && row.UserId == me, cancellationToken);
        if (rating is null)
        {
            rating = new RecipeRating { RecipeId = id, UserId = me };
            database.RecipeRatings.Add(rating);
        }

        (rating.WouldMakeAgain, rating.Taste, rating.TimeRight, rating.Ease,
            rating.ContributedVariationId, rating.AuthorVariationName, rating.UpdatedAt) =
            (save.WouldMakeAgain!.Value, save.Taste, save.TimeRight, save.Ease,
                save.ContributedVariationId, save.AuthorVariationName, clock.GetUtcNow().UtcDateTime);
        await database.SaveChangesAsync(cancellationToken);
        await RecountAsync(database, database.Recipes.Where(recipe => recipe.Id == id), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (RecipeOutcome.Ok, [], await ReadAsync(database, id, me, cancellationToken));
    }

    /// <summary>
    /// Deletes the caller's rating on the recipe and gives the ratings the caller still reads there. It deletes only
    /// the caller's own row and gives the same answer when there is none.
    /// </summary>
    public async Task<RecipeRatingsView?> DeleteAsync(int id, int me, CancellationToken cancellationToken)
    {
        await using (var transaction = await database.Database.BeginTransactionAsync(cancellationToken))
        {
            await database.RecipeRatings.Where(row => row.RecipeId == id && row.UserId == me).ExecuteDeleteAsync(cancellationToken);
            await RecountAsync(database, database.Recipes.Where(recipe => recipe.Id == id), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return await ReadAsync(database, id, me, cancellationToken);
    }
}
