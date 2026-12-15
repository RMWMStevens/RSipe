using System.Text.Json;
using RSipe.Lib.Photos;

namespace RSipe.App.Tests.Support;

/// <summary>
/// The app (login on), the author and another member of the photo API tests, and the check of a refused upload.
/// Each test class starts from it, so every test gets a fresh app.
/// </summary>
public abstract class PhotoApiBase : IAsyncLifetime
{
    protected const string Other = "Other cook";

    protected readonly AppFactory _app = new() { LoginEnabled = true };
    protected HttpClient _author = null!;
    protected HttpClient _other = null!;

    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _author = _app.CreateClientFor(ShareKit.Cook);
        _other = _app.CreateClientFor(Other);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    /// <summary>The names of the files in the photo folder, in order.</summary>
    protected string[] Files() => Directory.Exists(_app.PhotoFolder) ? [.. Directory.GetFiles(_app.PhotoFolder).Select(Path.GetFileName).Order()!] : [];

    protected static async Task AssertRuleAsync(HttpResponseMessage response, PhotoRule rule)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token));
        var rules = body.RootElement.GetProperty("errors").GetProperty("photo").EnumerateArray().Select(item => item.GetString()).ToArray();
        Assert.Equal([rule.ToString()], rules);
    }
}
