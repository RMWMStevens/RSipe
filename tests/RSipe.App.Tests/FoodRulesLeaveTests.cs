using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Accounts;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

// Leaving, on the member's own or through the admin, deletes the food rules and clears the diet and the spice limit.
public sealed class FoodRulesLeaveTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Bas = "bas@example.com";

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _admin = null!;
    private HttpClient _mia = null!;
    private HttpClient _bas = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        await _app.AddMemberAsync("Mia", Mia);
        await _app.AddMemberAsync("Bas", Bas);
        _admin = _app.ClientWithSession(await _app.SignInAsync(AppFactory.AdminEmail));
        _mia = _app.ClientWithSession(await _app.SignInAsync(Mia));
        _bas = _app.ClientWithSession(await _app.SignInAsync(Bas));
        var milk = await _app.IngredientIdAsync("melk");
        var mushrooms = await _app.IngredientIdAsync("champignons");
        await _mia.PutRulesAsync(new FoodRulesSave(DietLevel.Vegan, Allergens.Milk | Allergens.Eggs, [milk], [mushrooms], SpiceMax: RecipeSpice.Mild));
        await _bas.PutRulesAsync(new FoodRulesSave(DietLevel.Vegetarian, Allergens.Gluten, [milk], [], SpiceMax: RecipeSpice.Medium));
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private async Task<int> IdOfAsync(HttpClient client) =>
        (await client.GetFromJsonAsync(AccountPaths.Me, RSipeJsonContext.Default.Me, Token))!.Id;

    [Fact]
    public async Task Leave_DeletesTheRulesAndClearsTheDiet_KeepsTheOthers()
    {
        var miaId = await IdOfAsync(_mia);
        var basId = await IdOfAsync(_bas);

        Assert.Equal(HttpStatusCode.NoContent, (await _mia.DeleteAsync(AccountPaths.Me, Token)).StatusCode);

        await _app.WithDatabaseAsync(async database =>
        {
            Assert.Empty(await database.FoodRules.Where(rule => rule.UserId == miaId).ToListAsync(Token));
            var mia = await database.Users.SingleAsync(user => user.Id == miaId, Token);
            Assert.Equal(((DietLevel?)null, (RecipeSpice?)null), (mia.Diet, mia.SpiceMax));
            // Bas: one avoid ingredient, one allergen.
            Assert.Equal(2, await database.FoodRules.CountAsync(rule => rule.UserId == basId, Token));
            var bas = await database.Users.SingleAsync(user => user.Id == basId, Token);
            Assert.Equal(((DietLevel?)DietLevel.Vegetarian, (RecipeSpice?)RecipeSpice.Medium), (bas.Diet, bas.SpiceMax));
            return 0;
        });
    }

    [Fact]
    public async Task Remove_ByTheAdmin_DeletesTheRulesAndClearsTheDiet()
    {
        var miaId = await IdOfAsync(_mia);

        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync(AccountPaths.Member(miaId), Token)).StatusCode);

        await _app.WithDatabaseAsync(async database =>
        {
            Assert.Empty(await database.FoodRules.Where(rule => rule.UserId == miaId).ToListAsync(Token));
            var mia = await database.Users.SingleAsync(user => user.Id == miaId, Token);
            Assert.Equal(((DietLevel?)null, (RecipeSpice?)null), (mia.Diet, mia.SpiceMax));
            return 0;
        });
    }
}
