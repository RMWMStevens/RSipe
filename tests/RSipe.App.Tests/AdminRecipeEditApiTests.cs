using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Accounts;
using RSipe.Lib.Photos;
using RSipe.Lib.Recipes;
using static RSipe.App.Tests.Support.RecipeApiKit;

namespace RSipe.App.Tests;

// The admin changes another member's published recipe: the save, the photos and the older versions.
public sealed class AdminRecipeEditApiTests : RecipeHistoryApiBase
{
    [Fact]
    public async Task Save_OfAnothersPublishedRecipe_KeepsItsAuthor_AndAVersionEachTime()
    {
        var admin = await AdminAsync();
        var recipe = await PublishedAsync();

        await AdminSaveAsync(admin, recipe.Id, Satay() with { Name = "Satay" });
        var saved = await AdminSaveAsync(admin, recipe.Id, Satay() with { Name = "Satay sauce" });

        Assert.Equal(("Satay sauce", "Mia", false), (saved.Name, saved.AuthorName, saved.IsMine));
        Assert.True((await GetAsync(_mia, recipe.Id)).IsMine);
        // Both saves are within the pause of the history, in which the author's own save keeps no version.
        Assert.Equal(2, (await HistoryAsync(recipe.Id)).Length);
    }

    [Fact]
    public async Task Photos_OfAnothersPublishedRecipe_AreAddedAndRemoved()
    {
        var admin = await AdminAsync();
        var recipe = await PublishedAsync();

        var photo = await admin.AddPhotoAsync(recipe.Id);
        Assert.Equal(photo, (await GetAsync(_mia, recipe.Id)).DishPhoto);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.RemovePhotoAsync(recipe.Id, PhotoKind.Dish)).StatusCode);
        Assert.Null((await GetAsync(_mia, recipe.Id)).DishPhoto);
    }

    [Fact]
    public async Task Save_OfAnothersDraft_IsNotFound()
    {
        var admin = await AdminAsync();
        var draft = await CreateAsync(_mia, Satay());

        Assert.Equal(HttpStatusCode.NotFound, (await PutAsync(admin, draft.Id, Satay(draft.Version) with { Name = "Satay" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutPhotoAsync(draft.Id, PhotoKind.Dish)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.RemovePhotoAsync(draft.Id, PhotoKind.Dish)).StatusCode);
        Assert.Equal(draft.Name, (await GetAsync(_mia, draft.Id)).Name);
    }

    [Fact]
    public async Task History_OfAFormerMembersRecipe_IsReadAndRestored()
    {
        var admin = await AdminAsync();
        var recipe = await PublishedAsync();
        // Leaving deletes the member's versions, so the admin's own save makes the one to restore.
        Assert.Equal(HttpStatusCode.NoContent, (await _mia.DeleteAsync(AccountPaths.Me, Token)).StatusCode);
        await AdminSaveAsync(admin, recipe.Id, Satay() with { Name = "Satay" });

        var history = (await admin.GetFromJsonAsync(RecipePaths.History(recipe.Id), RSipeJsonContext.Default.RecipeRevisionList, Token))!;
        var version = Assert.Single(history.Revisions);
        var read = (await admin.GetFromJsonAsync(RecipePaths.Revision(recipe.Id, version.Id), RSipeJsonContext.Default.RecipeRevisionDetails, Token))!;
        Assert.Equal(recipe.Name, read.Recipe.Name);

        var response = await PostRestoreAsync(admin, recipe.Id, version.Id, read.Version);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(recipe.Name, (await GetAsync(admin, recipe.Id)).Name);
    }

    private async Task<HttpClient> AdminAsync() => _app.ClientWithSession(await _app.SignInAsync(AppFactory.AdminEmail));

    private async Task<RecipeDetails> PublishedAsync()
    {
        var recipe = await CreateAsync(_mia, Satay());
        Assert.Equal(HttpStatusCode.OK, (await PublishAsync(_mia, recipe.Id)).StatusCode);
        return await GetAsync(_mia, recipe.Id);
    }

    private static async Task<RecipeDetails> AdminSaveAsync(HttpClient admin, int id, RecipeSave save)
    {
        var response = await PutAsync(admin, id, save with { Version = (await GetAsync(admin, id)).Version });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
    }
}
