using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

// The mark on a card (BreaksRules) and the "Fits my food rules" filter (fits=1) of GET /api/v1/recipes.
public sealed class FoodRulesListTests : IAsyncLifetime
{
    private readonly AppFactory _app = new();
    private HttpClient _mia = null!;
    private int _miaId;
    private int _basId;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        // These tests are about the recipes as written: the swaps have their own tests (SwapListTests).
        await _app.ClearSwapsAsync();
        _mia = _app.CreateClientFor("Mia");
        // The first call of a Development user adds the user.
        await _app.CreateClientFor("Bas").ListAsync();
        await _mia.ListAsync();
        _miaId = await _app.UserIdAsync("Mia");
        _basId = await _app.UserIdAsync("Bas");

        // Labels the tests rely on: milk and egg are vegetarian with an allergen, chicken is meat, rice and mushrooms are vegan,
        // and the onion has no labels at all.
        await _app.LabelAsync("melk", DietLevel.Vegetarian, Allergens.Milk);
        await _app.LabelAsync("ei", DietLevel.Vegetarian, Allergens.Eggs);
        await _app.LabelAsync("kipfilet", DietLevel.Meat, Allergens.None);
        await _app.LabelAsync("rijst", DietLevel.Vegan, Allergens.None);
        await _app.LabelAsync("champignons", DietLevel.Vegan, Allergens.None);
        await _app.LabelAsync("ui", null, null);
        await _app.AddRecipeAsync(_basId, "Rice pudding", "melk", "rijst");
        await _app.AddRecipeAsync(_basId, "Omelette", "ei", "champignons");
        await _app.AddRecipeAsync(_basId, "Chicken rice", "kipfilet", "rijst");
        await _app.AddRecipeAsync(_basId, "Plain rice", "rijst");
        await _app.AddRecipeAsync(_basId, "Onion rice", "ui", "rijst");
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private async Task<string[]> BreakingAsync(string query = "") =>
        [.. (await _mia.ListAsync(query)).Where(recipe => recipe.BreaksRules).Select(recipe => recipe.Name).Order(StringComparer.Ordinal)];

    private async Task<string[]> NamesAsync(string query) =>
        [.. (await _mia.ListAsync(query)).Select(recipe => recipe.Name).Order(StringComparer.Ordinal)];

    [Fact]
    public async Task ListAsync_ANoRulesMember_GetsNoMark_AndFitsChangesNothing()
    {
        Assert.Empty(await BreakingAsync());
        Assert.Equal(5, (await NamesAsync("?fits=1")).Length);
    }

    [Fact]
    public async Task ListAsync_AvoidedIngredient_MarksTheRecipesThatUseIt()
    {
        await _mia.SetRulesAsync(avoid: [await _app.IngredientIdAsync("champignons")]);

        Assert.Equal(["Omelette"], await BreakingAsync());
    }

    [Fact]
    public async Task ListAsync_AvoidedAllergen_MarksTheRecipesWithAKnownLabelOfIt()
    {
        await _mia.SetRulesAsync(allergens: Allergens.Milk | Allergens.Eggs);

        Assert.Equal(["Omelette", "Rice pudding"], await BreakingAsync());
    }

    [Fact]
    public async Task ListAsync_Diet_MarksTheRecipesWithAKnownIngredientTheDietDoesNotAllow()
    {
        await _mia.SetRulesAsync(diet: DietLevel.Vegetarian);
        Assert.Equal(["Chicken rice"], await BreakingAsync());

        await _mia.SetRulesAsync(diet: DietLevel.Vegan);
        Assert.Equal(["Chicken rice", "Omelette", "Rice pudding"], await BreakingAsync());
    }

    [Fact]
    public async Task ListAsync_AnIngredientWithoutLabels_MarksNothing_AndTheFilterKeepsItsRecipe()
    {
        await _mia.SetRulesAsync(diet: DietLevel.Vegan, allergens: Allergens.Milk);

        Assert.DoesNotContain("Onion rice", await BreakingAsync());
        Assert.Contains("Onion rice", await NamesAsync("?fits=1"));
    }

    [Fact]
    public async Task ListAsync_DislikedIngredient_IsNoMarkAndNoFilter()
    {
        await _mia.SetRulesAsync(dislike: [await _app.IngredientIdAsync("champignons")]);

        Assert.Empty(await BreakingAsync());
        Assert.Equal(5, (await NamesAsync("?fits=1")).Length);
    }

    [Fact]
    public async Task ListAsync_Fits_LeavesOutTheRecipesThatBreakTheRules()
    {
        await _mia.SetRulesAsync(diet: DietLevel.Vegan);

        Assert.Equal(["Onion rice", "Plain rice"], await NamesAsync("?fits=1"));
        Assert.Equal(5, (await NamesAsync("?fits=0")).Length);
        Assert.Equal(5, (await NamesAsync("")).Length);
    }

    [Fact]
    public async Task ListAsync_Fits_WorksWithTheOtherFilters()
    {
        await _mia.SetRulesAsync(allergens: Allergens.Milk);
        var rice = await _app.IngredientIdAsync("rijst");

        Assert.Equal(["Chicken rice", "Onion rice", "Plain rice"], await NamesAsync($"?fits=1&with={rice}"));
        Assert.Equal(["Plain rice"], await NamesAsync($"?fits=1&with={rice}&q=plain"));
    }

    [Fact]
    public async Task ListAsync_TheRulesAreTheCallersOwn()
    {
        await _mia.SetRulesAsync(diet: DietLevel.Vegan);
        var bas = _app.CreateClientFor("Bas");

        Assert.DoesNotContain(await bas.ListAsync(), recipe => recipe.BreaksRules);
        Assert.Equal(5, (await bas.ListAsync("?fits=1")).Length);
    }

    [Fact]
    public async Task ListAsync_ARecipeThatOpensInAFittingVariation_KeepsTheBreaksFlag_AndSaysItFitsWithAVariation()
    {
        // The chicken recipe has a vegan variation that leaves the chicken out: as written it still breaks the rules.
        var chicken = (await _mia.ListAsync()).Single(recipe => recipe.Name == "Chicken rice").Id;
        await _app.WithDatabaseAsync(async database =>
        {
            var variation = new Variation { RecipeId = chicken, Position = 0, Name = "Vegan", Code = VariationCode.Vegan };
            variation.Changes.Add(new VariationChange { Position = 0, Kind = VariationChangeKind.LeaveOut, FromLine = 0 });
            database.Set<Variation>().Add(variation);
            await database.SaveChangesAsync(Token);
            return 0;
        });

        await _mia.SetRulesAsync(diet: DietLevel.Vegan);

        Assert.Contains("Chicken rice", await BreakingAsync());
        Assert.True((await _mia.ListAsync()).Single(recipe => recipe.Name == "Chicken rice").FitsWithVariation);
        Assert.Contains("Chicken rice", await NamesAsync("?fits=1"));
    }

    [Fact]
    public async Task ListAsync_AnOwnDraft_GetsTheMarkToo()
    {
        var chickenId = await _app.IngredientIdAsync("kipfilet");
        await _app.WithDatabaseAsync(async database =>
        {
            var recipe = new Recipe { AuthorId = _miaId, Name = "Draft chicken", NameNormalized = "draft chicken", YieldAmount = 2, Version = 1, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
            recipe.Ingredients.Add(new RecipeIngredient { IngredientId = chickenId, Position = 0 });
            database.Recipes.Add(recipe);
            await database.SaveChangesAsync(Token);
            return 0;
        });
        await _mia.SetRulesAsync(diet: DietLevel.Vegetarian);

        Assert.Contains("Draft chicken", await BreakingAsync());
    }
}
