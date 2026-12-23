using RSipe.Lib;
using RSipe.Lib.Recipes;
using RSipe.Lib.Translation;
using static RSipe.App.Tests.Support.ContributedVariationApiKit;

namespace RSipe.App.Tests.Support;

/// <summary>
/// The people and the app of the contributed variation API tests: Ann (the author), Bo and Cy (members), and the admin.
/// Each test class starts from it, so every test gets a fresh app. A class that reads translated copies passes its
/// translator, such as <see cref="FakeTranslator"/>.
/// </summary>
public abstract class ContributedVariationApiBase : IAsyncLifetime
{
    protected const string BoEmail = "bo@example.com";

    private const string AnnEmail = "ann@example.com";
    private const string CyEmail = "cy@example.com";

    protected readonly AppFactory _app;
    protected HttpClient _ann = null!;
    protected HttpClient _bo = null!;
    protected HttpClient _cy = null!;
    protected HttpClient _admin = null!;

    protected ContributedVariationApiBase(ITranslator? translator = null) => _app = new AppFactory { LoginEnabled = true, Translator = translator };

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        await _app.AddMemberAsync("Ann", AnnEmail);
        await _app.AddMemberAsync("Bo", BoEmail);
        await _app.AddMemberAsync("Cy", CyEmail);
        _ann = _app.ClientWithSession(await _app.SignInAsync(AnnEmail));
        _bo = _app.ClientWithSession(await _app.SignInAsync(BoEmail));
        _cy = _app.ClientWithSession(await _app.SignInAsync(CyEmail));
        _admin = _app.ClientWithSession(await _app.SignInAsync(AppFactory.AdminEmail));
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    /// <summary>Ann creates the satay recipe and publishes it.</summary>
    protected async Task<RecipeDetails> PublishedSatayAsync()
    {
        var created = await _ann.PostAsync(RecipePaths.Recipes, JsonContent.Create(Satay(), RSipeJsonContext.Default.RecipeSave), Token);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var recipe = (await created.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
        var published = await _ann.PostAsync(RecipePaths.Publish(recipe.Id), content: null, Token);
        Assert.Equal(HttpStatusCode.OK, published.StatusCode);
        return (await published.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
    }
}
