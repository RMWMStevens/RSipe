using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RSipe.App.Tests.Support;
using RSipe.Lib.Products;
using RSipe.Providers.OpenFoodFacts;

namespace RSipe.App.Tests;

// The Open Food Facts source against fake answers: the v2 product call, bad answers, the limits, and the photo download.
public sealed class OpenFoodFactsSourceTests
{
    private const string Found =
        """{"code":"5412345678908","status":1,"product":{"product_name":"Basmati rice","brands":"Knorr,Unilever","allergens_tags":["en:gluten","en:sesame-seeds","en:gluten"],"image_front_url":"https://images.openfoodfacts.org/front.400.jpg","image_front_small_url":"https://images.openfoodfacts.org/front.200.jpg"}}""";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static OpenFoodFactsSource Source(Func<HttpRequestMessage, HttpResponseMessage> answer, OpenFoodFactsOptions? options = null, List<HttpRequestMessage>? seen = null) =>
        new(
            new HttpClient(new FakeHandler(request =>
            {
                seen?.Add(request);
                return answer(request);
            })),
            Options.Create(options ?? new OpenFoodFactsOptions()),
            NullLogger<OpenFoodFactsSource>.Instance);

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task Lookup_ConnectionBreaksWhileTheBodyIsRead_IsUnavailable_NotAnException()
    {
        var source = Source(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new BreakingStream()) });

        var lookup = await source.LookupAsync("5412345678908", Token);

        Assert.Equal(ProductLookupStatus.Unavailable, lookup.Status);
    }

    // Gives a few bytes, then fails as a dropped connection does.
    private sealed class BreakingStream : Stream
    {
        private bool _gave;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_gave)
                throw new IOException("The connection was closed.");

            _gave = true;
            buffer.Span[0] = (byte)'{';
            return ValueTask.FromResult(1);
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    [Fact]
    public async Task Lookup_FoundBox_GivesNameFirstBrandAllergensWithoutDuplicatesAndTheImages()
    {
        var seen = new List<HttpRequestMessage>();
        var source = Source(_ => Json(Found), seen: seen);

        var lookup = await source.LookupAsync("5412345678908", Token);

        Assert.Equal(ProductLookupStatus.Found, lookup.Status);
        var product = lookup.Product!;
        Assert.Equal(("Basmati rice", "Knorr"), (product.Name, product.Brand));
        Assert.Equal(["gluten", "sesame seeds"], product.Allergens);
        Assert.True(product.HasPhoto);
        var request = Assert.Single(seen);
        Assert.Equal("https://world.openfoodfacts.org/api/v2/product/5412345678908.json?fields=product_name,brands,allergens_tags,image_front_url,image_front_small_url", request.RequestUri!.ToString());
    }

    [Theory]
    [InlineData("""{"status":0,"status_verbose":"product not found"}""", HttpStatusCode.OK)]
    [InlineData("""{"status":0}""", HttpStatusCode.NotFound)]
    [InlineData("{}", HttpStatusCode.NotFound)]
    public async Task Lookup_UnknownBox_IsNotFound(string body, HttpStatusCode status)
    {
        var lookup = await Source(_ => Json(body, status)).LookupAsync("5412345678908", Token);

        Assert.Equal(ProductLookupStatus.NotFound, lookup.Status);
    }

    [Theory]
    [InlineData("not json", HttpStatusCode.OK)]
    [InlineData("[]", HttpStatusCode.OK)]
    [InlineData("""{"status":"1","product":{}}""", HttpStatusCode.OK)]
    [InlineData("""{"status":1}""", HttpStatusCode.OK)]
    [InlineData("""{"status":1,"product":[]}""", HttpStatusCode.OK)]
    [InlineData("", HttpStatusCode.OK)]
    [InlineData("{}", HttpStatusCode.InternalServerError)]
    [InlineData("{}", HttpStatusCode.TooManyRequests)]
    [InlineData("{}", HttpStatusCode.Redirect)]
    public async Task Lookup_BadAnswerOrFailure_IsUnavailable(string body, HttpStatusCode status)
    {
        var lookup = await Source(_ => Json(body, status)).LookupAsync("5412345678908", Token);

        Assert.Equal(ProductLookupStatus.Unavailable, lookup.Status);
        Assert.Null(lookup.Product);
    }

    [Fact]
    public async Task Lookup_FieldsOfTheWrongType_AreLeftOut_AndTextIsCleaned()
    {
        var body = """{"status":1,"product":{"product_name":5,"brands":"  \n ","allergens_tags":["en:milk",7,null,"x"],"image_front_url":["a"]}}""";

        var product = (await Source(_ => Json(body)).LookupAsync("5412345678908", Token)).Product!;

        Assert.Null(product.Name);
        Assert.Null(product.Brand);
        Assert.Equal(["milk", "x"], product.Allergens);
        Assert.False(product.HasPhoto);
    }

    [Fact]
    public async Task Lookup_LongTextAndManyAllergens_AreCut()
    {
        var tags = string.Join(",", Enumerable.Range(0, 30).Select(index => $"\"en:allergen-{index}\""));
        var body = $$$"""{"status":1,"product":{"product_name":"{{{new string('x', 500)}}}\u0007bell","allergens_tags":[{{{tags}}}]}}""";

        var product = (await Source(_ => Json(body)).LookupAsync("5412345678908", Token)).Product!;

        Assert.Equal(120, product.Name!.Length);
        Assert.Equal(ProductRules.AllergensMax, product.Allergens.Count);
    }

    [Fact]
    public async Task Lookup_AnswerOverTheLimit_IsUnavailable()
    {
        var body = $$$"""{"status":1,"product":{"product_name":"{{{new string('x', OpenFoodFactsSource.AnswerMaxBytes)}}}"}}""";

        var lookup = await Source(_ => Json(body)).LookupAsync("5412345678908", Token);

        Assert.Equal(ProductLookupStatus.Unavailable, lookup.Status);
    }

    [Fact]
    public async Task Lookup_NoAnswerInTime_IsUnavailable()
    {
        var source = new OpenFoodFactsSource(
            new HttpClient(new FakeHandler(_ => throw new InvalidOperationException("not used"), hang: true)),
            Options.Create(new OpenFoodFactsOptions { TimeoutSeconds = 1 }),
            NullLogger<OpenFoodFactsSource>.Instance);

        var lookup = await source.LookupAsync("5412345678908", Token);

        Assert.Equal(ProductLookupStatus.Unavailable, lookup.Status);
    }

    [Fact]
    public async Task Lookup_ConnectionFails_IsUnavailable()
    {
        var lookup = await Source(_ => throw new HttpRequestException("down")).LookupAsync("5412345678908", Token);

        Assert.Equal(ProductLookupStatus.Unavailable, lookup.Status);
    }

    [Theory]
    [InlineData("https://images.openfoodfacts.org/front.jpg", true)]
    [InlineData("https://IMAGES.openfoodfacts.org/images/products/541/front.400.jpg", true)]
    [InlineData("http://images.openfoodfacts.org/front.jpg", false)]
    [InlineData("https://images.openfoodfacts.org.evil.example/front.jpg", false)]
    [InlineData("https://evil.example/front.jpg", false)]
    [InlineData("https://user@images.openfoodfacts.org/front.jpg", false)]
    [InlineData("https://images.openfoodfacts.org:8443/front.jpg", false)]
    [InlineData("https://images.openfoodfacts.org/front.jpg?x=1", false)]
    [InlineData("https://127.0.0.1/front.jpg", false)]
    [InlineData("//images.openfoodfacts.org/front.jpg", false)]
    [InlineData("front.jpg", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsImageAddress_OnlyHttpsOnTheImageHost(string? address, bool expected) =>
        Assert.Equal(expected, OpenFoodFactsSource.IsImageAddress(address, "images.openfoodfacts.org", out _));

    [Fact]
    public async Task DownloadPhoto_FromTheImageHost_GivesBothVersions_WithRedirectsOff()
    {
        var seen = new List<HttpRequestMessage>();
        var source = Source(request => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Encoding.ASCII.GetBytes(request.RequestUri!.AbsolutePath)) }, seen: seen);
        var info = new ProductInfo("x", null, [], "https://images.openfoodfacts.org/large.jpg", "https://images.openfoodfacts.org/small.jpg");

        var photo = await source.DownloadPhotoAsync(info, Token);

        Assert.Equal("/large.jpg", Encoding.ASCII.GetString(photo!.Large));
        Assert.Equal("/small.jpg", Encoding.ASCII.GetString(photo.Small));
        Assert.Equal(["images.openfoodfacts.org", "images.openfoodfacts.org"], seen.Select(request => request.RequestUri!.Host));
    }

    [Theory]
    [InlineData("https://evil.example/large.jpg", "https://images.openfoodfacts.org/small.jpg")]
    [InlineData("https://images.openfoodfacts.org/large.jpg", "http://images.openfoodfacts.org/small.jpg")]
    [InlineData(null, "https://images.openfoodfacts.org/small.jpg")]
    public async Task DownloadPhoto_AddressOffTheImageHost_IsNotCalled(string? large, string? small)
    {
        var seen = new List<HttpRequestMessage>();
        var source = Source(_ => new HttpResponseMessage(HttpStatusCode.OK), seen: seen);

        var photo = await source.DownloadPhotoAsync(new ProductInfo("x", null, [], large, small), Token);

        Assert.Null(photo);
        Assert.Empty(seen);
    }

    [Fact]
    public async Task DownloadPhoto_FileOverTheLimit_Or404_GivesNull()
    {
        var info = new ProductInfo("x", null, [], "https://images.openfoodfacts.org/large.jpg", "https://images.openfoodfacts.org/small.jpg");
        var tooBig = Source(request => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[request.RequestUri!.AbsolutePath.Contains("small", StringComparison.Ordinal) ? 130 * 1024 : 10]) });
        var missing = Source(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        Assert.Null(await tooBig.DownloadPhotoAsync(info, Token));
        Assert.Null(await missing.DownloadPhotoAsync(info, Token));
    }

    [Fact]
    public void Registration_SendsTheRSipeUserAgent()
    {
        var services = new ServiceCollection().AddLogging().AddOpenFoodFacts(new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();

        var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(IProductSource));

        Assert.Equal("RSipe/1.0 (+https://rsipe.com)", client.DefaultRequestHeaders.UserAgent.ToString());
        Assert.IsType<OpenFoodFactsSource>(provider.GetRequiredService<IProductSource>());
    }

    [Fact]
    public async Task Lookup_ThroughTheRegisteredClient_WritesNoBarcodeToTheLogs()
    {
        var logs = new LogCapture();
        var services = new ServiceCollection().AddLogging(builder => builder.SetMinimumLevel(LogLevel.Trace).AddProvider(logs));
        services.AddOpenFoodFacts(new ConfigurationBuilder().Build());
        services.AddHttpClient<IProductSource, OpenFoodFactsSource>().ConfigurePrimaryHttpMessageHandler(() => new FakeHandler(_ => Json(Found)));
        using var provider = services.BuildServiceProvider();

        var lookup = await provider.GetRequiredService<IProductSource>().LookupAsync("5412345678908", Token);

        Assert.Equal(ProductLookupStatus.Found, lookup.Status);
        Assert.DoesNotContain(logs.Lines, line => line.Contains("5412345678908", StringComparison.Ordinal));
    }

    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> answer, bool hang = false) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (hang)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return answer(request);
        }
    }
}
