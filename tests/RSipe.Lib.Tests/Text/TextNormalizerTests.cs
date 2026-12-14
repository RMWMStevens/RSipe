using RSipe.Lib.Text;

namespace RSipe.Lib.Tests.Text;

public sealed class TextNormalizerTests
{
    // Named, so a reader sees which invisible character a test uses.
    private const char ZeroWidthSpace = (char)0x200B;

    [Theory]
    [InlineData("  Crème   Fraîche ", "creme fraiche")]
    [InlineData("PAPRIKA", "paprika")]
    [InlineData("Jalapeño", "jalapeno")]
    [InlineData("Ĳsbergsla", "ijsbergsla")]
    [InlineData("Œuf\tbrouillé", "oeuf brouille")]
    [InlineData("Straße", "strasse")]
    [InlineData("crème brûlée", "creme brulee")]
    [InlineData("", "")]
    [InlineData("   ", "")]
    public void Normalize_FoldsCaseAccentsAndSpaces(string text, string expected)
    {
        Assert.Equal(expected, TextNormalizer.Normalize(text));
    }

    [Fact]
    public void OrderByName_OrdersByTheNormalizedNameThenById()
    {
        (int Id, string Name)[] people = [(5, "Bob"), (4, "anna"), (3, "\u00c9mile"), (2, "bob"), (1, "Zo\u00eb")];

        var ordered = people.OrderByName(person => person.Name, person => person.Id).Select(person => person.Id);

        // "E with an accent, mile" sorts as "emile", after "bob" and before "zoe"; the two "bob" names are told apart by id.
        Assert.Equal([4, 2, 5, 3, 1], ordered);
    }

    [Theory]
    [InlineData("Cre\u0300me bru\u0302le\u0301e", "creme brulee")]
    [InlineData("jalapen\u0303o", "jalapeno")]
    [InlineData("ki\u200Bp", "kip")]
    [InlineData("cu\u00ADrry", "curry")]
    [InlineData("\uFEFFkip", "kip")]
    [InlineData("kip\u00A0 curry", "kip curry")]
    public void Normalize_DropsCombiningAccentsAndInvisibleCharacters(string text, string expected)
    {
        Assert.Equal(expected, TextNormalizer.Normalize(text));
    }

    [Fact]
    public void Normalize_KeepsTheMarksOfOtherScripts()
    {
        // Hindi "ki": the vowel sign U+093F is part of the letter, not an accent.
        Assert.Equal("\u0915\u093F", TextNormalizer.Normalize("\u0915\u093F"));
    }

    [Fact]
    public void Normalize_SameNameTypedTwoWays_GivesSameResult()
    {
        Assert.Equal(TextNormalizer.Normalize("Crème fraîche"), TextNormalizer.Normalize("creme FRAICHE"));
    }

    [Theory]
    [InlineData("  Crème   Fraîche ", new[] { 2, 3, 4, 5, 6, 7, 10, 11, 12, 13, 14, 15, 16 })]
    [InlineData("Straße", new[] { 0, 1, 2, 3, 4, 4, 5 })]
    [InlineData("", new int[0])]
    public void Normalize_GivesTheOriginalIndexOfEachCharacter(string text, int[] expected)
    {
        var origins = new List<int> { 99 };

        var normalized = TextNormalizer.Normalize(text, origins);

        Assert.Equal(normalized.Length, origins.Count);
        Assert.Equal(expected, origins);
        Assert.Equal(TextNormalizer.Normalize(text), normalized);
    }

    [Fact]
    public void Normalize_ADroppedCharacter_HasNoIndex()
    {
        var origins = new List<int> { 99 };

        var normalized = TextNormalizer.Normalize("ki" + ZeroWidthSpace + "p", origins);

        Assert.Equal("kip", normalized);
        Assert.Equal([0, 1, 3], origins);
        Assert.Equal(normalized.Length, origins.Count);
    }
}
