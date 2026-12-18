using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Hosting;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using RSipe.Lib.Tests.Recipes;
using static RSipe.App.Tests.Support.ContributedVariationApiKit;

namespace RSipe.App.Tests;

/// <summary>The size rule on the server: a body over 1,000,000 bytes is refused with a validation problem, and a body over the server's limit answers 413.</summary>
public sealed class RecipeSizeApiTests : ContributedVariationApiBase
{
    private static async Task<int> CountAsync(HttpClient client) => (await RecipeApiKit.ListAsync(client)).Length;

    [Fact]
    public async Task Create_AtAndOverTheBudget_SavesOnlyAtIt()
    {
        var atBudget = await _ann.PostAsync(RecipePaths.Recipes, JsonContent.Create(SizedRecipes.Recipe(RecipeRules.BodyMax), RSipeJsonContext.Default.RecipeSave), Token);
        Assert.Equal(HttpStatusCode.Created, atBudget.StatusCode);
        var stored = (await atBudget.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
        Assert.Equal(10, stored.Variations.Count);

        var over = await _ann.PostAsync(RecipePaths.Recipes, JsonContent.Create(SizedRecipes.Recipe(RecipeRules.BodyMax + 1), RSipeJsonContext.Default.RecipeSave), Token);

        Assert.Equal(["TooBig"], (await ErrorsAsync(over))["recipe"]);
        Assert.Equal(1, await CountAsync(_ann));
    }

    [Fact]
    public async Task Save_OverTheBudget_Returns400AndKeepsTheRecipe()
    {
        var recipe = await RecipeApiKit.CreateAsync(_ann, Satay());

        var over = await RecipeApiKit.PutAsync(_ann, recipe.Id, SizedRecipes.Recipe(RecipeRules.BodyMax + 1) with { Version = recipe.Version });
        var atBudget = await RecipeApiKit.PutAsync(_ann, recipe.Id, SizedRecipes.Recipe(RecipeRules.BodyMax) with { Version = recipe.Version });

        Assert.Equal(["TooBig"], (await ErrorsAsync(over))["recipe"]);
        Assert.Equal(HttpStatusCode.OK, atBudget.StatusCode);
        Assert.Equal(recipe.Version + 1, (await atBudget.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!.Version);
    }

    [Fact]
    public async Task Save_OverTheBudget_LeavesTheStoredRecipeAsItWas()
    {
        var recipe = await RecipeApiKit.CreateAsync(_ann, Satay());

        await RecipeApiKit.PutAsync(_ann, recipe.Id, SizedRecipes.Recipe(RecipeRules.BodyMax + 1) with { Version = recipe.Version });

        var stored = (await _ann.GetFromJsonAsync(RecipePaths.Recipe(recipe.Id), RSipeJsonContext.Default.RecipeDetails, Token))!;
        Assert.Equal((recipe.Name, recipe.Version, 0), (stored.Name, stored.Version, stored.Variations.Count));
    }

    [Fact]
    public async Task Publish_ADraftSavedAtTheBudgetOnItsTenthVersion_IsNotRefusedForItsSize()
    {
        // Read back from the database, the recipe is the same save with a two-digit version: one byte over the budget.
        var onion = (await RecipeApiKit.IngredientsAsync(_ann)).First(ingredient => ingredient.NameEn == "onion");
        var save = SizedRecipes.Recipe(RecipeRules.BodyMax, onion.Id);
        var recipe = await RecipeApiKit.CreateAsync(_ann, save);
        for (var version = recipe.Version; version < 10; version++)
        {
            Assert.Equal(HttpStatusCode.OK, (await RecipeApiKit.PutAsync(_ann, recipe.Id, save with { Version = version })).StatusCode);
        }

        var published = await RecipeApiKit.PublishAsync(_ann, recipe.Id);

        Assert.Equal(HttpStatusCode.OK, published.StatusCode);
    }

    [Fact]
    public async Task AddAndSaveVariation_OverTheBudget_Return400AndStoreNothing()
    {
        // A contributed variation cannot reach the budget with valid fields (about 670,000 bytes at most, all non-ASCII), so this body also breaks the step rules.
        var recipe = await PublishedSatayAsync();
        // 5,000 over, so that the shorter names below keep it over.
        var big = SizedRecipes.Contributed(RecipeRules.BodyMax + 5_000) with { Version = recipe.Version };
        var added = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));

        var add = await AddAsync(_bo, recipe.Id, big with { Name = "Too much" });
        var save = await SaveAsync(_bo, recipe.Id, added.Id, big with { Name = "Vegan" });

        Assert.Contains("TooBig", (await ErrorsAsync(add))["recipe"]);
        Assert.Contains("TooBig", (await ErrorsAsync(save))["recipe"]);
        var after = await GetAsync(_bo, recipe.Id);
        Assert.Equal("Vegan", Assert.Single(after.ContributedVariations).Variation.Name);
        Assert.Equal(3, Assert.Single(after.ContributedVariations).Variation.Changes.Count);
    }

    [Fact]
    public async Task InvokeAsync_ABodyOverTheServerLimit_Answers413InsteadOfThrowing()
    {
        var context = new DefaultHttpContext();
        var middleware = new BodyTooLargeMiddleware(
            _ => throw new BadHttpRequestException("Request body too large.", StatusCodes.Status413PayloadTooLarge), NullLogger<BodyTooLargeMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status413PayloadTooLarge, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_AnotherBadRequest_PassesThrough()
    {
        var context = new DefaultHttpContext();
        var middleware = new BodyTooLargeMiddleware(
            _ => throw new BadHttpRequestException("Bad.", StatusCodes.Status400BadRequest), NullLogger<BodyTooLargeMiddleware>.Instance);

        await Assert.ThrowsAsync<BadHttpRequestException>(() => middleware.InvokeAsync(context));
    }
}
