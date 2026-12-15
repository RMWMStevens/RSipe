using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Photos;
using RSipe.App.Tests.Support;
using RSipe.DAL;
using RSipe.Lib;
using RSipe.Lib.Photos;
using RSipe.Lib.Recipes;
using RSipe.Lib.Tests.Photos;

namespace RSipe.App.Tests;

// The photo calls: who may add, replace, remove and read a photo, what an upload must be, and what it leaves on disk.
public sealed class PhotoApiTests : IAsyncLifetime
{
    private const string Other = "Other cook";

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _author = null!;
    private HttpClient _other = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _author = _app.CreateClientFor(ShareKit.Cook);
        _other = _app.CreateClientFor(Other);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private string[] Files() => Directory.Exists(_app.PhotoFolder) ? [.. Directory.GetFiles(_app.PhotoFolder).Select(Path.GetFileName).Order()!] : [];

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
    public async Task Sweep_DeletesAReplacedPhoto30DaysLater_AndKeepsThePhotoARowNames()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author);
        var replaced = await _author.AddPhotoAsync(recipe.Id);
        var current = await _author.AddPhotoAsync(recipe.Id);
        var sweep = _app.Services.GetRequiredService<PhotoSweepService>();

        await sweep.SweepOnceAsync(Token);
        Assert.Equal(4, Files().Count(name => name.EndsWith(".jpg", StringComparison.Ordinal)));

        _app.Clock.Advance(TimeSpan.FromDays(29));
        await sweep.SweepOnceAsync(Token);
        Assert.Equal(4, Files().Count(name => name.EndsWith(".jpg", StringComparison.Ordinal)));

        _app.Clock.Advance(TimeSpan.FromDays(2));
        await sweep.SweepOnceAsync(Token);
        Assert.DoesNotContain($"{replaced.Name}.jpg", Files());
        Assert.DoesNotContain($"{replaced.Name}-small.jpg", Files());
        Assert.Contains($"{current.Name}.jpg", Files());
        Assert.Contains($"{current.Name}-small.jpg", Files());
    }

    [Fact]
    public async Task Sweep_WhenNoRowExistsButFilesDo_KeepsTheFiles()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author);
        var photo = await _author.AddPhotoAsync(recipe.Id);
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<RSipeDbContext>();
            await database.RecipePhotos.ExecuteDeleteAsync(Token);
        }

        var sweep = _app.Services.GetRequiredService<PhotoSweepService>();
        await sweep.SweepOnceAsync(Token);
        _app.Clock.Advance(TimeSpan.FromDays(31));
        await sweep.SweepOnceAsync(Token);

        Assert.Equal([$"{photo.Name}-small.jpg", $"{photo.Name}.jpg"], Files());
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
    public async Task Put_BoxPhotoOnARecipeThatIsNotAProduct_Gets400_AndStoresNothing()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author);

        var response = await _author.PutPhotoAsync(recipe.Id, PhotoKind.Box);

        await AssertRuleAsync(response, PhotoRule.NeedsProduct);
        Assert.Empty(Files());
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
    public async Task Calls_ByAnotherMember_FollowTheRecipeRights()
    {
        var draft = await ShareKit.CreateDraftAsync(_author);
        var published = await ShareKit.CreatePublishedAsync(_author);
        var draftPhoto = await _author.AddPhotoAsync(draft.Id);
        var publishedPhoto = await _author.AddPhotoAsync(published.Id);

        // Someone else's draft: not found, for every call.
        Assert.Equal(HttpStatusCode.NotFound, (await _other.GetPhotoAsync(draft.Id, draftPhoto.Name)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _other.PutPhotoAsync(draft.Id, PhotoKind.Dish)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _other.RemovePhotoAsync(draft.Id, PhotoKind.Dish)).StatusCode);

        // Someone else's published recipe: every member reads, only the author changes.
        Assert.Equal(HttpStatusCode.OK, (await _other.GetPhotoAsync(published.Id, publishedPhoto.Name)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _other.PutPhotoAsync(published.Id, PhotoKind.Dish)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _other.RemovePhotoAsync(published.Id, PhotoKind.Dish)).StatusCode);
        Assert.Equal(publishedPhoto, (await _other.GetRecipeAsync(published.Id)).DishPhoto);

        // The author's own photos stayed.
        Assert.Equal(draftPhoto, (await _author.GetRecipeAsync(draft.Id)).DishPhoto);
        Assert.Equal(2, await _app.WithDatabaseAsync(database => database.RecipePhotos.CountAsync(Token)));
    }

    [Fact]
    public async Task Calls_WithoutASignedInMember_Get401()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        var photo = await _author.AddPhotoAsync(recipe.Id);
        var visitor = _app.Visitor();

        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.GetPhotoAsync(recipe.Id, photo.Name)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.PutPhotoAsync(recipe.Id, PhotoKind.Dish)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.RemovePhotoAsync(recipe.Id, PhotoKind.Dish)).StatusCode);
    }

    [Fact]
    public async Task Put_NoSuchRecipe_Or_NoSuchKind_Gets404()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author);

        Assert.Equal(HttpStatusCode.NotFound, (await _author.PutPhotoAsync(recipe.Id + 100, PhotoKind.Dish)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _author.PutPhotoAsync($"/api/v1/recipes/{recipe.Id}/photos/plate")).StatusCode);
    }

    [Theory]
    [InlineData("application/json")]
    [InlineData("image/jpeg")]
    [InlineData("multipart/form-data")]
    [InlineData("application/x-www-form-urlencoded")]
    [InlineData("text/plain")]
    public async Task Put_WithAnotherContentType_Gets415_AndStoresNothing(string contentType)
    {
        var recipe = await ShareKit.CreateDraftAsync(_author);

        var response = await _author.PutPhotoAsync(recipe.Id, PhotoKind.Dish, contentType: contentType);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        Assert.Empty(Files());
    }

    [Fact]
    public async Task Put_BodyThatBreaksARule_Gets400WithTheRuleName_AndStoresNothing()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author);

        await AssertRuleAsync(await _author.PutPhotoAsync(recipe.Id, PhotoKind.Dish, new byte[] { 1, 2, 3 }), PhotoRule.Body);
        await AssertRuleAsync(await _author.PutPhotoAsync(recipe.Id, PhotoKind.Dish, PhotoBundle.Pack(new byte[200], PhotoKit.Small())), PhotoRule.NotJpeg);
        await AssertRuleAsync(
            await _author.PutPhotoAsync(recipe.Id, PhotoKind.Dish, PhotoBundle.Pack(JpegKit.Make(1600, 1200, extra: JpegKit.Exif()), PhotoKit.Small())),
            PhotoRule.Metadata);
        await AssertRuleAsync(
            await _author.PutPhotoAsync(recipe.Id, PhotoKind.Dish, PhotoBundle.Pack(PhotoKit.Large(1601, 100), PhotoKit.Small())),
            PhotoRule.Dimensions);
        await AssertRuleAsync(
            await _author.PutPhotoAsync(recipe.Id, PhotoKind.Dish, PhotoBundle.Pack(PhotoKit.Large(), PhotoKit.Small(321, 100))),
            PhotoRule.Dimensions);
        await AssertRuleAsync(
            await _author.PutPhotoAsync(recipe.Id, PhotoKind.Dish, PhotoBundle.Pack(JpegKit.Make(1600, 1200, scanBytes: PhotoLimits.LargeBytes), PhotoKit.Small())),
            PhotoRule.Bytes);
        Assert.Empty(Files());
        Assert.Equal(0, await _app.WithDatabaseAsync(database => database.RecipePhotos.CountAsync(Token)));
    }

    [Fact]
    public async Task Put_BodyLargerThanAnyUploadCanBe_Gets400_WithoutBeingReadWhole()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author);

        var response = await _author.PutPhotoAsync(recipe.Id, PhotoKind.Dish, new byte[PhotoLimits.LargeBytes + PhotoLimits.SmallBytes + 100]);

        await AssertRuleAsync(response, PhotoRule.Bytes);
    }

    [Fact]
    public async Task Put_AboveTheHourlyLimit_Gets429WithRetryAfter_ThenWorksAfterAnHour()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author);
        for (var i = 0; i < PhotoOrchestrator.UploadsPerHour; i++)
            Assert.Equal(HttpStatusCode.OK, (await _author.PutPhotoAsync(recipe.Id, PhotoKind.Dish)).StatusCode);

        var refused = await _author.PutPhotoAsync(recipe.Id, PhotoKind.Dish);

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.InRange(int.Parse(refused.Headers.GetValues("Retry-After").Single(), System.Globalization.CultureInfo.InvariantCulture), 1, 3600);
        // Another member has a count of their own, and a read is not an upload.
        var otherRecipe = await ShareKit.CreateDraftAsync(_other);
        Assert.Equal(HttpStatusCode.OK, (await _other.PutPhotoAsync(otherRecipe.Id, PhotoKind.Dish)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _author.GetPhotoAsync(recipe.Id, (await _author.GetRecipeAsync(recipe.Id)).DishPhoto!.Name)).StatusCode);

        _app.Clock.Advance(TimeSpan.FromHours(1) + TimeSpan.FromSeconds(1));
        Assert.Equal(HttpStatusCode.OK, (await _author.PutPhotoAsync(recipe.Id, PhotoKind.Dish)).StatusCode);
    }

    [Fact]
    public async Task Get_NameThatIsNotAName_Gets404()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        await _author.AddPhotoAsync(recipe.Id);

        foreach (var name in new[] { "short", new string('a', 22), "..%2F..%2Frsipe.db", new string('a', 21) + "." })
            Assert.Equal(HttpStatusCode.NotFound, (await _author.GetPhotoAsync(recipe.Id, name)).StatusCode);
    }

    [Fact]
    public async Task Get_APhotoOfAnotherRecipe_Gets404()
    {
        var first = await ShareKit.CreatePublishedAsync(_author);
        var second = await ShareKit.CreatePublishedAsync(_author);
        var photo = await _author.AddPhotoAsync(first.Id);

        Assert.Equal(HttpStatusCode.NotFound, (await _author.GetPhotoAsync(second.Id, photo.Name)).StatusCode);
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

    [Fact]
    public async Task Put_LogsTheRecipeAndTheRule_NeverTheNameOrTheBytes()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author);
        var photo = await _author.AddPhotoAsync(recipe.Id);
        await _author.PutPhotoAsync(recipe.Id, PhotoKind.Dish, PhotoBundle.Pack(new byte[200], PhotoKit.Small()));
        await _author.GetPhotoAsync(recipe.Id, photo.Name);
        await _author.GetPhotoAsync(recipe.Id, new string('z', 22));

        var lines = _app.Logs.Lines;
        Assert.Contains(lines, line => line.Contains($"Recipe {recipe.Id}: photo save done", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("breaks the rule NotJpeg", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Contains(photo.Name, StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Contains(new string('z', 22), StringComparison.Ordinal));
    }

    private static async Task AssertRuleAsync(HttpResponseMessage response, PhotoRule rule)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token));
        var rules = body.RootElement.GetProperty("errors").GetProperty("photo").EnumerateArray().Select(item => item.GetString()).ToArray();
        Assert.Equal([rule.ToString()], rules);
    }
}
