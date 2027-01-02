using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

// GET /api/v1/admin/ingredients/{id}/usage: the recipes the admin can open are named, other members' drafts only counted.
public sealed class IngredientUsedInApiTests : IAsyncLifetime
{
    private readonly AppFactory _app = new() { LoginEnabled = true };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _app.MigrateDatabaseAsync(Token);

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task Usage_NamesPublishedAndOwnRecipes_AndNotAnotherMembersDraft()
    {
        var bo = await _app.AddMemberAsync("Bo", "bo@example.com");
        var admin = _app.ClientWithSession(await _app.SignInAsync(AppFactory.AdminEmail));
        var me = await _app.WithDatabaseAsync(database => Task.FromResult(database.Users.Single(user => user.Email == AppFactory.AdminEmail).Id));
        var ingredient = await _app.AddIngredientAsync(null, "test herb");
        var soup = await _app.AddRecipeUsingAsync(bo, "Soup", ingredient, ["Add the test herb."], language: "en");
        var own = await _app.AddRecipeUsingAsync(me, "Bread", ingredient, ["Add the test herb."], published: false);
        await _app.AddRecipeUsingAsync(bo, "Secret", ingredient, ["Add the test herb."], published: false);

        var usage = await admin.UsageAsync(ingredient);

        Assert.Equal(3, usage.Recipes);
        Assert.Equal([(own, "Bread", null), (soup, "Soup", "en")], usage.Named.Select(recipe => (recipe.Id, recipe.Name, recipe.Language)));
    }
}
