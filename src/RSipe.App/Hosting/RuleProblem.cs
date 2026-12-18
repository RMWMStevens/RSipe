using Microsoft.AspNetCore.Http.HttpResults;
using RSipe.Lib.Recipes;

namespace RSipe.App.Hosting;

/// <summary>The 400 answer for a save that breaks rules: each field with the rules it breaks.</summary>
internal static class RuleProblem
{
    /// <summary>Returns the rules of <paramref name="errors"/> grouped by field, as the clients read them.</summary>
    public static ValidationProblem Of(IEnumerable<RuleError> errors) =>
        TypedResults.ValidationProblem(errors
            .GroupBy(error => error.Field, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Select(error => error.Rule.ToString()).Distinct().ToArray(), StringComparer.Ordinal));

    /// <summary>Returns the broken rules as one text for a log line, such as <c>nameNl NotUnique</c>.</summary>
    public static string Text(IEnumerable<RuleError> errors) => string.Join(", ", errors.Select(error => $"{error.Field} {error.Rule}"));
}
