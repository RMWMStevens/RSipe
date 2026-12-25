using RSipe.App.AtHome;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>What was taken off a list is held for its Undo: for that list only, and not for long.</summary>
public sealed class AtHomeRemovalsTests
{
    [Fact]
    public void Holds_OnlyTheListTheIngredientLeft()
    {
        var removals = new AtHomeRemovals(new TestClock());

        removals.Add(group: 7, me: 1, ingredient: 5);
        removals.Add(group: null, me: 1, ingredient: 6);

        Assert.True(removals.Holds(7, 2, 5));
        Assert.False(removals.Holds(8, 1, 5));
        Assert.False(removals.Holds(null, 1, 5));
        Assert.True(removals.Holds(null, 1, 6));
        Assert.False(removals.Holds(null, 2, 6));
    }

    [Fact]
    public void Holds_UntilTheTimeIsUp()
    {
        var clock = new TestClock();
        var removals = new AtHomeRemovals(clock);
        removals.Add(7, 1, 5);

        clock.Advance(AtHomeRemovals.Held - TimeSpan.FromSeconds(1));
        Assert.True(removals.Holds(7, 1, 5));

        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.False(removals.Holds(7, 1, 5));
    }
}
