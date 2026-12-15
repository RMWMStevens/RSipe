using RSipe.App.Tests.Support;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

// "Fits with swaps" on a card (FitsWithSwaps) and the fits=1 filter of GET /api/v1/recipes, with the seeded catalogue swaps.
public sealed class SwapListTests : IAsyncLifetime
{
    private readonly AppFactory _app = new();
    private HttpClient _mia = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _mia = _app.CreateClientFor("Mia");
        await _app.CreateClientFor("Bas").ListAsync();
        await _mia.ListAsync();
        var bas = await _app.UserIdAsync("Bas");

        // Butter has a seed swap (plant butter), and chocolate sprinkles have none.
        await _app.LabelAsync("roomboter", DietLevel.Vegetarian, Allergens.Milk);
        await _app.LabelAsync("hagelslag", DietLevel.Vegetarian, Allergens.Milk | Allergens.Soybeans);
        await _app.LabelAsync("rijst", DietLevel.Vegan, Allergens.None);
        await _app.AddRecipeAsync(bas, "Buttered rice", "roomboter", "rijst");
        await _app.AddRecipeAsync(bas, "Sprinkle toast", "hagelslag", "roomboter");
        await _app.AddRecipeAsync(bas, "Plain rice", "rijst");
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private async Task<(string Name, bool Breaks, bool Fits)[]> CardsAsync(string query = "") =>
        [.. (await _mia.ListAsync(query)).OrderBy(recipe => recipe.Name, StringComparer.Ordinal).Select(recipe => (recipe.Name, recipe.BreaksRules, recipe.FitsWithSwaps))];

    [Fact]
    public async Task List_ARecipeWhoseBreakingLinesAllHaveASwap_SaysItFitsWithSwaps_AndKeepsTheBreaksMark()
    {
        await _mia.SetRulesAsync(allergens: Allergens.Milk);

        Assert.Equal(
            [("Buttered rice", true, true), ("Plain rice", false, false), ("Sprinkle toast", true, false)],
            await CardsAsync());
    }

    [Fact]
    public async Task Fits_KeepsTheRecipesThatFitWithSwaps_AndLeavesOutThoseWithALineNoSwapFixes()
    {
        await _mia.SetRulesAsync(allergens: Allergens.Milk);

        Assert.Equal(["Buttered rice", "Plain rice"], (await CardsAsync("?fits=1")).Select(card => card.Name));
    }

    [Fact]
    public async Task List_ASwapWhoseNewIngredientHasNoLabels_DoesNotFit()
    {
        await _app.LabelAsync("plantaardige boter", null, null);
        await _mia.SetRulesAsync(diet: DietLevel.Vegan);

        Assert.Contains(("Buttered rice", true, false), await CardsAsync());
        Assert.DoesNotContain("Buttered rice", (await CardsAsync("?fits=1")).Select(card => card.Name));
    }

    [Fact]
    public async Task List_ASwapWhoseNewIngredientBreaksTheRules_DoesNotFit()
    {
        // The member avoids plant butter by name, and it is the only swap of butter.
        await _mia.SetRulesAsync(allergens: Allergens.Milk, avoid: [await _app.IngredientIdAsync("plantaardige boter")]);

        Assert.Contains(("Buttered rice", true, false), await CardsAsync());
    }

    [Fact]
    public async Task List_NoSwaps_IsTheListAsItWas()
    {
        await _app.ClearSwapsAsync();
        await _mia.SetRulesAsync(allergens: Allergens.Milk);

        Assert.All(await CardsAsync(), card => Assert.False(card.Fits));
        Assert.Equal(["Plain rice"], (await CardsAsync("?fits=1")).Select(card => card.Name));
    }

    [Fact]
    public async Task List_AMemberWithNoRules_GetsNoMarks()
    {
        Assert.All(await CardsAsync(), card => Assert.Equal((false, false), (card.Breaks, card.Fits)));
        Assert.Equal(3, (await CardsAsync("?fits=1")).Length);
    }
}
