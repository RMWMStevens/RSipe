using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Logging;
using RSipe.App.ClientErrors;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

public sealed class ClientErrorTests
{
    private const string ValidReport =
        """{"kind":"dotnet","message":"Synthetic test error","stack":"at Test()","version":"0.1.0+abc1234","path":"/app/"}""";

    private static readonly Uri Endpoint = new(ClientErrorEndpoints.Path, UriKind.Relative);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ValidReport_Returns204AndLogsErrorInItsOwnCategory()
    {
        var capture = new TelemetryCapture();
        await using var factory = new AppFactory();
        using var app = factory.WithWebHostBuilder(capture.Configure);

        var response = await app.CreateClient().SendAsync(Post(ValidReport), Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var log = await capture.WaitForLogAsync(log => log.CategoryName == ClientErrorEndpoints.LogCategory, Token);
        Assert.Equal(LogLevel.Error, log.LogLevel);
        Assert.Equal("dotnet", AttributeOf(log, "Kind"));
        Assert.Equal("Synthetic test error", AttributeOf(log, "Message"));
        Assert.Equal("at Test()", AttributeOf(log, "Stack"));
        Assert.Equal("0.1.0+abc1234", AttributeOf(log, "Version"));
        Assert.Equal("/app/", AttributeOf(log, "Page"));
    }

    [Theory]
    [InlineData("error")]
    [InlineData("rejection")]
    public async Task EachKind_Returns204(string kind)
    {
        await using var factory = new AppFactory();

        var response = await factory.CreateClient().SendAsync(Post($$"""{"kind":"{{kind}}","message":"Synthetic"}"""), Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task LongFields_AreCut()
    {
        var capture = new TelemetryCapture();
        await using var factory = new AppFactory();
        using var app = factory.WithWebHostBuilder(capture.Configure);
        var body = $$"""
            {"kind":"error","message":"{{new string('m', 1_500)}}","stack":"{{new string('s', 9_000)}}",
             "version":"{{new string('v', 200)}}","path":"{{new string('p', 400)}}"}
            """;

        var response = await app.CreateClient().SendAsync(Post(body), Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var log = await capture.WaitForLogAsync(log => log.CategoryName == ClientErrorEndpoints.LogCategory, Token);
        Assert.Equal(new string('m', ClientErrorEndpoints.MaxMessageLength), AttributeOf(log, "Message"));
        Assert.Equal(new string('s', ClientErrorEndpoints.MaxStackLength), AttributeOf(log, "Stack"));
        Assert.Equal(new string('v', ClientErrorEndpoints.MaxVersionLength), AttributeOf(log, "Version"));
        Assert.Equal(new string('p', ClientErrorEndpoints.MaxPathLength), AttributeOf(log, "Page"));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("""["dotnet","message"]""")]
    [InlineData("""{"kind":"dotnet"}""")]
    [InlineData("""{"kind":"dotnet","message":"  "}""")]
    [InlineData("""{"message":"Synthetic"}""")]
    [InlineData("""{"kind":"other","message":"Synthetic"}""")]
    [InlineData("""{"kind":"start","message":"Synthetic"}""")]
    [InlineData("""{"kind":"dotnet","message":42}""")]
    public async Task MalformedReport_Returns400ProblemDetails(string body)
    {
        await using var factory = new AppFactory();

        var response = await factory.CreateClient().SendAsync(Post(body), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task BodyNotJson_Returns415()
    {
        await using var factory = new AppFactory();
        var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = new StringContent(ValidReport, Encoding.UTF8, "text/plain"),
        };

        var response = await factory.CreateClient().SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    [Fact]
    public async Task BodyOverLimit_Returns413()
    {
        await using var factory = new AppFactory();
        var body = $$"""{"kind":"error","message":"{{new string('m', ClientErrorEndpoints.MaxBodyBytes)}}"}""";

        var response = await factory.CreateClient().SendAsync(Post(body), Token);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    // Without Content-Length the endpoint finds the size by reading.
    [Fact]
    public async Task ChunkedBodyOverLimit_Returns413()
    {
        await using var factory = new AppFactory();
        var body = Encoding.UTF8.GetBytes($$"""{"kind":"error","message":"{{new string('m', ClientErrorEndpoints.MaxBodyBytes)}}"}""");
        var content = new StreamContent(new MemoryStream(body));
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        var request = new HttpRequestMessage(HttpMethod.Post, Endpoint) { Content = content };
        request.Headers.TransferEncodingChunked = true;

        var response = await factory.CreateClient().SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Theory]
    [InlineData("cross-site", HttpStatusCode.Forbidden)]
    [InlineData("same-site", HttpStatusCode.Forbidden)]
    [InlineData("none", HttpStatusCode.Forbidden)]
    [InlineData("same-origin", HttpStatusCode.NoContent)]
    public async Task SecFetchSite_OnlySameOriginPasses(string site, HttpStatusCode expected)
    {
        await using var factory = new AppFactory();
        var request = Post(ValidReport);
        request.Headers.Add("Sec-Fetch-Site", site);

        var response = await factory.CreateClient().SendAsync(request, Token);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task OverLimit_Returns429_ButMalformedStillGets400()
    {
        await using var factory = new AppFactory();
        var client = factory.CreateClient();

        for (var i = 0; i < ClientErrorEndpoints.ReportsPerMinute; i++)
        {
            var accepted = await client.SendAsync(Post(ValidReport), Token);
            Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
        }

        var refused = await client.SendAsync(Post(ValidReport), Token);
        var malformed = await client.SendAsync(Post("""{"kind":"other","message":"Synthetic"}"""), Token);

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
    }

    private static HttpRequestMessage Post(string json) =>
        new(HttpMethod.Post, Endpoint) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static object? AttributeOf(OpenTelemetry.Logs.LogRecord log, string name) =>
        log.Attributes?.FirstOrDefault(attribute => attribute.Key == name).Value;
}
