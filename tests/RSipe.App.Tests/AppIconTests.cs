using System.Buffers.Binary;
using System.Text.Json;
using System.Text.RegularExpressions;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The app icons: every icon the manifest lists is served as a PNG of the size it says, one of them
/// is maskable, and every icon a page links exists (docs/features/theme.md, "The app icon").
/// </summary>
public sealed partial class AppIconTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Manifest_ListsPngsOfTheSizeItSays_AndOneMaskable()
    {
        var client = factory.CreateClient();
        // Each src resolves against the manifest's own address: a relative one under /app/, an absolute one as it is.
        var manifestAddress = new Uri(factory.Server.BaseAddress, "/app/manifest.webmanifest");
        using var manifest = JsonDocument.Parse(await client.GetStringAsync(manifestAddress, Token));
        var icons = manifest.RootElement.GetProperty("icons").EnumerateArray().ToList();

        Assert.NotEmpty(icons);
        foreach (var icon in icons)
        {
            var source = icon.GetProperty("src").GetString()!;
            var (width, height) = await PngSizeAsync(client, new Uri(manifestAddress, source));

            Assert.Equal($"{width}x{height}", icon.GetProperty("sizes").GetString());
            Assert.Equal("image/png", icon.GetProperty("type").GetString());
        }

        Assert.Contains(icons, icon => icon.TryGetProperty("purpose", out var purpose) && purpose.GetString() == "maskable");
        Assert.Contains(icons, icon => icon.GetProperty("sizes").GetString() == "192x192");
        Assert.Contains(icons, icon => icon.GetProperty("sizes").GetString() == "512x512");
    }

    [Theory]
    [InlineData("/app/", "en-US")]
    [InlineData("/", "en-US")]
    [InlineData("/", "nl-NL")]
    public async Task Page_LinksOnlyIconsThatExist(string path, string acceptLanguage)
    {
        var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.AcceptLanguage.ParseAdd(acceptLanguage);
        var html = await (await client.SendAsync(request, Token)).Content.ReadAsStringAsync(Token);
        var pageBase = new Uri(factory.Server.BaseAddress, path);

        var links = IconLink().Matches(html).Select(match => match.Groups["url"].Value).Distinct().ToList();

        // The favicon and the touch icon are one file; the landing page also shows the logo in its header.
        Assert.NotEmpty(links);
        foreach (var link in links)
        {
            await PngSizeAsync(client, new Uri(pageBase, link));
        }
    }

    // Fetches the URL, expects a PNG, and returns its size from the IHDR chunk (bytes 16 to 23).
    private static async Task<(int Width, int Height)> PngSizeAsync(HttpClient client, Uri url)
    {
        var response = await client.GetAsync(url, Token);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{url} gave {(int)response.StatusCode}");
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync(Token);
        return (BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16)), BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20)));
    }

    [GeneratedRegex(@"(?:src|href)=""(?<url>[^""]*(?:icons|img)/rsipe-[^""]*\.png)""")]
    private static partial Regex IconLink();
}
