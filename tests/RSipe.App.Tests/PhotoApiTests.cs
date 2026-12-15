using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Photos;
using RSipe.Lib.Recipes;
using RSipe.Lib.Tests.Photos;

namespace RSipe.App.Tests;

// The photo calls: add, replace, remove and read a photo, the dish and box photos, and the list. Who may call and
// what an upload must be are in PhotoUploadApiTests.
public sealed class PhotoApiTests : PhotoApiBase
{
    [Fact]
    public async Task Put_OnYourOwnDraft_StoresBothVersions_AndTheRecipeNamesThePhoto()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author);

        var photo = await _author.AddPhotoAsync(recipe.Id);

        Assert.Equal(PhotoLimits.NameLength, photo.Name.Length);
        Assert.Equal((1600, 1200, 320, 240), (photo.Width, photo.Height, photo.SmallWidth, photo.SmallHeight));
        Assert.Equal([$"{photo.Name}-small.jpg", $"{photo.Name}.jpg"], Files());
        var details = await _author.GetRecipeAsync(recipe.Id);
        Assert.Equal(photo, details.DishPhoto);
        Assert.Null(details.BoxPhoto);
    }

    [Fact]
    public async Task Put_DoesNotChangeTheRecipeVersion_SoTheNextSaveIsNotStale()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author);
        await _author.AddPhotoAsync(recipe.Id);

        Assert.Equal(recipe.Version, (await _author.GetRecipeAsync(recipe.Id)).Version);
        var saved = await _author.PutAsync(RecipePaths.Recipe(recipe.Id), JsonContent.Create(ShareKit.Satay() with { Version = recipe.Version }, RSipeJsonContext.Default.RecipeSave), Token);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
    }

    [Fact]
    public async Task PutAndDelete_RaiseTheContentStampInTheListAndTheRecipe_AndLeaveTheVersionAlone()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        async Task<(int Version, int Stamp)> StateAsync()
        {
            var summary = (await _other.GetFromJsonAsync(RecipePaths.Recipes, RSipeJsonContext.Default.RecipeSummaryArray, Token))!.Single(r => r.Id == recipe.Id);
            var details = await _other.GetRecipeAsync(recipe.Id);
            Assert.Equal((summary.Version, summary.ContentStamp), (details.Version, details.ContentStamp));
            return (summary.Version, summary.ContentStamp);
        }

        Assert.Equal((recipe.Version, 0), await StateAsync());
        await _author.AddPhotoAsync(recipe.Id);
        Assert.Equal((recipe.Version, 1), await StateAsync());
        await _author.AddPhotoAsync(recipe.Id);
        Assert.Equal((recipe.Version, 2), await StateAsync());
        await _author.RemovePhotoAsync(recipe.Id, PhotoKind.Dish);
        Assert.Equal((recipe.Version, 3), await StateAsync());

        // A remove that finds no photo changes nothing, so no device fetches the recipe again for it.
        await _author.RemovePhotoAsync(recipe.Id, PhotoKind.Dish);
        Assert.Equal((recipe.Version, 3), await StateAsync());
    }

    [Fact]
    public async Task Get_ReturnsTheJpegBytes_WithAYearOfPrivateImmutableCache()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author);
        var photo = await _author.AddPhotoAsync(recipe.Id);

        var large = await _author.GetPhotoAsync(recipe.Id, photo.Name);
        var small = await _author.GetPhotoAsync(recipe.Id, photo.Name, small: true);

        Assert.Equal(HttpStatusCode.OK, large.StatusCode);
        Assert.Equal("image/jpeg", large.Content.Headers.ContentType?.MediaType);
        Assert.Equal(PhotoKit.Large(), await large.Content.ReadAsByteArrayAsync(Token));
        Assert.Equal(PhotoKit.Small(), await small.Content.ReadAsByteArrayAsync(Token));
        foreach (var response in new[] { large, small })
        {
            var cache = response.Headers.CacheControl;
            Assert.NotNull(cache);
            Assert.True(cache.Private);
            Assert.Equal(TimeSpan.FromDays(365), cache.MaxAge);
            Assert.Contains(cache.Extensions, extension => extension.Name == "immutable");
        }
    }

    [Fact]
    public async Task Put_ANewPhoto_GetsANewName_AndTheOldNameStopsWorking_ButItsFilesStay()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author);
        var first = await _author.AddPhotoAsync(recipe.Id);

        var second = await _author.AddPhotoAsync(recipe.Id);

        Assert.NotEqual(first.Name, second.Name);
        Assert.Equal(HttpStatusCode.NotFound, (await _author.GetPhotoAsync(recipe.Id, first.Name)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _author.GetPhotoAsync(recipe.Id, second.Name)).StatusCode);
        Assert.Equal(4, Files().Length);
        Assert.Equal(1, await _app.WithDatabaseAsync(database => database.RecipePhotos.CountAsync(Token)));
    }

    [Fact]
    public async Task Delete_RemovesThePhoto_AndLeavesItsFilesForTheSweep()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author);
        var photo = await _author.AddPhotoAsync(recipe.Id);

        var response = await _author.RemovePhotoAsync(recipe.Id, PhotoKind.Dish);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Null((await _author.GetRecipeAsync(recipe.Id)).DishPhoto);
        Assert.Equal(HttpStatusCode.NotFound, (await _author.GetPhotoAsync(recipe.Id, photo.Name)).StatusCode);
        Assert.Equal(2, Files().Length);
        // A recipe without a photo ends the same.
        Assert.Equal(HttpStatusCode.NoContent, (await _author.RemovePhotoAsync(recipe.Id, PhotoKind.Dish)).StatusCode);
    }

    [Fact]
    public async Task Put_DishAndBoxOnAProductRecipe_AreSeparatePhotos()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author, PhotoKit.Product());

        var dish = await _author.AddPhotoAsync(recipe.Id, PhotoKind.Dish);
        var box = await _author.AddPhotoAsync(recipe.Id, PhotoKind.Box);
        await _author.RemovePhotoAsync(recipe.Id, PhotoKind.Dish);

        var details = await _author.GetRecipeAsync(recipe.Id);
        Assert.NotEqual(dish.Name, box.Name);
        Assert.Null(details.DishPhoto);
        Assert.Equal(box, details.BoxPhoto);
    }

    [Fact]
    public async Task Save_WithAnotherSource_RemovesTheBoxPhoto_ButKeepsTheDishPhoto()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author, PhotoKit.Product());
        await _author.AddPhotoAsync(recipe.Id, PhotoKind.Dish);
        var box = await _author.AddPhotoAsync(recipe.Id, PhotoKind.Box);

        var saved = await _author.PutAsync(
            RecipePaths.Recipe(recipe.Id),
            JsonContent.Create(ShareKit.Satay(source: SourceKind.Own) with { Version = recipe.Version }, RSipeJsonContext.Default.RecipeSave),
            Token);

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var details = await _author.GetRecipeAsync(recipe.Id);
        Assert.NotNull(details.DishPhoto);
        Assert.Null(details.BoxPhoto);
        Assert.Equal(HttpStatusCode.NotFound, (await _author.GetPhotoAsync(recipe.Id, box.Name)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _author.PutPhotoAsync(recipe.Id, PhotoKind.Box)).StatusCode);
    }

    [Fact]
    public async Task Save_AsAProduct_KeepsTheBoxPhoto()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author, PhotoKit.Product());
        var box = await _author.AddPhotoAsync(recipe.Id, PhotoKind.Box);

        var saved = await _author.PutAsync(
            RecipePaths.Recipe(recipe.Id),
            JsonContent.Create(PhotoKit.Product() with { Version = recipe.Version }, RSipeJsonContext.Default.RecipeSave),
            Token);

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(box, (await _author.GetRecipeAsync(recipe.Id)).BoxPhoto);
    }

    [Fact]
    public async Task DeleteRecipe_DeletesItsRows_AndLeavesTheFilesForTheSweep()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author, PhotoKit.Product());
        await _author.AddPhotoAsync(recipe.Id, PhotoKind.Dish);
        await _author.AddPhotoAsync(recipe.Id, PhotoKind.Box);

        var deleted = await _author.DeleteAsync(new Uri(RecipePaths.Recipe(recipe.Id), UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(0, await _app.WithDatabaseAsync(database => database.RecipePhotos.CountAsync(Token)));
        Assert.Equal(4, Files().Length);
    }

    [Fact]
    public async Task List_NamesTheBoxPhotoOfAProductRecipe_ElseTheDishPhoto_ElseNothing()
    {
        var plain = await ShareKit.CreatePublishedAsync(_author, ShareKit.Satay("Plain"));
        var withDish = await ShareKit.CreatePublishedAsync(_author, ShareKit.Satay("Dish only"));
        var product = await ShareKit.CreatePublishedAsync(_author, PhotoKit.Product() with { Name = "Product" });
        var productDishOnly = await ShareKit.CreatePublishedAsync(_author, PhotoKit.Product() with { Name = "Product dish only" });
        var dish = await _author.AddPhotoAsync(withDish.Id);
        await _author.AddPhotoAsync(product.Id, PhotoKind.Dish);
        var box = await _author.AddPhotoAsync(product.Id, PhotoKind.Box);
        var productDish = await _author.AddPhotoAsync(productDishOnly.Id, PhotoKind.Dish);

        var list = (await _other.GetFromJsonAsync(RecipePaths.Recipes, RSipeJsonContext.Default.RecipeSummaryArray, Token))!;

        Assert.Null(list.Single(r => r.Id == plain.Id).PhotoName);
        Assert.Equal(dish.Name, list.Single(r => r.Id == withDish.Id).PhotoName);
        Assert.Equal(box.Name, list.Single(r => r.Id == product.Id).PhotoName);
        Assert.Equal(productDish.Name, list.Single(r => r.Id == productDishOnly.Id).PhotoName);
    }

    [Fact]
    public async Task List_GivesTheDishPhotoNameAndSize_AlsoForAProductRecipeWithABoxPhoto_ElseNothing()
    {
        var plain = await ShareKit.CreatePublishedAsync(_author, ShareKit.Satay("Plain"));
        var product = await ShareKit.CreatePublishedAsync(_author, PhotoKit.Product() with { Name = "Product" });
        var dish = await _author.AddPhotoAsync(product.Id, PhotoKind.Dish);
        await _author.AddPhotoAsync(product.Id, PhotoKind.Box);

        var list = (await _other.GetFromJsonAsync(RecipePaths.Recipes, RSipeJsonContext.Default.RecipeSummaryArray, Token))!;

        var listed = list.Single(r => r.Id == product.Id);
        Assert.Equal(dish.Name, listed.DishPhotoName);
        Assert.Equal((dish.Width, dish.Height), (listed.DishPhotoWidth, listed.DishPhotoHeight));
        Assert.NotEqual(listed.PhotoName, listed.DishPhotoName);
        var none = list.Single(r => r.Id == plain.Id);
        Assert.Null(none.DishPhotoName);
        Assert.Equal((0, 0), (none.DishPhotoWidth, none.DishPhotoHeight));
    }
}
