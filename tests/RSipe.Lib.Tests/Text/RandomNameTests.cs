using RSipe.Lib.Text;

namespace RSipe.Lib.Tests.Text;

public sealed class RandomNameTests
{
    [Fact]
    public void New_IsA22CharacterBase64UrlName_NotRepeated()
    {
        var names = Enumerable.Range(0, 50).Select(_ => RandomName.New()).ToArray();

        Assert.All(names, name => Assert.True(RandomName.HasShape(name)));
        Assert.Equal(50, names.Distinct().Count());
    }

    [Theory]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaa", true)]
    [InlineData("a-_Zaaaaaaaaaaaaaaaaaa", true)]
    [InlineData("aaaaaaaaaaaaaaaaaaaaa", false)]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaa", false)]
    [InlineData("aaaaaaaaaaaaaaaaaaa..a", false)]
    [InlineData("aaaaaaaaaaaaaaaaaaaa/a", false)]
    [InlineData(null, false)]
    public void HasShape_OnlyBase64UrlOfTheRightLength(string? name, bool expected)
    {
        Assert.Equal(expected, RandomName.HasShape(name));
    }
}
