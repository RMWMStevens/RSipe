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
}
