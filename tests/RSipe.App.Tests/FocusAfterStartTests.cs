using RSipe.Client.Layout;

namespace RSipe.App.Tests;

public class FocusAfterStartTests
{
    private static readonly Type Recipe = typeof(Client.Pages.RecipePage);
    private static readonly Type Week = typeof(Client.Pages.WeekPage);

    // The server gave the recipe made on the device as -3 the Id 12.
    private static int? SentAs(int id) => id == -3 ? 12 : null;

    [Fact]
    public void TheStartAndAnotherPage_MoveTheFocus()
    {
        Assert.True(FocusAfterStart.MovesFocus(null, null, Week, null, SentAs));
        Assert.True(FocusAfterStart.MovesFocus(Week, null, Recipe, 1, SentAs));
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData("8710400000006", "8710400000013")]
    [InlineData(1, null)]
    [InlineData(-4, 12)]
    [InlineData(-3, 7)]
    public void AnotherRecordOnTheSamePage_MovesTheFocus(object id, object? newId)
    {
        Assert.True(FocusAfterStart.MovesFocus(Recipe, id, Recipe, newId, SentAs));
    }

    // A new query or step in the history, a new record that gets its Id, and one the server took over.
    [Theory]
    [InlineData(1, 1)]
    [InlineData(null, null)]
    [InlineData(null, 12)]
    [InlineData(-3, 12)]
    public void TheSameRecord_LeavesTheFocus(object? id, object? newId)
    {
        Assert.False(FocusAfterStart.MovesFocus(Recipe, id, Recipe, newId, SentAs));
    }
}
