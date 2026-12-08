namespace RSipe.Lib.Recipes;

/// <summary>
/// A broken rule. <see cref="Field"/> names the field in camel case, as in the JSON, such as
/// <c>name</c> or <c>ingredients[2].amount</c>.
/// </summary>
public sealed record RuleError(string Field, RecipeRule Rule);
