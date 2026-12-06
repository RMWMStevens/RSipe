using RSipe.Lib.Versioning;

namespace RSipe.Lib.Tests.Versioning;

public sealed class AppVersionTests
{
    [Fact]
    public void Shorten_FullSha_KeepsSevenCharacters()
    {
        var version = AppVersion.Shorten("0.1.0+0123456789abcdef0123456789abcdef01234567");

        Assert.Equal("0.1.0+0123456", version);
    }

    [Theory]
    [InlineData("0.1.0+abc1234")]
    [InlineData("0.1.0+abc")]
    public void Shorten_ShortSha_ReturnsUnchanged(string informationalVersion)
    {
        var version = AppVersion.Shorten(informationalVersion);

        Assert.Equal(informationalVersion, version);
    }

    [Fact]
    public void Shorten_NoSha_ReturnsUnchanged()
    {
        var version = AppVersion.Shorten("0.1.0");

        Assert.Equal("0.1.0", version);
    }

    [Fact]
    public void Of_ThisAssembly_ReturnsVersionWithShortSha()
    {
        var version = AppVersion.Of(typeof(AppVersion).Assembly);

        Assert.Matches(@"^\d+\.\d+\.\d+(\+[0-9a-f]{7})?$", version);
    }
}
