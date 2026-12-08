namespace RSipe.Lib.Recipes;

/// <summary>
/// The part of a 400 answer the client reads: for each field, the names of the rules it breaks,
/// such as <c>{"name": ["Required"]}</c>.
/// </summary>
public sealed record ValidationProblemBody(Dictionary<string, string[]>? Errors);
