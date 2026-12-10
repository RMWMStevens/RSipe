using RSipe.Lib.Recipes;

namespace RSipe.App.Recipes;

/// <summary>What an add or a save of a contributed variation returns: the outcome, the variation when there is one, and the broken rules.</summary>
public sealed record ContributionResult(RecipeOutcome Outcome, ContributedVariation? Variation, IReadOnlyList<RuleError> Errors)
{
    public static ContributionResult Of(RecipeOutcome outcome) => new(outcome, null, []);

    public static ContributionResult Broken(IReadOnlyList<RuleError> errors) => new(RecipeOutcome.Invalid, null, errors);
}
