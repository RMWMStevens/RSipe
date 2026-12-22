using RSipe.Client.Services;

namespace RSipe.App.Tests;

/// <summary>Where the focus goes when a row leaves a list: the next row, else the one before.</summary>
public sealed class ListFocusTests
{
    private static readonly string[] Rows = ["a", "b", "c"];

    [Theory]
    [InlineData(0, "b")]
    [InlineData(1, "c")]
    [InlineData(2, "b")]
    public void Neighbour_RowOfSeveral_ReturnsTheNextElseTheOneBefore(int index, string expected)
    {
        Assert.Equal(expected, ListFocus.Neighbour(Rows, index));
    }

    [Fact]
    public void Neighbour_OnlyRow_ReturnsNull()
    {
        Assert.Null(ListFocus.Neighbour(["a"], 0));
    }

    [Theory]
    [InlineData(0, 2, 0)]
    [InlineData(1, 2, 1)]
    [InlineData(2, 2, 1)]
    [InlineData(0, 0, -1)]
    public void After_ARemovedRow_GivesTheRowInItsPlaceElseTheOneBefore(int removed, int count, int expected) =>
        Assert.Equal(expected, ListFocus.After(removed, count));

    [Theory]
    [InlineData(true, true, true, true)]
    [InlineData(true, false, true, false)]
    [InlineData(false, true, true, false)]
    [InlineData(false, true, false, true)]
    public void UpArrow_AfterAMove_IsThePressedArrowElseTheOther(bool pressedUp, bool canMoveUp, bool canMoveDown, bool expected) =>
        Assert.Equal(expected, ListFocus.UpArrow(pressedUp, canMoveUp, canMoveDown));
}
