using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>What a call to the recipe API returns: the outcome, the value when there is one, and the broken rules.</summary>
public sealed record ApiResult<T>(ApiOutcome Outcome, T? Value, IReadOnlyList<RuleError> Errors)
{
    public bool IsOk => Outcome == ApiOutcome.Ok;
}
