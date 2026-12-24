using RSipe.Lib.AtHome;
using RSipe.Lib.Recipes;

namespace RSipe.App.AtHome;

/// <summary>How an At home action ended. The endpoints turn it into a status code.</summary>
public enum AtHomeOutcome
{
    Ok,
    Created,

    /// <summary>No such item or list, or a list the caller may not see: the same answer, so it does not show that the list exists.</summary>
    NotFound,

    /// <summary>A field breaks a rule; the result carries the broken rule.</summary>
    Invalid,

    /// <summary>The list holds <see cref="AtHomeRules.RowsMax"/> rows.</summary>
    Full,
}

/// <summary>The outcome of an At home action, with the item when the action gives one back and the broken rule when a field breaks one.</summary>
public sealed record AtHomeResult(AtHomeOutcome Outcome, AtHomeItem? Item = null, RuleError? Rule = null)
{
    public static AtHomeResult NotFound { get; } = new(AtHomeOutcome.NotFound);

    public static AtHomeResult Full { get; } = new(AtHomeOutcome.Full);

    public static AtHomeResult Invalid(RuleError rule) => new(AtHomeOutcome.Invalid, Rule: rule);
}
