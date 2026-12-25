using RSipe.DAL.Entities;
using RSipe.Lib.Recipes;

namespace RSipe.App.Recipes;

/// <summary>
/// Turns the contributed variations of a loaded recipe into what the API sends to one caller. The caller gets every
/// variation that fits the recipe, and also one that needs an update when it is their own, they are the admin or the
/// recipe is theirs.
/// </summary>
internal static class ContributionMapper
{
    /// <summary>
    /// Returns the visible contributed variations, best rated first: the average of Would make again over the ratings
    /// given with the variation, one decimal as elsewhere, with no rating counting as 3, then the most ratings, then
    /// the oldest. Without ratings every variation counts as unrated, which gives the oldest first. The recipe must
    /// come loaded with its contributions and their creators, changes and steps, or it has none.
    /// </summary>
    public static ContributedVariation[] Of(Recipe recipe, int me, bool admin, IReadOnlyDictionary<int, (double Average, int Count)>? ratings = null)
    {
        if (recipe.Contributions.Count == 0)
            return [];

        var lines = LinesOf(recipe.Ingredients);
        var texts = recipe.Steps.OrderBy(step => step.Position).Select(step => step.Text).ToList();
        var author = recipe.AuthorId == me;
        return
        [
            .. BestFirst(
                    recipe.Contributions.Where(contribution => contribution.NeedsUpdateSince is null || contribution.CreatorId == me || admin || author),
                    contribution => contribution.Id,
                    contribution => contribution.CreatedAt,
                    ratings)
                .Select(contribution => ToWire(contribution, me, admin, lines, texts, author)),
        ];
    }

    /// <summary>
    /// Returns contributed variations best rated first, as <see cref="Of"/> orders them; the recipe list's mark reads
    /// the same order.
    /// </summary>
    public static IEnumerable<T> BestFirst<T>(
        IEnumerable<T> contributions, Func<T, int> id, Func<T, DateTime> createdAt, IReadOnlyDictionary<int, (double Average, int Count)>? ratings) =>
        contributions
            .OrderByDescending(contribution => RatingOf(id(contribution), ratings).Average)
            .ThenByDescending(contribution => RatingOf(id(contribution), ratings).Count)
            .ThenBy(createdAt)
            .ThenBy(id);

    // No rating counts as 3.
    private static (double Average, int Count) RatingOf(int id, IReadOnlyDictionary<int, (double Average, int Count)>? ratings) =>
        ratings is not null && ratings.TryGetValue(id, out var rating) ? rating : (3.0, 0);

    /// <summary>Returns one contributed variation as the API sends it to this caller.</summary>
    /// <param name="author">True when the recipe is the caller's: they may remove the variation, not edit it.</param>
    public static ContributedVariation ToWire(
        Contribution contribution, int me, bool admin, IReadOnlyList<BaseLineCopy> lines, IReadOnlyList<string> texts, bool author = false)
    {
        var changes = contribution.Changes.OrderBy(change => change.Position).ToList();
        var steps = contribution.Steps.OrderBy(step => step.Position).ToList();
        var needsUpdate = contribution.NeedsUpdateSince is not null;
        var variation = new RecipeVariation(
            contribution.Name,
            [.. changes.Select(change => new RecipeVariationChange(
                change.Kind,
                change.FromLine,
                change.Ingredient is null
                    ? null
                    : RecipeMapping.LineOf(change.Ingredient, change.Amount, change.Unit, change.Section, change.Note, change.DontScale)))],
            [.. steps.Select(StepOf)],
            contribution.Code);
        var isMine = contribution.CreatorId == me;
        return new ContributedVariation(
            contribution.Id,
            contribution.Creator.DisplayName.Length > 0 ? contribution.Creator.DisplayName : null,
            isMine,
            isMine || admin,
            needsUpdate,
            variation,
            // Also for the author: without them their app would apply a change to whatever stands at its old place now.
            needsUpdate && (isMine || admin || author) ? ProblemsOf(changes, steps, lines, texts) : [],
            contribution.Language,
            isMine || admin || author);
    }

    /// <summary>Returns a stored step of a contributed variation as the rules and the API read it.</summary>
    public static RecipeVariationStep StepOf(ContributionStep step) =>
        new(step.Text, step.DurationMinutes, step.IsPrep, step.ReplacesStep, step.AfterStep);

    /// <summary>Returns the base lines as the fit check reads them, in the recipe's order.</summary>
    public static List<BaseLineCopy> LinesOf(IEnumerable<RecipeIngredient> lines) =>
        [.. lines.OrderBy(line => line.Position).Select(line => new BaseLineCopy(line.Ingredient.Id, line.Amount, line.Unit))];

    // What does not fit the recipe as it is now: each change or step with the copy it was made for.
    private static List<ContributedProblem> ProblemsOf(
        List<ContributionChange> changes, List<ContributionStep> steps, IReadOnlyList<BaseLineCopy> lines, IReadOnlyList<string> texts)
    {
        var fit = ContributionRefresh.Check(changes, steps, lines, texts);
        return
        [
            .. fit.BadChanges.Select(index => new ContributedProblem(
                index,
                null,
                changes[index].WasIngredient is { } ingredient
                    ? RecipeMapping.LineOf(ingredient, changes[index].WasAmount, changes[index].WasUnit, null, null, false)
                    : null,
                null)),
            .. fit.BadSteps.Select(index => new ContributedProblem(null, index, null, steps[index].WasText)),
        ];
    }
}
