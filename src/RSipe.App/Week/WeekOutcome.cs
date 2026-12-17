using RSipe.Lib.Week;

namespace RSipe.App.Week;

/// <summary>How a week plan action ended. The endpoints turn it into a status code.</summary>
public enum WeekOutcome
{
    Ok,
    Created,
    /// <summary>No such meal or group, or a plan the caller is not in: the same answer, so it does not show that the plan exists.</summary>
    NotFound,
    /// <summary>A field breaks a rule, or the recipe cannot be planned.</summary>
    Invalid,
    /// <summary>The plan holds <c>WeekRules.PlanMax</c> meals.</summary>
    Full,
    /// <summary>The plan holds a meal of the same recipe that starts on the same day; the result carries that meal.</summary>
    Planned,
}

/// <summary>The outcome of a meal action, with the meal when the action gives one back.</summary>
public sealed record WeekResult(WeekOutcome Outcome, WeekMeal? Meal = null, string? Problem = null)
{
    public static WeekResult NotFound { get; } = new(WeekOutcome.NotFound);

    public static WeekResult Full { get; } = new(WeekOutcome.Full);

    public static WeekResult Invalid(string problem) => new(WeekOutcome.Invalid, Problem: problem);
}
