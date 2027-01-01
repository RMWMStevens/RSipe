using RSipe.Lib.Import;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Import;

public sealed class IngredientSplitTests
{
    private const int Salt = 1;
    private const int BlackPepper = 2;
    private const int Onion = 3;
    private const int Carrot = 4;
    private const int Nutmeg = 5;
    private const int Mix = 6;

    private static readonly IngredientName[] Catalogue =
    [
        new(Salt, "zout", null, "salt", null),
        new(BlackPepper, "zwarte peper", null, "black pepper", null, ShortNames: "peper;pepper"),
        new(Onion, "ui", "uien", "onion", "onions"),
        new(Carrot, "wortel", "wortels", "carrot", "carrots"),
        new(Nutmeg, "nootmuskaat", null, "nutmeg", null),
        new(Mix, "kaas- en uienmix", null, "cheese and onion mix", null),
    ];

    private static IngredientLineParser Parser => new(Catalogue, new Dictionary<int, int>(), "nl");

    private static IReadOnlyList<ParsedLine> Lines(string line) => Parser.ParseLines(line);

    [Theory]
    [InlineData("zout en peper", new[] { Salt, BlackPepper })]
    [InlineData("Salt and Pepper", new[] { Salt, BlackPepper })]
    [InlineData("salt & pepper", new[] { Salt, BlackPepper })]
    [InlineData("zout+peper", new[] { Salt, BlackPepper })]
    [InlineData("zout, peper", new[] { Salt, BlackPepper })]
    [InlineData("zout, peper en nootmuskaat", new[] { Salt, BlackPepper, Nutmeg })]
    [InlineData("salt, pepper, and nutmeg", new[] { Salt, BlackPepper, Nutmeg })]
    [InlineData("uien en wortels", new[] { Onion, Carrot })]
    [InlineData("zout en cheese and onion mix", new[] { Salt, Mix })]
    public void ParseLines_KnownPartsWithoutAnAmount_GivesALineForEach(string line, int[] ids)
    {
        var lines = Lines(line);

        Assert.Equal(ids, lines.Select(parsed => parsed.Ingredient!.Id));
        Assert.All(lines, parsed => Assert.Equal((null, Unit.None, false), (parsed.Amount, parsed.Unit, parsed.ToCheck)));
    }

    [Theory]
    [InlineData("snufje zout en peper", 1)]
    [InlineData("2 snufjes zout en peper", 2)]
    [InlineData("a pinch of salt and pepper", 1)]
    public void ParseLines_APinch_GivesEachPartThePinch(string line, int pinches)
    {
        var lines = Lines(line);

        Assert.Equal([Salt, BlackPepper], lines.Select(parsed => parsed.Ingredient!.Id));
        Assert.All(lines, parsed => Assert.Equal((pinches, Unit.Pinch), (parsed.Amount, parsed.Unit)));
    }

    [Theory]
    [InlineData("200 g ui en wortel")]
    [InlineData("2 ui en wortel")]
    [InlineData("1 takje zout en peper")]
    [InlineData("200 g ui, wortel")]
    [InlineData("... g ui en wortel")]
    public void ParseLines_AnotherAmount_StaysOneLineToCheck(string line)
    {
        var parsed = Assert.Single(Lines(line));

        Assert.True(parsed.ToCheck);
    }

    [Theory]
    [InlineData("zout of peper")]
    [InlineData("salt or pepper")]
    [InlineData("zout en paneermeel")]
    [InlineData("ui, gesnipperd")]
    [InlineData("kaas- en uienmix")]
    [InlineData("cheese and onion mix")]
    public void ParseLines_NotAllKnownOrAWholeName_StaysOneLine(string line)
    {
        var parsed = Assert.Single(Lines(line));

        Assert.False(parsed.ToCheck);
    }

    [Theory]
    [InlineData("zout naar smaak", "naar smaak")]
    [InlineData("salt to taste", "to taste")]
    [InlineData("zout zo nodig", "zo nodig")]
    [InlineData("Salt as needed.", "as needed")]
    [InlineData("zout, naar smaak", "naar smaak")]
    [InlineData("zout naar smaak (fijn)", "naar smaak, fijn")]
    [InlineData("200 g zout naar smaak", "naar smaak")]
    public void ParseLines_WordsThatGiveTheAmountAtTheEnd_GoIntoTheNote(string line, string note)
    {
        var parsed = Assert.Single(Lines(line));

        Assert.Equal((Salt, note), (parsed.Ingredient?.Id, parsed.Note));
    }

    [Theory]
    [InlineData("zout en peper naar smaak", "naar smaak")]
    [InlineData("peper en zout, naar smaak", "naar smaak")]
    [InlineData("zout en peper, vers gemalen", "vers gemalen")]
    [InlineData("zout en peper (versgemalen)", "versgemalen")]
    public void ParseLines_ASplitLine_CopiesTheNoteToEveryPart(string line, string note)
    {
        var lines = Lines(line);

        Assert.Equal(2, lines.Count);
        Assert.All(lines, parsed => Assert.Equal(note, parsed.Note));
    }

    [Fact]
    public void Build_AJoinedLine_GivesALineForEachPartInItsSection()
    {
        var recipe = new ImportedRecipe("Soep", "", 4, null, null, null, [new ImportedLine("zout en peper", "Smaak")], ["Breng op smaak."]);

        var draft = ImportDraftBuilder.Build(recipe, Catalogue, new Dictionary<int, int>(), "nl");

        Assert.Equal(
            [(Salt, "Smaak"), (BlackPepper, "Smaak")],
            draft.Lines.Select(line => (line.Ingredient!.Id, line.Section!)));
        Assert.Equal(2, draft.Report.Ingredients);
    }
}
