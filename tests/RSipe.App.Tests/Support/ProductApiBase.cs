using System.Net.Http.Headers;
using RSipe.Lib;
using RSipe.Lib.Products;

namespace RSipe.App.Tests.Support;

/// <summary>The app with the fake product source (login on), two members, and the product calls the tests share.</summary>
public abstract class ProductApiBase : IAsyncLifetime
{
    protected const string Other = "Other cook";

    protected readonly FakeProductSource _source = new();
    protected readonly AppFactory _app;
    protected HttpClient _author = null!;
    protected HttpClient _other = null!;

    protected ProductApiBase() => _app = new AppFactory { LoginEnabled = true, ProductSource = _source };

    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _author = _app.CreateClientFor(ShareKit.Cook);
        _other = _app.CreateClientFor(Other);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    protected static Task<HttpResponseMessage> GetProductAsync(HttpClient client, string barcode) =>
        client.GetAsync(new Uri(ProductPaths.Product(barcode), UriKind.Relative), Token);

    protected static async Task<ProductDetails> ReadProductAsync(HttpClient client, string barcode)
    {
        var response = await GetProductAsync(client, barcode);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.ProductDetails, Token))!;
    }

    protected static Task<HttpResponseMessage> SetTimeAsync(HttpClient client, string barcode, int minutes, string? name = null) =>
        client.PutAsync(
            new Uri(ProductPaths.CookingTime(barcode), UriKind.Relative),
            JsonContent.Create(new ProductTimeSave(minutes, name), RSipeJsonContext.Default.ProductTimeSave),
            Token);

    protected static StringContent Text(string body, string contentType = "application/json")
    {
        var content = new StringContent(body);
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return content;
    }
}
