using RSipe.Lib.Accounts;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// What a call to the API returns: the outcome, the value when there is one, the broken rules of a
/// recipe, how long to wait after a 429, and why a sign-in failed.
/// </summary>
public sealed record ApiResult<T>(ApiOutcome Outcome, T? Value, IReadOnlyList<RuleError> Errors, TimeSpan? RetryAfter = null, SignInFailure? Failure = null)
{
    public bool IsOk => Outcome == ApiOutcome.Ok;
}
