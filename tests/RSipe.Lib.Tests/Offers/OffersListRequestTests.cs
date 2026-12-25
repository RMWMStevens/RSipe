using RSipe.Lib.Ingredients;
using RSipe.Lib.Offers;
using RSipe.Lib.Recipes;
using RSipe.Lib.Shopping;
using static RSipe.Lib.Tests.Shopping.ShoppingKit;

namespace RSipe.Lib.Tests.Offers;

public sealed class OffersListRequestTests
{
    private static readonly DateOnly Day = new(2026, 12, 14);

    private static IReadOnlyList<ShoppingLine> Lines() => Sum([
        Recipe(1, "Pasta", 4, 4, Line(Onion, 3, Unit.Piece), Line(Chicken, 30, Unit.Gram), Line(Salt, null, Unit.None)),
        Recipe(2, "Soup", 4, 4, Line(Chicken, 30, Unit.Gram))]).Lines;

    [Fact]
    public void Of_TakesTheTotalOfEachLine_AndLeavesOutALineWithoutAnAmount()
    {
        var request = OffersListRequest.Of(Lines(), [new ShoppingPick(1, 4), new ShoppingPick(2, 4)]);

        Assert.Equal([Onion.Id, Chicken.Id], request.Lines.Select(line => line.IngredientId).Order());
        var chicken = request.Lines.Single(line => line.IngredientId == Chicken.Id);
        Assert.Equal([new ShoppingAmount(60, Unit.Gram)], chicken.Amounts);
        Assert.Null(chicken.Day);
    }

    [Fact]
    public void Of_LeavesOutAnIngredientOnlyThisDeviceKnows()
    {
        var typed = new IngredientName(-7, "zorbion", null, "zorbion", null);
        var lines = Sum([Recipe(1, "Pasta", 4, 4, Line(typed, 300, Unit.Gram), Line(Onion, 3, Unit.Piece))]).Lines;

        var request = OffersListRequest.Of(lines, [new ShoppingPick(1, 4)]);

        Assert.Equal([Onion.Id], request.Lines.Select(line => line.IngredientId));
        Assert.True(request.IsValid());
    }

    [Theory]
    [InlineData(2, 5, 2)]
    [InlineData(5, 2, 2)]
    [InlineData(null, 5, null)]
    [InlineData(2, null, null)]
    public void Of_ALinesDayIsTheEarliestOfItsRecipes_AndNoneWhenOneHasNone(int? first, int? second, int? expected)
    {
        DateOnly? DayIn(int? days) => days is { } count ? Day.AddDays(count) : null;

        var request = OffersListRequest.Of(
            Lines(), [new ShoppingPick(1, 4, ShoppingDay: DayIn(first)), new ShoppingPick(2, 4, ShoppingDay: DayIn(second))]);

        Assert.Equal(DayIn(expected), request.Lines.Single(line => line.IngredientId == Chicken.Id).Day);
    }

    [Fact]
    public void IsValid_TakesAListOfLines_AndRefusesWhatNoListHolds()
    {
        static OffersListLine Of(int id, decimal value, Unit unit = Unit.Gram) => new(id, [new ShoppingAmount(value, unit)], null);
        static bool Valid(params OffersListLine[] lines) => new OffersListRequest(lines).IsValid();

        Assert.True(Valid());
        Assert.True(Valid(Of(1, 500), Of(2, 0.5m)));
        Assert.False(Valid(Of(0, 500)));
        Assert.False(Valid(Of(1, 0)));
        Assert.False(Valid(Of(1, 1_000_001)));
        Assert.False(Valid(Of(1, 1, (Unit)99)));
        Assert.False(Valid(Of(1, 1), Of(1, 2)));
        Assert.False(Valid([null!]));
        Assert.False(Valid(new OffersListLine(1, null!, null)));
        Assert.False(Valid(new OffersListLine(1, [.. Enumerable.Repeat(new ShoppingAmount(1, Unit.Gram), 7)], null)));
        Assert.False(new OffersListRequest(null!).IsValid());
        Assert.True(Valid([.. Enumerable.Range(1, OffersListRequest.LinesMax).Select(id => Of(id, 1))]));
        Assert.False(Valid([.. Enumerable.Range(1, OffersListRequest.LinesMax + 1).Select(id => Of(id, 1))]));
    }
}
