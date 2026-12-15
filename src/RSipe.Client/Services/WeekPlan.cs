using RSipe.Lib.Groups;

namespace RSipe.Client.Services;

/// <summary>
/// A plan the member can pick: a group (<paramref name="GroupId"/>) or "Only me" (null). <paramref name="People"/> is how
/// many people a meal of the plan is for until the cook says otherwise: the group's accepted members, and 1 for "Only me".
/// </summary>
public sealed record WeekPlan(int? GroupId, string Name, int People)
{
    /// <summary>The member's groups by name, then "Only me" (<paramref name="onlyMe"/> is its name).</summary>
    public static IReadOnlyList<WeekPlan> Of(IEnumerable<GroupSummary> groups, string onlyMe) =>
        [.. groups.Select(group => new WeekPlan(group.Id, group.Name, Math.Max(1, group.Members.Count(member => member.Accepted)))),
            new WeekPlan(null, onlyMe, 1)];

    /// <summary>The plan a page opens on: the member's default group when they have one, else "Only me".</summary>
    public static WeekPlan Initial(IReadOnlyList<WeekPlan> plans, int? defaultGroupId) =>
        plans.FirstOrDefault(plan => plan.GroupId == defaultGroupId && defaultGroupId is not null) ?? plans[^1];
}
