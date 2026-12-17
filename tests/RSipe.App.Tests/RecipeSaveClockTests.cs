using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using static RSipe.App.Tests.Support.RecipeApiKit;

namespace RSipe.App.Tests;

/// <summary>Create, save and publish stamp their times from the app's clock, so a test clock moves them.</summary>
public sealed class RecipeSaveClockTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";

    private readonly AppFactory _app = new() { LoginEnabled = true };

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        await _app.AddMemberAsync("Mia", Mia);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task CreateSaveAndPublish_StampTheTimesFromTheClock()
    {
        var mia = _app.ClientWithSession(await _app.SignInAsync(Mia));
        var start = _app.Clock.GetUtcNow().UtcDateTime;
        var recipe = await CreateAsync(mia, Satay());
        var created = await TimesAsync(recipe.Id);
        _app.Clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(mia, recipe.Id, Satay(version: 1))).StatusCode);
        var saved = await TimesAsync(recipe.Id);
        _app.Clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(HttpStatusCode.OK, (await PublishAsync(mia, recipe.Id)).StatusCode);
        var published = await TimesAsync(recipe.Id);

        Assert.Equal((start, start, null), created);
        Assert.Equal((start, start.AddHours(1), null), saved);
        Assert.Equal((start, start.AddHours(2), start.AddHours(2)), published);
    }

    private Task<(DateTime Created, DateTime Updated, DateTime? Published)> TimesAsync(int id) =>
        _app.WithDatabaseAsync(async database =>
        {
            var recipe = await database.Recipes.AsNoTracking().SingleAsync(recipe => recipe.Id == id, Token);
            return (recipe.CreatedAt, recipe.UpdatedAt, recipe.PublishedAt);
        });
}
