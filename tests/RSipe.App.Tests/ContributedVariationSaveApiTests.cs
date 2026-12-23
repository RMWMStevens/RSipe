using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using static RSipe.App.Tests.Support.ContributedVariationApiKit;

namespace RSipe.App.Tests;

/// <summary>Contributed variations through the API: who may save and remove one, what a delete of the recipe takes with it, and the caller's own list.</summary>
public sealed class ContributedVariationSaveApiTests : ContributedVariationApiBase
{
    [Fact]
    public async Task Save_TheCreator_ReplacesTheVariation()
    {
        var recipe = await PublishedSatayAsync();
        var added = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));
        var edit = new ContributedVariationSave(
            recipe.Version,
            "Tofu satay",
            [new(VariationChangeKind.Replace, 0, Typed("tofu", 300m, Unit.Gram))],
            [new("Mix the tofu with the ketjap manis.", null, true, 0, null)],
            VariationCode.Other);

        var response = await SaveAsync(_bo, recipe.Id, added.Id, edit);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.ContributedVariation, Token))!;
        Assert.Equal(added.Id, saved.Id);
        var change = Assert.Single(saved.Variation.Changes);
        Assert.Equal(300m, change.To!.Amount);
        Assert.Equal("Tofu satay", saved.Variation.Name);
        var count = await _app.WithDatabaseAsync(database => database.Set<RSipe.DAL.Entities.ContributionChange>().CountAsync(Token));
        Assert.Equal(1, count);
    }

    [Fact]
    public async Task Save_AnotherMember_Returns403_AndTheAdminMay()
    {
        var recipe = await PublishedSatayAsync();
        var added = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));

        Assert.Equal(HttpStatusCode.Forbidden, (await SaveAsync(_cy, recipe.Id, added.Id, Vegan(recipe.Version))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SaveAsync(_ann, recipe.Id, added.Id, Vegan(recipe.Version))).StatusCode);
        var byAdmin = await SaveAsync(_admin, recipe.Id, added.Id, Vegan(recipe.Version, "Vegan by admin"));

        Assert.Equal(HttpStatusCode.OK, byAdmin.StatusCode);
        var saved = (await byAdmin.Content.ReadFromJsonAsync(RSipeJsonContext.Default.ContributedVariation, Token))!;
        Assert.Equal("Bo", saved.CreatorName);
    }

    [Fact]
    public async Task Save_OnAnOlderVersion_Returns409_AndAnUnknownVariation404()
    {
        var recipe = await PublishedSatayAsync();
        var added = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));

        Assert.Equal(HttpStatusCode.Conflict, (await SaveAsync(_bo, recipe.Id, added.Id, Vegan(recipe.Version - 1))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SaveAsync(_bo, recipe.Id, added.Id + 100, Vegan(recipe.Version))).StatusCode);
    }

    [Fact]
    public async Task Save_AVariationOfAnotherRecipe_Returns404()
    {
        var recipe = await PublishedSatayAsync();
        var other = await PublishedSatayAsync();
        var added = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));

        var response = await SaveAsync(_bo, other.Id, added.Id, Vegan(other.Version));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Remove_AVariationOfAnotherRecipe_Returns404()
    {
        var recipe = await PublishedSatayAsync();
        var other = await PublishedSatayAsync();
        var added = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));

        var response = await _bo.DeleteAsync(RecipePaths.Variation(other.Id, added.Id), Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Single((await GetAsync(_cy, recipe.Id)).ContributedVariations);
    }

    [Fact]
    public async Task Remove_TheCreatorTheAdminOrTheRecipesAuthor_Returns204_AnyoneElse403()
    {
        var recipe = await PublishedSatayAsync();
        var first = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));
        var second = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version, "Second"));
        var third = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version, "Third"));

        Assert.Equal(HttpStatusCode.Forbidden, (await _cy.DeleteAsync(RecipePaths.Variation(recipe.Id, first.Id), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _bo.DeleteAsync(RecipePaths.Variation(recipe.Id, first.Id), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync(RecipePaths.Variation(recipe.Id, second.Id), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _ann.DeleteAsync(RecipePaths.Variation(recipe.Id, third.Id), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _bo.DeleteAsync(RecipePaths.Variation(recipe.Id, first.Id), Token)).StatusCode);

        Assert.Empty((await GetAsync(_cy, recipe.Id)).ContributedVariations);
        var rows = await _app.WithDatabaseAsync(async database => (
            await database.Set<RSipe.DAL.Entities.ContributionChange>().CountAsync(Token),
            await database.Set<RSipe.DAL.Entities.ContributionStep>().CountAsync(Token)));
        Assert.Equal((0, 0), rows);
    }

    [Fact]
    public async Task Delete_TheRecipe_RemovesItsContributedVariations()
    {
        var recipe = await PublishedSatayAsync();
        await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));

        Assert.Equal(HttpStatusCode.NoContent, (await _ann.DeleteAsync(RecipePaths.Recipe(recipe.Id), Token)).StatusCode);

        var count = await _app.WithDatabaseAsync(database => database.Set<RSipe.DAL.Entities.Contribution>().CountAsync(Token));
        Assert.Equal(0, count);
    }

    [Fact]
    public async Task Delete_TheAdmin_RemovesAnotherMembersPublishedRecipe_ButNotTheirDraft()
    {
        var recipe = await PublishedSatayAsync();
        var created = await _ann.PostAsync(RecipePaths.Recipes, JsonContent.Create(Satay(), RSipeJsonContext.Default.RecipeSave), Token);
        var draft = (await created.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;

        Assert.Equal(HttpStatusCode.Forbidden, (await _bo.DeleteAsync(RecipePaths.Recipe(recipe.Id), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.DeleteAsync(RecipePaths.Recipe(draft.Id), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync(RecipePaths.Recipe(recipe.Id), Token)).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await _ann.GetAsync(RecipePaths.Recipe(recipe.Id), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _ann.GetAsync(RecipePaths.Recipe(draft.Id), Token)).StatusCode);
    }

    [Fact]
    public async Task Mine_ListsTheCallersOwnByRecipeName()
    {
        var recipe = await PublishedSatayAsync();
        var added = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version));
        await AddedAsync(_cy, recipe.Id, Vegan(recipe.Version, "Cy's"));

        var mine = await _bo.GetFromJsonAsync(RecipePaths.MyVariations, RSipeJsonContext.Default.MyVariationArray, Token);

        var item = Assert.Single(mine!);
        Assert.Equal(new MyVariation(added.Id, recipe.Id, "Chicken satay with rice", "Vegan", VariationCode.Vegan, false), item);
    }
}
