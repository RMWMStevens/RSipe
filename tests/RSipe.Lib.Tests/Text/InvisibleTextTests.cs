using RSipe.Lib.Text;

namespace RSipe.Lib.Tests.Text;

public sealed class InvisibleTextTests
{
    [Theory]
    // Zero width, word joiner, byte order mark and soft hyphen.
    [InlineData("so\u200Bu\u2060p\uFEFF\u00AD", "soup")]
    // Bidi marks and overrides.
    [InlineData("\u200Esou\u202Ep\u2069", "soup")]
    // Control characters, and the line and paragraph separators.
    [InlineData("s\u0000o\u0007u\u0085p\u2028\u2029", "soup")]
    // Tag characters, outside the basic plane.
    [InlineData("soup\U000E0041\U000E007F", "soup")]
    // A tab keeps the words apart.
    [InlineData("2\teggs", "2 eggs")]
    public void Remove_TakesOutWhatCannotBeSeen(string text, string expected) =>
        Assert.Equal(expected, InvisibleText.Remove(text));

    [Theory]
    [InlineData("Stir.\r\nServe.\n")]
    [InlineData("\U0001F468\u200D\U0001F373 crème brûlée 180 °C ½")]
    [InlineData("")]
    public void Remove_KeepsLineBreaksTheEmojiJoinerAndLetters(string text) =>
        Assert.Equal(text, InvisibleText.Remove(text));

    [Fact]
    public void Remove_Null_IsNull() => Assert.Null(InvisibleText.Remove(null));
}
