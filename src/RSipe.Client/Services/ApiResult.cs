using RSipe.Lib.Accounts;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// What a call to the API returns: the outcome, the value when there is one, the broken rules of a
/// recipe, how long to wait after a 429, and why a sign-in failed. <paramref name="FromCopy"/> is true when the value is the
/// copy of a recipe kept on the device, because the API could not be reached (<see cref="RecipeCopies"/>).
/// </summary>
public sealed record ApiResult<T>(ApiOutcome Outcome, T? Value, IReadOnlyList<RuleError> Errors, TimeSpan? RetryAfter = null, SignInFailure? Failure = null, bool FromCopy = false)
{
    public bool IsOk => Outcome == ApiOutcome.Ok;
}
