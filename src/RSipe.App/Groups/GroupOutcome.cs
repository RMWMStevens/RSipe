using RSipe.Lib.Groups;
using RSipe.Lib.Recipes;

namespace RSipe.App.Groups;

/// <summary>How a group action ended. The endpoints turn it into a status code.</summary>
public enum GroupOutcome
{
    Ok,
    Created,
    /// <summary>No such group, or a group the caller is not in: the same answer, so it does not show that the group exists.</summary>
    NotFound,
    /// <summary>The name breaks a rule, or the member to add does not exist (any more).</summary>
    Invalid,
    /// <summary>The caller made too many groups or invitations in the last 24 hours; the result says how long to wait.</summary>
    TooMany,
}

/// <summary>
/// The outcome of a group action, with the group when the action gives one back. <see cref="Rule"/> is the rule a
/// refused name breaks, <see cref="Wait"/> the time until the next one is allowed.
/// </summary>
public sealed record GroupResult(GroupOutcome Outcome, GroupSummary? Group = null, string? Problem = null, RuleError? Rule = null, TimeSpan Wait = default)
{
    public static GroupResult NotFound { get; } = new(GroupOutcome.NotFound);

    public static GroupResult Limited(TimeSpan wait) => new(GroupOutcome.TooMany, Wait: wait);

    public static GroupResult Invalid(string problem) => new(GroupOutcome.Invalid, Problem: problem);

    public static GroupResult Broken(RuleError rule) => new(GroupOutcome.Invalid, Rule: rule);
}
