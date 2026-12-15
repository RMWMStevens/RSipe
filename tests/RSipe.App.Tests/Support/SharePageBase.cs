using RSipe.Lib.Recipes;
using RSipe.Lib.Sharing;

namespace RSipe.App.Tests.Support;

/// <summary>
/// The app, the author, and the recipe with its share link of the share page tests. Each test class starts from it,
/// so every test gets a fresh app.
/// </summary>
public abstract class SharePageBase : IAsyncLifetime
{
    protected readonly AppFactory _app = new();
    protected HttpClient _author = null!;
    protected RecipeDetails _recipe = null!;
    protected ShareLinkInfo _link = null!;

    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _author = _app.CreateClientFor(ShareKit.Cook);
        _recipe = await ShareKit.CreatePublishedAsync(_author);
        _link = await _author.MakeLinkAsync(_recipe.Id);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    protected async Task<string> PageAsync(string? language = null) =>
        await _app.Visitor(language).GetStringAsync(new Uri(ShareKit.PathOf(_link), UriKind.Relative), Token);
}
