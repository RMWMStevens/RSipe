using System.Globalization;
using RSipe.Lib.Groups;
using RSipe.Lib.Week;

namespace RSipe.Client.Services;

/// <summary>
/// A plan the member can pick: a group (<paramref name="GroupId"/>) or "Only me" (null). <paramref name="People"/> is how
/// many people a meal of the plan is for until the cook says otherwise: the group's accepted members (at most
/// <see cref="WeekRules.PeopleMax"/>), and 1 for "Only me".
/// </summary>
public sealed record WeekPlan(int? GroupId, string Name, int People)
{
    /// <summary>The value of the <c>plan</c> query of the week page for "Only me".</summary>
    public const string OnlyMeQuery = "me";

    /// <summary>The value of the <c>plan</c> query of the week page that opens this plan.</summary>
    public string Query => GroupId?.ToString(CultureInfo.InvariantCulture) ?? OnlyMeQuery;

    /// <summary>The member's groups by name, then "Only me" (<paramref name="onlyMe"/> is its name).</summary>
    public static IReadOnlyList<WeekPlan> Of(IEnumerable<GroupSummary> groups, string onlyMe) =>
        [.. groups.Select(group => new WeekPlan(group.Id, group.Name, Math.Clamp(group.Members.Count(member => member.Accepted), 1, WeekRules.PeopleMax))),
            new WeekPlan(null, onlyMe, 1)];

    /// <summary>
    /// The plan a page opens on: the one the <c>plan</c> query names (<paramref name="requested"/>) when the member has it,
    /// else their default group when they have one, else "Only me".
    /// </summary>
    public static WeekPlan Initial(IReadOnlyList<WeekPlan> plans, int? defaultGroupId, string? requested = null)
    {
        if (plans.FirstOrDefault(plan => plan.Query == requested) is { } asked)
        {
            return asked;
        }

        return plans.FirstOrDefault(plan => plan.GroupId == defaultGroupId && defaultGroupId is not null) ?? plans[^1];
    }
}
