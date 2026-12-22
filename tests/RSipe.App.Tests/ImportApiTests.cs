using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RSipe.App.Import;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Import;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

public sealed class ImportApiTests : IAsyncLifetime
{
    private const string Cook = "Test cook";

    private readonly AppFactory _factory = new();
    private PageServer _server = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _factory.MigrateDatabaseAsync(Token);
        _server = await PageServer.StartAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _server.DisposeAsync();
        await _factory.DisposeAsync();
    }

    // The factory's app with loopback allowed, so the server of the test can be reached.
    private WebApplicationFactory<Program> WithLoopback(TelemetryCapture? capture = null) =>
        _factory.WithWebHostBuilder(builder =>
        {
            capture?.Configure(builder);
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<AddressCheck>();
                services.AddSingleton<AddressCheck>((address, _) => IPAddress.IsLoopback(address) || PublicAddress.IsPublic(address));
            });
        });

    private static StringContent Link(string url) =>
        new(JsonSerializer.Serialize(new LinkImportRequest(url), RSipeJsonContext.Default.LinkImportRequest), Encoding.UTF8, "application/json");

    [Fact]
    public async Task Link_WithoutASignedInMember_Gives401()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsync(ImportPaths.Link, Link(_server.BaseAddress + "/recipe"), Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(_server.Requests);
    }

    [Fact]
    public async Task Link_PageWithARecipe_ReturnsTheRecipe()
    {
        await using var factory = WithLoopback();
        using var client = factory.CreateClientFor(Cook);

        var response = await client.PostAsync(ImportPaths.Link, Link(_server.BaseAddress + "/recipe"), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var answer = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.LinkImportAnswer, Token))!;
        Assert.Equal("Synthetic soup", answer.Recipe!.Name);
        Assert.Equal(["2 cups plain flour", "1 ui"], answer.Recipe.Ingredients.Select(line => line.Text));
    }

    [Fact]
    public async Task Link_PageWithABrokenCharacterEscape_AnswersThatItHasNoRecipe()
    {
        await using var factory = WithLoopback();
        using var client = factory.CreateClientFor(Cook);

        var response = await client.PostAsync(ImportPaths.Link, Link(_server.BaseAddress + "/broken-escape"), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var answer = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.LinkImportAnswer, Token))!;
        Assert.Equal((null, LinkImportReason.NoRecipe), (answer.Recipe, answer.Reason));
    }

    [Fact]
    public async Task Link_ToTheServerItself_IsRefusedWithItsOwnReason_AndNothingIsFetched()
    {
        using var client = _factory.CreateClientFor(Cook);

        var response = await client.PostAsync(ImportPaths.Link, Link(_server.BaseAddress + "/recipe"), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var answer = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.LinkImportAnswer, Token))!;
        Assert.Equal(LinkImportReason.NotAllowed, answer.Reason);
        Assert.Empty(_server.Requests);
    }

    [Theory]
    [InlineData("http://10.0.0.1/")]
    [InlineData("http://169.254.169.254/latest/meta-data/")]
    [InlineData("http://[::1]/")]
    public async Task Link_ToAnAddressInsideANetwork_IsRefused(string url)
    {
        using var client = _factory.CreateClientFor(Cook);

        var response = await client.PostAsync(ImportPaths.Link, Link(url), Token);

        var answer = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.LinkImportAnswer, Token))!;
        Assert.Equal(LinkImportReason.NotAllowed, answer.Reason);
    }

    [Fact]
    public async Task Link_FtpAddress_IsBadLink()
    {
        using var client = _factory.CreateClientFor(Cook);

        var response = await client.PostAsync(ImportPaths.Link, Link("ftp://example.com/recipe"), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(LinkImportReason.BadLink, (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.LinkImportAnswer, Token))!.Reason);
    }

    [Fact]
    public async Task Link_ABodyThatIsNotJson_Gives415_AndNotLinkJson_Gives400()
    {
        using var client = _factory.CreateClientFor(Cook);

        var form = await client.PostAsync(ImportPaths.Link, new StringContent("url=http://example.com", Encoding.UTF8, "application/x-www-form-urlencoded"), Token);
        var broken = await client.PostAsync(ImportPaths.Link, new StringContent("{ not json", Encoding.UTF8, "application/json"), Token);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, form.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, broken.StatusCode);
    }

    [Fact]
    public async Task Link_AMemberGetsThirtyImportsAnHour_ThenAn429WithRetryAfter()
    {
        using var client = _factory.CreateClientFor(Cook);
        using var other = _factory.CreateClientFor("Other cook");

        for (var count = 0; count < ImportEndpoints.LinksPerHour; count++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync(ImportPaths.Link, Link("ftp://example.com"), Token)).StatusCode);
        }

        var over = await client.PostAsync(ImportPaths.Link, Link("ftp://example.com"), Token);
        var another = await other.PostAsync(ImportPaths.Link, Link("ftp://example.com"), Token);

        Assert.Equal(HttpStatusCode.TooManyRequests, over.StatusCode);
        Assert.True(int.Parse(over.Headers.GetValues("Retry-After").Single(), System.Globalization.CultureInfo.InvariantCulture) > 0);
        Assert.Equal(HttpStatusCode.BadRequest, another.StatusCode);
    }

    [Fact]
    public async Task Link_Telemetry_HoldsTheSchemeAndTheHostButNeverThePathOrTheQuery()
    {
        var capture = new TelemetryCapture();
        await using var factory = WithLoopback(capture);
        using var client = factory.CreateClientFor(Cook);

        var response = await client.PostAsync(ImportPaths.Link, Link(_server.BaseAddress + "/recipe?token=secret"), Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var span = await capture.WaitForSpanAsync(span => span.Source.Name == LinkImporter.SourceName, Token);
        Assert.Equal("http", span.GetTagItem("url.scheme"));
        Assert.Equal("127.0.0.1", span.GetTagItem("server.address"));
        var log = await capture.WaitForLogAsync(record => record.FormattedMessage?.StartsWith("Import link", StringComparison.Ordinal) == true, Token);
        Assert.Equal("Import link Done for host 127.0.0.1", log.FormattedMessage);

        var everything = string.Join('\n', capture.Spans.Snapshot().Select(item => string.Join(' ', item.TagObjects.Select(tag => $"{tag.Key}={tag.Value}"))))
            + string.Join('\n', capture.Logs.Snapshot().Select(record => record.FormattedMessage));
        Assert.DoesNotContain("secret", everything, StringComparison.Ordinal);
        Assert.DoesNotContain("/recipe?", everything, StringComparison.Ordinal);
        // The span is live while the site is called, but the site gets no trace id of the app.
        Assert.Contains("traceparent=False", _server.Requests.Single(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task GramsPerCup_ListsTheSeededIngredients_ForAMember()
    {
        using var client = _factory.CreateClientFor(Cook);

        var response = await client.GetAsync(ImportPaths.GramsPerCup, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var values = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.GramsPerCupArray, Token))!;
        Assert.Equal(GramsPerCupSeedCount, values.Length);
        var flour = await _factory.WithDatabaseAsync(async database =>
            await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.FirstAsync(database.Ingredients, ingredient => ingredient.NameEn == "plain flour", Token));
        Assert.Contains(new GramsPerCup(flour.Id, 120), values);
    }

    [Fact]
    public async Task GramsPerCup_WithoutASignedInMember_Gives401()
    {
        using var client = _factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(ImportPaths.GramsPerCup, Token)).StatusCode);
    }

    // Import adds no unit: a save that names a cup is refused, so the unit list stays metric.
    [Fact]
    public async Task Save_WithAnImperialUnit_Gives400()
    {
        using var client = _factory.CreateClientFor(Cook);
        const string Body = """
            {"name":"X","description":null,"types":"Dinner","yieldAmount":2,"yieldUnit":"People","readyInMinutes":null,"stepLayout":"OneList",
             "sourceKind":"Own","sourceName":null,"sourceBrand":null,"sourceLink":null,"version":0,
             "ingredients":[{"amount":1,"unit":"Cup","ingredientId":null,"newIngredientName":"flour","newIngredientLanguage":"en","section":null,"note":null,"dontScale":false}],
             "steps":[]}
            """;

        // The same body with a metric unit is saved, so only the unit makes the 400.
        var metric = await client.PostAsync(RecipePaths.Recipes, new StringContent(Body.Replace("\"Cup\"", "\"Gram\"", StringComparison.Ordinal), Encoding.UTF8, "application/json"), Token);
        var response = await client.PostAsync(RecipePaths.Recipes, new StringContent(Body, Encoding.UTF8, "application/json"), Token);

        Assert.Equal(HttpStatusCode.Created, metric.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain(Enum.GetNames<Unit>(), name => name is "Cup" or "Ounce" or "Pound" or "FluidOunce");
    }

    private static int GramsPerCupSeedCount =>
        RSipe.DAL.Seed.GramsPerCupSeed.Read(RSipe.DAL.Seed.GramsPerCupSeed.First).Count + RSipe.DAL.Seed.GramsPerCupSeed.Read(RSipe.DAL.Seed.GramsPerCupSeed.Dutch).Count;
}
