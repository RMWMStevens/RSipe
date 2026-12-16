namespace RSipe.Lib.Recipes;

/// <summary>
/// A broken rule. <see cref="Field"/> names the field in camel case, as in the JSON, such as
/// <c>name</c> or <c>ingredients[2].amount</c>. <see cref="Bit"/> is the part of the text to take out, for a
/// link, email address or phone number: the client shows it, and the server neither sends nor logs it.
/// </summary>
public sealed record RuleError(string Field, RecipeRule Rule, string? Bit = null);
