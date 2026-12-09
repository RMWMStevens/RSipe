using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class IngredientMentionsTests
{
    // Invisible characters, named so a reader sees what a test covers.
    private const char CombiningAcute = (char)0x0301;
    private const char SoftHyphen = (char)0x00AD;
    private const char ZeroWidthSpace = (char)0x200B;

    private static readonly CoverageIngredient Onion = CoverageIngredient.Of(new IngredientName(1, "ui", "uien", "onion", "onions"));
    private static readonly CoverageIngredient Garlic = CoverageIngredient.Of(new IngredientName(2, "knoflook", null, "garlic", null));
    private static readonly CoverageIngredient RedOnion = CoverageIngredient.Of(new IngredientName(3, "rode ui", "rode uien", "red onion", "red onions"));
    private static readonly CoverageIngredient Cream = CoverageIngredient.Of(new IngredientName(4, "room", null, "cream", null));
    private static readonly CoverageIngredient Emoji = CoverageIngredient.Of(new IngredientName(5, "🧂", null, null, null));

    private static IReadOnlyList<IngredientMention> Find(string text, params CoverageIngredient[] ingredients) =>
        IngredientMentions.Of(ingredients).Find(text);

    // The text a mention covers, to compare with what the author wrote.
    private static string Covered(string text, IngredientMention mention) => text.Substring(mention.Start, mention.Length);

    [Fact]
    public void Find_GivesTheStartAndLengthInTheOriginalText()
    {
        var text = "Snijd de ui en de knoflook.";

        var mentions = Find(text, Onion, Garlic);

        Assert.Equal([(Onion.Key, "ui"), (Garlic.Key, "knoflook")], mentions.Select(mention => (mention.Key, Covered(text, mention))));
    }

    [Fact]
    public void Find_MentionsStandInTheOrderOfTheText_NotOfTheIngredients()
    {
        var mentions = Find("Garlic first, then onions.", Onion, Garlic);

        Assert.Equal([Garlic.Key, Onion.Key], mentions.Select(mention => mention.Key));
    }

    [Theory]
    [InlineData("Chop the Onions.", "Onions")]
    [InlineData("Snijd de UIEN.", "UIEN")]
    [InlineData("Snijd de ui, en", "ui")]
    [InlineData("Snijd (ui)", "ui")]
    public void Find_CaseAndPunctuationDoNotCount_TheMentionCoversTheWordsAsWritten(string text, string covered)
    {
        var mention = Assert.Single(Find(text, Onion));

        Assert.Equal(covered, Covered(text, mention));
    }

    [Fact]
    public void Find_AccentsAndFoldsDoNotCount_AndPositionsStayInTheOriginalText()
    {
        var cafe = CoverageIngredient.Of(new IngredientName(6, "crème fraîche", null, null, null));
        var strasse = CoverageIngredient.Of(new IngredientName(7, "strasse", null, null, null));
        var text = "Roer de CRÈME FRAÎCHE door de Straße.";

        var mentions = Find(text, cafe, strasse);

        Assert.Equal([(cafe.Key, "CRÈME FRAÎCHE"), (strasse.Key, "Straße")], mentions.Select(mention => (mention.Key, Covered(text, mention))));
    }

    [Fact]
    public void Find_ADecomposedAccent_StaysInsideTheMention()
    {
        var cafe = CoverageIngredient.Of(new IngredientName(6, "café", null, null, null));
        var written = "cafe" + CombiningAcute;
        var text = $"Een {written} en meer";

        var mention = Assert.Single(Find(text, cafe));

        Assert.Equal(written, Covered(text, mention));
    }

    [Fact]
    public void Find_ASoftHyphenAndAZeroWidthSpaceInsideAWord_AreInsideTheMention()
    {
        var written = $"u{SoftHyphen}i{ZeroWidthSpace}";
        var text = $"Snijd de {written} en";

        var mention = Assert.Single(Find(text, Onion));

        Assert.Equal(written, Covered(text, mention));
    }

    [Fact]
    public void Find_SpacesInAPhrase_AreCollapsed_AndTheMentionCoversThemAsWritten()
    {
        var text = "Snijd de rode   ui\nfijn.";

        var mention = Assert.Single(Find(text, RedOnion));

        Assert.Equal("rode   ui", Covered(text, mention));
    }

    [Fact]
    public void Find_ATypographicApostrophe_IsPartOfTheWord()
    {
        var pepper = CoverageIngredient.Of(new IngredientName(8, "paprika", "paprika's", null, null));
        var text = "Snijd de paprika’s.";

        var mention = Assert.Single(Find(text, pepper));

        Assert.Equal("paprika’s", Covered(text, mention));
    }

    [Fact]
    public void Find_OverlappingNames_TheLongestWins()
    {
        var text = "Rode ui en ui.";

        var mentions = Find(text, Onion, RedOnion);

        Assert.Equal([(RedOnion.Key, "Rode ui"), (Onion.Key, "ui")], mentions.Select(mention => (mention.Key, Covered(text, mention))));
    }

    [Theory]
    [InlineData("Uit de oven.")]
    [InlineData("Lente-ui hakken.")]
    [InlineData("Zout uitstrooien.")]
    public void Find_PartOfAnotherWord_IsNoMention(string text)
    {
        Assert.Empty(Find(text, Onion));
    }

    [Fact]
    public void Find_NamesInBothLanguages_BothCount()
    {
        var mentions = Find("Add cream, of room.", Cream);

        Assert.Equal(2, mentions.Count);
    }

    [Fact]
    public void Find_TheSameNameForTwoIngredients_GivesAMentionForEach_AtTheSamePlace()
    {
        var other = CoverageIngredient.Of(new IngredientName(9, "ui", null, null, null));

        var mentions = Find("Snijd de ui.", Onion, other);

        Assert.Equal([Onion.Key, other.Key], mentions.Select(mention => mention.Key));
        Assert.Single(mentions.Select(mention => mention.Start).Distinct());
    }

    [Fact]
    public void Find_AnIngredientWithTheSameNameInBothLanguages_GivesOneMention()
    {
        var broccoli = CoverageIngredient.Of(new IngredientName(10, "broccoli", null, "broccoli", null));

        var mention = Assert.Single(Find("Kook de broccoli.", broccoli));

        Assert.Equal(broccoli.Key, mention.Key);
    }

    [Fact]
    public void Find_NoText_OrNoIngredients_FindsNothing()
    {
        Assert.Empty(Find("", Onion));
        Assert.Empty(Find("Snijd de ui.", []));
    }

    [Fact]
    public void Matchable_LeavesOutAnIngredientWithNoLetterOrDigit_AndCountsAKeyOnce()
    {
        var mentions = IngredientMentions.Of([Onion, Emoji, Garlic, Onion]);

        Assert.Equal([Onion.Key, Garlic.Key], mentions.Matchable);
    }
}
