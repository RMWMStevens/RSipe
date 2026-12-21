using RSipe.Lib.Text;

namespace RSipe.Lib.Tests.Text;

public sealed class GapsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("a.b")]
    [InlineData("e.l.")]
    [InlineData("ca.. 5")]
    public void HasGap_TextWithoutAGap_IsFalse(string? text) =>
        Assert.False(Gaps.HasGap(text));

    [Theory]
    [InlineData("...")]
    [InlineData("....")]
    [InlineData("…")]
    [InlineData("thick... then")]
    public void HasGap_ThreeDotsOrMoreOrTheEllipsis_IsTrue(string text) =>
        Assert.True(Gaps.HasGap(text));
}
