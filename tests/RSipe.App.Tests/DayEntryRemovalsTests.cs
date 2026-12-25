using RSipe.App.Tests.Support;
using RSipe.App.Week;
using RSipe.DAL.Entities;

namespace RSipe.App.Tests;

/// <summary>How long the server holds a removed ready-to-eat item or note for its Undo (R28, R30).</summary>
public sealed class DayEntryRemovalsTests
{
    [Fact]
    public void ARemovedEntry_IsHeldUntilTheTimeIsUp_AndTakenOnce()
    {
        var clock = new TestClock();
        var removals = new DayEntryRemovals(clock);
        removals.Add(new DayEntryRow { Id = 4 });
        removals.Add(new DayEntryRow { Id = 5 });

        clock.Advance(DayEntryRemovals.Held - TimeSpan.FromSeconds(1));
        Assert.NotNull(removals.Find(4));
        Assert.True(removals.Take(5));
        Assert.False(removals.Take(5));

        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Null(removals.Find(4));
    }
}
