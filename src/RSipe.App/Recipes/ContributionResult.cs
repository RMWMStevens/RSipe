using RSipe.Lib.Recipes;

namespace RSipe.App.Recipes;

/// <summary>
/// What an add or a save of a contributed variation returns: the outcome, the variation when there is one, the broken
/// rules, and the time to wait.
/// </summary>
public sealed record ContributionResult(RecipeOutcome Outcome, ContributedVariation? Variation, IReadOnlyList<RuleError> Errors, TimeSpan Wait = default)
{
    public static ContributionResult Of(RecipeOutcome outcome) => new(outcome, null, []);

    public static ContributionResult Limited(TimeSpan wait) => new(RecipeOutcome.TooMany, null, [], wait);

    public static ContributionResult Broken(IReadOnlyList<RuleError> errors) => new(RecipeOutcome.Invalid, null, errors);
}
