using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Ingredients;

public enum IngredientAdminOutcome
{
    Ok,
    NotFound,
    Invalid,
}

/// <summary>The answer of an add, a change or a remove of an ingredient: the ingredient (not for a remove), or the rules it broke.</summary>
public sealed record IngredientAdminResult(IngredientAdminOutcome Outcome, AdminIngredient? Ingredient, IReadOnlyList<RuleError> Errors)
{
    public static IngredientAdminResult Missing { get; } = new(IngredientAdminOutcome.NotFound, null, []);

    public static IngredientAdminResult Done(AdminIngredient? ingredient = null) => new(IngredientAdminOutcome.Ok, ingredient, []);

    public static IngredientAdminResult Rejected(IReadOnlyList<RuleError> errors) => new(IngredientAdminOutcome.Invalid, null, errors);

    public static IngredientAdminResult Rejected(string field, RecipeRule rule) => Rejected([new RuleError(field, rule)]);
}
