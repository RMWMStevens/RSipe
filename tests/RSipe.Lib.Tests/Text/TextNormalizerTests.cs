using RSipe.Lib.Text;

namespace RSipe.Lib.Tests.Text;

public sealed class TextNormalizerTests
{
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
}
