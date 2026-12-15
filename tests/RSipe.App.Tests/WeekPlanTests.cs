using RSipe.Client.Services;
using RSipe.Lib.Groups;
using RSipe.Lib.Week;

namespace RSipe.App.Tests;

public sealed class WeekPlanTests
{
    private static GroupSummary Group(int id, string name, int accepted, int invited = 0) =>
        new(id, name, [.. Enumerable.Range(1, accepted).Select(n => new GroupMemberName(n, "m" + n)), .. Enumerable.Range(1, invited).Select(n => new GroupMemberName(100 + n, "i" + n, false))]);

    [Fact]
    public void Query_OfAGroupIsItsId_AndOfOnlyMeIsMe()
    {
        var plans = WeekPlan.Of([Group(7, "Home", 2)], "Only me");

        Assert.Equal(["7", "me"], plans.Select(plan => plan.Query));
    }

    [Fact]
    public void Of_CountsAcceptedMembersOnly_ClampedToTheLimitsOfAMeal()
    {
        var plans = WeekPlan.Of([Group(1, "Small", 0), Group(2, "Pair", 2, invited: 3), Group(3, "Big", 60)], "Only me");

        Assert.Equal([1, 2, WeekRules.PeopleMax, 1], plans.Select(plan => plan.People));
    }

    [Fact]
    public void Initial_WithARequestedPlanTheMemberHas_OpensIt()
    {
        var plans = WeekPlan.Of([Group(1, "A", 1), Group(2, "B", 1)], "Only me");

        Assert.Equal(2, WeekPlan.Initial(plans, 1, "2").GroupId);
        Assert.Null(WeekPlan.Initial(plans, 1, WeekPlan.OnlyMeQuery).GroupId);
    }

    [Theory]
    [InlineData("99")]
    [InlineData("nonsense")]
    [InlineData("")]
    [InlineData(null)]
    public void Initial_WithARequestThatMatchesNoPlan_OpensTheDefaultGroup(string? requested)
    {
        var plans = WeekPlan.Of([Group(1, "A", 1), Group(2, "B", 1)], "Only me");

        Assert.Equal(2, WeekPlan.Initial(plans, 2, requested).GroupId);
    }

    [Fact]
    public void Initial_WithNoDefaultGroupAndNoRequest_OpensOnlyMe()
    {
        var plans = WeekPlan.Of([Group(1, "A", 1)], "Only me");

        Assert.Null(WeekPlan.Initial(plans, null).GroupId);
    }
}
