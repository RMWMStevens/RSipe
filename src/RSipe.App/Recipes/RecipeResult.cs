using RSipe.Lib.Recipes;

namespace RSipe.App.Recipes;

/// <summary>What a recipe action returns: the outcome, the recipe when there is one, the broken rules, and the time to wait.</summary>
public sealed record RecipeResult(RecipeOutcome Outcome, RecipeDetails? Recipe, IReadOnlyList<RuleError> Errors, TimeSpan Wait = default)
{
    public static RecipeResult Of(RecipeOutcome outcome) => new(outcome, null, []);

    public static RecipeResult Limited(TimeSpan wait) => new(RecipeOutcome.TooMany, null, [], wait);

    public static RecipeResult Broken(IReadOnlyList<RuleError> errors) => new(RecipeOutcome.Invalid, null, errors);
}
