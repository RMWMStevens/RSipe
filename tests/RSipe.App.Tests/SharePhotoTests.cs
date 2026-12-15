using RSipe.App.Sharing;
using RSipe.App.Tests.Support;
using RSipe.Lib.Photos;

namespace RSipe.App.Tests;

// The shared page's photos at /r/{code}/photo/…: what the page shows, and who may fetch an image.
public sealed class SharePhotoTests : IAsyncLifetime
{
    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _author = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _author = _app.CreateClientFor(ShareKit.Cook);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private Task<HttpResponseMessage> GetAsync(string path) => _app.NewClient().GetAsync(path, Token);

    private static string Absolute(string path) => "http://localhost" + path;

    [Fact]
    public async Task Page_WithADishPhoto_ShowsItOnTop_AndPreviewsIt()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        var photo = await _author.AddPhotoAsync(recipe.Id);
        var link = await _author.MakeLinkAsync(recipe.Id);
        var code = ShareKit.CodeOf(link);

        var html = await (await GetAsync(ShareKit.PathOf(link))).Content.ReadAsStringAsync(Token);

        Assert.Contains($"<img class=\"share-photo\" src=\"/r/{code}/photo/{photo.Name}\" width=\"1600\" height=\"1200\" alt=\"\">", html, StringComparison.Ordinal);
        Assert.Equal(Absolute($"/r/{code}/photo/{photo.Name}"), ShareKit.Meta(html, "og:image"));
        Assert.Equal("summary_large_image", ShareKit.Meta(html, "twitter:card"));
        Assert.DoesNotContain("source-photo", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_WithoutPhotos_PreviewsTheAppIcon()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        var link = await _author.MakeLinkAsync(recipe.Id);

        var html = await (await GetAsync(ShareKit.PathOf(link))).Content.ReadAsStringAsync(Token);

        Assert.Equal(Absolute("/app/icons/rsipe-logo-512.png"), ShareKit.Meta(html, "og:image"));
        Assert.Equal("summary", ShareKit.Meta(html, "twitter:card"));
        Assert.DoesNotContain("share-photo", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_WithABoxPhotoOnly_ShowsItOnTop_AndPreviewsIt_WithoutRepeatingItByTheBadge()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author, PhotoKit.Product());
        var box = await _author.AddPhotoAsync(recipe.Id, PhotoKind.Box);
        var link = await _author.MakeLinkAsync(recipe.Id);
        var code = ShareKit.CodeOf(link);

        var html = await (await GetAsync(ShareKit.PathOf(link))).Content.ReadAsStringAsync(Token);

        Assert.Contains($"<img class=\"share-photo\" src=\"/r/{code}/photo/{box.Name}\"", html, StringComparison.Ordinal);
        Assert.Equal(Absolute($"/r/{code}/photo/{box.Name}"), ShareKit.Meta(html, "og:image"));
        Assert.DoesNotContain("source-photo", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_WithBothPhotos_ShowsTheDishOnTop_AndTheSmallBoxByTheBadge()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author, PhotoKit.Product());
        var dish = await _author.AddPhotoAsync(recipe.Id, PhotoKind.Dish);
        var box = await _author.AddPhotoAsync(recipe.Id, PhotoKind.Box);
        var link = await _author.MakeLinkAsync(recipe.Id);
        var code = ShareKit.CodeOf(link);

        var html = await (await GetAsync(ShareKit.PathOf(link))).Content.ReadAsStringAsync(Token);

        Assert.Contains($"<img class=\"share-photo\" src=\"/r/{code}/photo/{dish.Name}\"", html, StringComparison.Ordinal);
        Assert.Contains($"<img class=\"source-photo\" src=\"/r/{code}/photo/{box.Name}/small\" width=\"320\" height=\"240\" alt=\"\">", html, StringComparison.Ordinal);
        Assert.Equal(Absolute($"/r/{code}/photo/{dish.Name}"), ShareKit.Meta(html, "og:image"));

        // As on the recipe page: the title, the dish photo, the badge, the box photo.
        var order = new[] { "<h1>", "class=\"share-photo\"", "class=\"source-badge\"", "class=\"source-photo\"" }
            .Select(marker => html.IndexOf(marker, StringComparison.Ordinal)).ToArray();
        Assert.All(order, index => Assert.True(index >= 0));
        Assert.Equal(order.Order(), order);
    }

    [Fact]
    public async Task Photo_IsServedWithThePageHeaders_ToAVisitorWithNoAccount()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        var photo = await _author.AddPhotoAsync(recipe.Id);
        var code = ShareKit.CodeOf(await _author.MakeLinkAsync(recipe.Id));

        var large = await _app.Visitor().GetAsync($"/r/{code}/photo/{photo.Name}", Token);
        var small = await _app.Visitor().GetAsync($"/r/{code}/photo/{photo.Name}/small", Token);

        Assert.Equal(HttpStatusCode.OK, large.StatusCode);
        Assert.Equal("image/jpeg", large.Content.Headers.ContentType?.MediaType);
        Assert.Equal("no-store", large.Headers.CacheControl?.ToString());
        Assert.Equal("noindex", Assert.Single(large.Headers.GetValues("X-Robots-Tag")));
        Assert.Equal(PhotoKit.Large(), await large.Content.ReadAsByteArrayAsync(Token));
        Assert.Equal(PhotoKit.Small(), await small.Content.ReadAsByteArrayAsync(Token));
    }

    [Fact]
    public async Task Photo_ForAStoppedOrRenewedLink_Or_AReplacedPhoto_Gets404()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        var photo = await _author.AddPhotoAsync(recipe.Id);
        var oldCode = ShareKit.CodeOf(await _author.MakeLinkAsync(recipe.Id));
        var newCode = ShareKit.CodeOf(await ShareKit.ReadLinkAsync(await _author.RenewShareAsync(recipe.Id)));

        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync($"/r/{oldCode}/photo/{photo.Name}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await GetAsync($"/r/{newCode}/photo/{photo.Name}")).StatusCode);

        var replaced = await _author.AddPhotoAsync(recipe.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync($"/r/{newCode}/photo/{photo.Name}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await GetAsync($"/r/{newCode}/photo/{replaced.Name}")).StatusCode);

        await _author.StopShareAsync(recipe.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync($"/r/{newCode}/photo/{replaced.Name}")).StatusCode);
    }

    [Fact]
    public async Task Photo_OfAnotherRecipe_Or_ABadName_Gets404()
    {
        var first = await ShareKit.CreatePublishedAsync(_author);
        var second = await ShareKit.CreatePublishedAsync(_author);
        var photo = await _author.AddPhotoAsync(first.Id);
        var secondCode = ShareKit.CodeOf(await _author.MakeLinkAsync(second.Id));

        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync($"/r/{secondCode}/photo/{photo.Name}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync($"/r/{secondCode}/photo/short")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync($"/r/{new string('x', 22)}/photo/{photo.Name}")).StatusCode);
    }

    [Fact]
    public async Task Photo_AnswersHead_LikeThePage()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        var photo = await _author.AddPhotoAsync(recipe.Id);
        var code = ShareKit.CodeOf(await _author.MakeLinkAsync(recipe.Id));

        var response = await _app.NewClient().SendAsync(new HttpRequestMessage(HttpMethod.Head, $"/r/{code}/photo/{photo.Name}"), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Photos_CountAgainstTheClientsHourlyLimit_Like_ThePage()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        var photo = await _author.AddPhotoAsync(recipe.Id);
        var code = ShareKit.CodeOf(await _author.MakeLinkAsync(recipe.Id));
        var client = _app.NewClient("198.51.100.30");
        for (var i = 0; i < ShareOrchestrator.PagesPerHour; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/r/{code}/photo/{photo.Name}", Token)).StatusCode);
        }

        var refused = await client.GetAsync($"/r/{code}/photo/{photo.Name}", Token);

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Equal("no-store", refused.Headers.CacheControl?.ToString());
        Assert.NotEmpty(refused.Headers.GetValues("Retry-After"));
        // The page itself is over the same limit.
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync($"/r/{code}", Token)).StatusCode);

        _app.Clock.Advance(TimeSpan.FromHours(1) + TimeSpan.FromSeconds(1));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/r/{code}/photo/{photo.Name}", Token)).StatusCode);
    }

    [Fact]
    public async Task UnknownPhotoRequests_CountAsMisses_AndNothingIsLoggedWithTheCodeOrTheName()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        var photo = await _author.AddPhotoAsync(recipe.Id);
        var code = ShareKit.CodeOf(await _author.MakeLinkAsync(recipe.Id));
        var client = _app.NewClient("198.51.100.40");
        for (var i = 0; i < ShareOrchestrator.MissesPerHour; i++)
        {
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/r/{code}/photo/{new string('z', 22)}", Token)).StatusCode);
        }

        var refused = await client.GetAsync($"/r/{code}/photo/{photo.Name}", Token);

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        var lines = _app.Logs.Lines;
        Assert.Contains(lines, line => line.Contains("Share photo: unknown or stopped code, or no such photo", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("Share photo: limit reached", StringComparison.Ordinal));
        foreach (var secret in new[] { code, photo.Name, new string('z', 22), "/photo/" })
        {
            Assert.DoesNotContain(lines, line => line.Contains(secret, StringComparison.Ordinal));
        }
    }
}
