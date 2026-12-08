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

    [Fact]
    public void Normalize_SameNameTypedTwoWays_GivesSameResult()
    {
        Assert.Equal(TextNormalizer.Normalize("Crème fraîche"), TextNormalizer.Normalize("creme FRAICHE"));
    }
}
