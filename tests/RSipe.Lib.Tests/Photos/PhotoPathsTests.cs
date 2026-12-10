using RSipe.Lib.Photos;

namespace RSipe.Lib.Tests.Photos;

public sealed class PhotoPathsTests
{
    [Theory]
    [InlineData("dish", true, PhotoKind.Dish)]
    [InlineData("box", true, PhotoKind.Box)]
    [InlineData("Dish", false, PhotoKind.Dish)]
    [InlineData("", false, PhotoKind.Dish)]
    [InlineData(null, false, PhotoKind.Dish)]
    public void TryParseSegment_OnlyTheTwoKinds(string? segment, bool parsed, PhotoKind kind)
    {
        Assert.Equal(parsed, PhotoPaths.TryParseSegment(segment, out var found));
        Assert.Equal(kind, found);
    }

    [Fact]
    public void Paths_UseTheKindAndTheName()
    {
        Assert.Equal("/api/v1/recipes/7/photos/box", PhotoPaths.Upload(7, PhotoKind.Box));
        Assert.Equal("/api/v1/recipes/7/photos/abc", PhotoPaths.Image(7, "abc"));
        Assert.Equal("/api/v1/recipes/7/photos/abc/small", PhotoPaths.Image(7, "abc", small: true));
        Assert.Equal("/r/code/photo/abc/small", PhotoPaths.Shared("code", "abc", small: true));
    }

    [Theory]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaa", true)]
    [InlineData("a-_Zaaaaaaaaaaaaaaaaaa", true)]
    [InlineData("aaaaaaaaaaaaaaaaaaaaa", false)]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaa", false)]
    [InlineData("aaaaaaaaaaaaaaaaaaa..a", false)]
    [InlineData("aaaaaaaaaaaaaaaaaaaa/a", false)]
    [InlineData(null, false)]
    public void HasNameShape_OnlyBase64UrlOfTheRightLength(string? name, bool expected)
    {
        Assert.Equal(expected, PhotoPaths.HasNameShape(name));
    }
}
