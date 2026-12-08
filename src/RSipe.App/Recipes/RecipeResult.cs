using RSipe.Lib.Recipes;

namespace RSipe.App.Recipes;

/// <summary>What a recipe action returns: the outcome, the recipe when there is one, and the broken rules.</summary>
public sealed record RecipeResult(RecipeOutcome Outcome, RecipeDetails? Recipe, IReadOnlyList<RuleError> Errors)
{
    public static RecipeResult Of(RecipeOutcome outcome) => new(outcome, null, []);

    public static RecipeResult Broken(IReadOnlyList<RuleError> errors) => new(RecipeOutcome.Invalid, null, errors);
}
