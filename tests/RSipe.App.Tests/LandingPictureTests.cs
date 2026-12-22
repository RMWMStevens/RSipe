using System.Text;
using System.Text.RegularExpressions;
using RSipe.App.Security;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The reasons and the pictures of the page at <c>/</c>. The pictures are made by <c>tools/landing-pictures/</c>.
/// </summary>
public sealed partial class LandingPictureTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private const int LargestPicture = 70 * 1024;
    private const int LargestPage = 300 * 1024;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/index.html")]
    [InlineData("/index.nl.html")]
    public async Task Page_HasSixReasons(string page)
    {
        var html = await factory.CreateClient().GetStringAsync(new Uri(page, UriKind.Relative), Token);

        var reasons = html[html.IndexOf("<section class=\"reasons\"", StringComparison.Ordinal)..];
        reasons = reasons[..reasons.IndexOf("</section>", StringComparison.Ordinal)];
        Assert.Equal(6, reasons.Split("<li>").Length - 1);
    }

    [Theory]
    [InlineData("/index.html", "en")]
    [InlineData("/index.nl.html", "nl")]
    public async Task Pictures_ExistInThePagesLanguage_WithAnAltTextAndTheirSize(string page, string language)
    {
        var client = factory.CreateClient();
        var html = await client.GetStringAsync(new Uri(page, UriKind.Relative), Token);

        var tags = Image().Matches(html).Select(match => match.Value).Where(tag => tag.Contains("/img/landing/", StringComparison.Ordinal)).ToList();

        Assert.Equal(9, tags.Select(tag => Attribute(tag, "src")).Distinct().Count());
        // A picture that shows twice is fetched once.
        var counted = new HashSet<string>(StringComparer.Ordinal);
        var total = 0;
        foreach (var tag in tags)
        {
            var source = Attribute(tag, "src");
            Assert.EndsWith($".{language}.webp", source, StringComparison.Ordinal);
            Assert.NotEmpty(Attribute(tag, "alt"));
            // Lazy: no picture holds the load event, which starts the app's pre-download.
            Assert.Equal("lazy", Attribute(tag, "loading"));

            var response = await client.GetAsync(new Uri(source, UriKind.Relative), Token);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("image/webp", response.Content.Headers.ContentType?.MediaType);
            Assert.Equal(SecurityHeadersMiddleware.NoIndex, Assert.Single(response.Headers.GetValues("X-Robots-Tag")));
            var picture = await response.Content.ReadAsByteArrayAsync(Token);
            Assert.True(picture.Length <= LargestPicture, $"{source} is {picture.Length} bytes");
            total += counted.Add(source) ? picture.Length : 0;

            var (width, height) = WebpSize(picture);
            Assert.Equal($"{width}x{height}", $"{Attribute(tag, "width")}x{Attribute(tag, "height")}");
        }

        Assert.True(total <= LargestPage, $"The pictures of {page} are {total} bytes together");
    }

    // The canvas size of an extended file (VP8X), or the frame size of a plain lossy one (VP8).
    private static (int Width, int Height) WebpSize(byte[] file)
    {
        var format = Encoding.ASCII.GetString(file, 12, 4);
        if (format == "VP8X")
        {
            return (1 + file[24] + (file[25] << 8) + (file[26] << 16), 1 + file[27] + (file[28] << 8) + (file[29] << 16));
        }

        Assert.Equal("VP8 ", format);
        return ((file[26] | (file[27] << 8)) & 0x3FFF, (file[28] | (file[29] << 8)) & 0x3FFF);
    }

    private static string Attribute(string tag, string name)
    {
        var match = Regex.Match(tag, $" {name}=\"(?<value>[^\"]*)\"");
        Assert.True(match.Success, $"No {name} in {tag}");
        return match.Groups["value"].Value;
    }

    [GeneratedRegex("<img [^>]*>")]
    private static partial Regex Image();
}
