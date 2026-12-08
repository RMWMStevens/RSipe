using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class IngredientMatchTests
{
    private static readonly IngredientName[] Catalogue =
    [
        new(1, "kipfilet", "kipfilets", "chicken breast", "chicken breasts"),
        new(2, "kippendij", null, "chicken thigh", null),
        new(3, "champignons", null, "mushrooms", null),
        new(4, "crème fraîche", null, null, null),
        new(5, null, null, "tomato", null),
        new(6, "tomaat", "tomaten", "tomato", "tomatoes"),
        new(7, "soepkip", null, null, null),
    ];

    private static string Label(IngredientName ingredient) => ingredient.NameNl ?? ingredient.NameEn ?? "";

    private static int[] Ids(string query, int max = 6) =>
        IngredientMatch.Find(Catalogue, query, Label, max, out _).Select(i => i.Id).ToArray();

    [Fact]
    public void Find_StartsWithComesBeforeContains()
    {
        // "dij" is inside kippendij only; "kip" starts both kip names, the shorter label first,
        // and is inside soepkip, which comes last.
        Assert.Equal([2], Ids("dij"));
        Assert.Equal([1, 2, 7], Ids("kip"));
        Assert.Equal([3], Ids("pign"));
    }

    [Fact]
    public void Find_MatchesEitherLanguage_IgnoringCaseAndAccents()
    {
        Assert.Equal([3], Ids("MUSHROOM"));
        Assert.Equal([4], Ids("creme"));
        Assert.Equal([4], Ids("  FRAICHE "));
    }

    [Fact]
    public void Find_TheSameNameComesFirst_AndIsReported()
    {
        var found = IngredientMatch.Find(Catalogue, "tomato", Label, 6, out var same);

        Assert.True(same);
        // Both have the same name; equal labels of the same length sort by their text.
        Assert.Equal([6, 5], found.Select(i => i.Id));
    }

    [Fact]
    public void Find_NoSameName_ReportsIt()
    {
        IngredientMatch.Find(Catalogue, "toma", Label, 6, out var same);

        Assert.False(same);
    }

    [Fact]
    public void Find_StopsAtMax_AndEmptyTextFindsNothing()
    {
        Assert.Single(Ids("kip", max: 1));
        Assert.Empty(Ids("   "));
        Assert.Empty(Ids("zzz"));
    }
}
