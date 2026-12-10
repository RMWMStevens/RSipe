using RSipe.Lib.Text;

namespace RSipe.Lib.Tests.Text;

public sealed class TextCutTests
{
    [Fact]
    public void Shorten_TextThatFits_IsKept()
    {
        Assert.Equal("abcde", TextCut.Shorten("abcde", 5));
    }

    [Fact]
    public void Shorten_LongText_CutsToMaxWithAnEllipsis()
    {
        var result = TextCut.Shorten("abcdefghij", 5);

        Assert.Equal("abcd…", result);
    }

    [Fact]
    public void Shorten_CutAfterASpace_DropsTheSpace()
    {
        Assert.Equal("ab…", TextCut.Shorten("ab cdefg", 4));
    }

    [Fact]
    public void Shorten_EmojiAtTheCut_IsNotSplit()
    {
        // The emoji is two UTF-16 units at positions 3 and 4: a cut after 4 units would keep half of it.
        var result = TextCut.Shorten("aaa😀bbbb", 5);

        Assert.Equal("aaa…", result);
        Assert.All(result, character => Assert.False(char.IsSurrogate(character)));
    }
}
