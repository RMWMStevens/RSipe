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

    private static int[] Ids(string query) =>
        IngredientMatch.Find(Catalogue, query, Label, out _).Select(i => i.Id).ToArray();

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
    public void Find_ASearchWord_FindsItsIngredient_AfterEveryNameMatch()
    {
        IngredientName[] catalogue =
        [
            new(1, "roomboter", null, "butter", null, ShortNames: "boter;pinda"),
            new(2, "pindakaas", null, "peanut butter", null),
            new(3, "aardnoten", null, "peanuts", null, ShortNames: "pinda's;pinda"),
            new(4, "satésaus", null, "satay sauce", null, ShortNames: "saus van pinda"),
        ];

        var found = IngredientMatch.Find(catalogue, "pinda", Label, out var same);

        // The name that starts with the word first, then the same search words (the shorter label first), then the one that holds it.
        Assert.Equal([2, 3, 1, 4], found.Select(ingredient => ingredient.Id));
        // A search word is no name: the member can still add "pinda" as a new ingredient.
        Assert.False(same);
    }

    [Fact]
    public void Find_TheSameNameComesFirst_AndIsReported()
    {
        var found = IngredientMatch.Find(Catalogue, "tomato", Label, out var same);

        Assert.True(same);
        // Both have the same name; labels of the same length sort by their text.
        Assert.Equal([6, 5], found.Select(i => i.Id));
    }

    [Fact]
    public void Find_NoSameName_ReportsIt()
    {
        IngredientMatch.Find(Catalogue, "toma", Label, out var same);

        Assert.False(same);
    }

    [Fact]
    public void Find_StopsAtTheSuggestionLimit_AndEmptyTextFindsNothing()
    {
        IngredientName[] many = [.. Enumerable.Range(10, IngredientMatch.Suggestions + 2).Select(id => new IngredientName(id, $"kaas {id}", null, null, null))];

        Assert.Equal(IngredientMatch.Suggestions, IngredientMatch.Find(many, "kaas", Label, out _).Count);
        Assert.Empty(Ids("   "));
        Assert.Empty(Ids("zzz"));
    }
}
