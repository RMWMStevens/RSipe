using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using static RSipe.App.Tests.Support.VariationApiKit;

namespace RSipe.App.Tests;

/// <summary>Saving a recipe with variations: they are replaced as a whole, a missing list is refused, and another member can't change them.</summary>
public sealed class VariationSaveApiTests : IAsyncLifetime
{
    private const string Cook = "Test cook";
    private const string OtherCook = "Other cook";

    private readonly AppFactory _factory = new();

    public async ValueTask InitializeAsync() => await _factory.MigrateDatabaseAsync(Token);

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Save_ReplacesTheVariationsAsAWhole()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay(0, Vegan()));
        var changed = Vegan() with { Name = "Plant based", Changes = [new(VariationChangeKind.LeaveOut, 1, null)] };

        var response = await PutAsync(cook, recipe.Id, Satay(recipe.Version, changed));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await GetAsync(cook, recipe.Id);
        var variation = Assert.Single(saved.Variations);
        Assert.Equal("Plant based", variation.Name);
        Assert.Equal(new RecipeVariationChange(VariationChangeKind.LeaveOut, 1, null), Assert.Single(variation.Changes));
        Assert.Equal(2, variation.Steps.Count);
        await _factory.WithDatabaseAsync(async database =>
        {
            // The first variation, its changes and its steps are gone, not kept next to the new one.
            Assert.Equal(1, await database.Set<RSipe.DAL.Entities.Variation>().CountAsync(Token));
            Assert.Equal(1, await database.Set<RSipe.DAL.Entities.VariationChange>().CountAsync(Token));
            Assert.Equal(2, await database.Set<RSipe.DAL.Entities.VariationStep>().CountAsync(Token));
            return 0;
        });
    }

    [Fact]
    public async Task Save_NoVariationsFieldForARecipeWithVariations_IsRefusedAndKeepsThem()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay(0, Vegan()));

        var errors = await ErrorsAsync(await PutAsync(cook, recipe.Id, Satay(recipe.Version) with { Variations = null }));

        Assert.Equal(["Required"], errors["variations"]);
        var kept = await GetAsync(cook, recipe.Id);
        Assert.Equal(recipe.Version, kept.Version);
        Assert.Single(kept.Variations);
    }

    [Fact]
    public async Task Save_WithAnEmptyList_RemovesTheVariations()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay(0, Vegan()));

        Assert.Equal(HttpStatusCode.OK, (await PutAsync(cook, recipe.Id, Satay(recipe.Version, []))).StatusCode);

        Assert.Empty((await GetAsync(cook, recipe.Id)).Variations);
    }

    [Fact]
    public async Task Save_NoVariationsFieldForARecipeWithNone_Saves()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay());

        var response = await PutAsync(cook, recipe.Id, Satay(recipe.Version) with { Variations = null });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Save_BodyWithoutTheVariationsProperty_RefusesItAsRequired()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay(0, Vegan()));
        var body = JsonSerializer.Serialize(Satay(recipe.Version), RSipeJsonContext.Default.RecipeSave);
        var withoutField = JsonSerializer.SerializeToNode(JsonDocument.Parse(body).RootElement)!.AsObject();
        withoutField.Remove("variations");

        var response = await cook.PutAsync(RecipePaths.Recipe(recipe.Id), JsonContent.Create(withoutField), Token);

        Assert.Equal(["Required"], (await ErrorsAsync(response))["variations"]);
    }

    [Fact]
    public async Task Save_OtherMemberOnAPublishedRecipe_LeavesTheVariationsAlone()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay(0, Vegan()));
        await PublishAsync(cook, recipe.Id);

        var response = await PutAsync(_factory.CreateClientFor(OtherCook), recipe.Id, Satay(recipe.Version + 1, Vegan() with { Name = "Mine" }));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("Vegan", Assert.Single((await GetAsync(cook, recipe.Id)).Variations).Name);
    }

    [Fact]
    public async Task Save_StaleVersion_Returns409AndKeepsTheVariations()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay(0, Vegan()));

        var response = await PutAsync(cook, recipe.Id, Satay(recipe.Version - 1, []));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Single((await GetAsync(cook, recipe.Id)).Variations);
    }

    [Fact]
    public async Task Save_BaseLinesAndStepsThatAreSentAgain_KeepTheChangesAtTheirPositions()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay(0, Vegan()));

        // The editor sends the whole recipe, and lines and steps are re-created: the positions in the variation are what count.
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(cook, recipe.Id, Satay(recipe.Version, Vegan()))).StatusCode);

        var saved = await GetAsync(cook, recipe.Id);
        Assert.Equal([0, 3, null], saved.Variations[0].Changes.Select(change => change.FromLine));
    }
}
