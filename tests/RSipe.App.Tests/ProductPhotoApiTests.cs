using RSipe.App.Photos;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Photos;
using RSipe.Lib.Products;
using RSipe.Lib.Recipes;
using RSipe.Lib.Tests.Photos;

namespace RSipe.App.Tests;

// The box photo from the product source: the call after the recipe is saved, what is stored, and who may ask.
public sealed class ProductPhotoApiTests : ProductApiBase
{
    private static RecipeSave WithBarcode() => PhotoKit.Product() with { SourceBarcode = FakeProductSource.Rice };

    private static Task<HttpResponseMessage> FromProductAsync(HttpClient client, int recipeId) =>
        client.PostAsync(new Uri(PhotoPaths.BoxFromProduct(recipeId), UriKind.Relative), content: null, Token);

    private string[] Files() => Directory.Exists(_app.PhotoFolder) ? [.. Directory.GetFiles(_app.PhotoFolder).Select(Path.GetFileName).Order()!] : [];

    [Fact]
    public async Task Post_TakesTheBoxPhoto_WithoutItsMetadata_AndMarksItAsOpenFoodFacts()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author, WithBarcode());

        var response = await FromProductAsync(_author, recipe.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var photo = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.PhotoInfo, Token))!;
        Assert.Equal((400, 300, 200, 150, true), (photo.Width, photo.Height, photo.SmallWidth, photo.SmallHeight, photo.FromOpenFoodFacts));
        Assert.Equal([$"{photo.Name}-small.jpg", $"{photo.Name}.jpg"], Files());
        foreach (var small in new[] { false, true })
        {
            var stored = await (await _author.GetPhotoAsync(recipe.Id, photo.Name, small)).Content.ReadAsByteArrayAsync(Token);
            Assert.Null(JpegCheck.Check(stored, small ? PhotoLimits.SmallEdge : PhotoLimits.LargeEdge, small ? PhotoLimits.SmallBytes : PhotoLimits.LargeBytes).Broken);
        }

        var details = await _author.GetRecipeAsync(recipe.Id);
        Assert.Equal(photo, details.BoxPhoto);
        Assert.Equal(recipe.Version, details.Version);
    }

    [Fact]
    public async Task Post_RecipeWithABoxPhoto_KeepsIt_AndDownloadsNothing()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author, WithBarcode());
        var own = await _author.AddPhotoAsync(recipe.Id, PhotoKind.Box);

        var response = await FromProductAsync(_author, recipe.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(own, await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.PhotoInfo, Token));
        Assert.Equal(0, _source.Downloads);
        Assert.False((await _author.GetRecipeAsync(recipe.Id)).BoxPhoto!.FromOpenFoodFacts);
    }

    [Fact]
    public async Task Put_OwnPhotoAfterOneFromTheProduct_TakesTheCreditAway()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author, WithBarcode());
        await FromProductAsync(_author, recipe.Id);

        await _author.AddPhotoAsync(recipe.Id, PhotoKind.Box);

        Assert.False((await _author.GetRecipeAsync(recipe.Id)).BoxPhoto!.FromOpenFoodFacts);
    }

    [Fact]
    public async Task SharePage_CreditsAPhotoFromTheProduct_ToItsPageThere_AndAnOwnPhotoHasNoCredit()
    {
        var fromProduct = await ShareKit.CreatePublishedAsync(_author, WithBarcode());
        await FromProductAsync(_author, fromProduct.Id);
        var own = await ShareKit.CreatePublishedAsync(_author, WithBarcode());
        await _author.AddPhotoAsync(own.Id, PhotoKind.Box);

        var credited = await SharePageAsync(fromProduct.Id);
        var plain = await SharePageAsync(own.Id);

        Assert.Contains("Photo: Open Food Facts contributors", credited, StringComparison.Ordinal);
        Assert.Contains($"href=\"https://world.openfoodfacts.org/product/{FakeProductSource.Rice}\"", credited, StringComparison.Ordinal);
        Assert.Contains("href=\"https://creativecommons.org/licenses/by-sa/3.0/deed.en\"", credited, StringComparison.Ordinal);
        Assert.DoesNotContain("Open Food Facts", plain, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SharePage_StillCreditsAPhotoFromTheProduct_AfterTheBarcodeWasRemoved()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author, WithBarcode());
        await FromProductAsync(_author, recipe.Id);
        var saved = await _author.PutAsync(
            RecipePaths.Recipe(recipe.Id),
            JsonContent.Create(WithBarcode() with { SourceBarcode = "", Version = recipe.Version }, RSipeJsonContext.Default.RecipeSave),
            Token);
        saved.EnsureSuccessStatusCode();

        var page = await SharePageAsync(recipe.Id);

        Assert.Contains("Photo: Open Food Facts contributors", page, StringComparison.Ordinal);
        Assert.Contains("href=\"https://world.openfoodfacts.org\"", page, StringComparison.Ordinal);
    }

    private async Task<string> SharePageAsync(int recipeId)
    {
        var link = await _author.MakeLinkAsync(recipeId);
        return await (await _app.NewClient().GetAsync(ShareKit.PathOf(link), Token)).Content.ReadAsStringAsync(Token);
    }

    [Fact]
    public async Task Post_BoxWithoutAPhoto_Is404_AndTheRecipeHasNoBoxPhoto()
    {
        _source.Photo = null;
        var recipe = await ShareKit.CreateDraftAsync(_author, WithBarcode());

        Assert.Equal(HttpStatusCode.NotFound, (await FromProductAsync(_author, recipe.Id)).StatusCode);

        Assert.Null((await _author.GetRecipeAsync(recipe.Id)).BoxPhoto);
        Assert.Empty(Files());
    }

    [Fact]
    public async Task Post_SourceDown_Is404_AndTheRecipeStaysAsItIs()
    {
        _source.Down = true;
        var recipe = await ShareKit.CreateDraftAsync(_author, WithBarcode());

        Assert.Equal(HttpStatusCode.NotFound, (await FromProductAsync(_author, recipe.Id)).StatusCode);

        Assert.Null((await _author.GetRecipeAsync(recipe.Id)).BoxPhoto);
    }

    [Fact]
    public async Task Post_PhotoThatIsNotAJpeg_IsRefused_AndNothingIsStored()
    {
        _source.Photo = new ProductPhoto([1, 2, 3, 4, 5], [1, 2, 3, 4, 5]);
        var recipe = await ShareKit.CreateDraftAsync(_author, WithBarcode());

        Assert.Equal(HttpStatusCode.BadRequest, (await FromProductAsync(_author, recipe.Id)).StatusCode);

        Assert.Empty(Files());
    }

    [Fact]
    public async Task Post_PhotoOverTheLimit_IsRefused()
    {
        _source.Photo = new ProductPhoto(JpegKit.Make(400, 300, scanBytes: PhotoLimits.LargeBytes + 10), JpegKit.Make(200, 150));
        var recipe = await ShareKit.CreateDraftAsync(_author, WithBarcode());

        Assert.Equal(HttpStatusCode.BadRequest, (await FromProductAsync(_author, recipe.Id)).StatusCode);
    }

    [Fact]
    public async Task Post_SomeoneElsesRecipe_Is403_AndADraftOfSomeoneElseIs404()
    {
        var published = await ShareKit.CreatePublishedAsync(_author, WithBarcode() with { SourceBarcode = FakeProductSource.Rice });
        var draft = await ShareKit.CreateDraftAsync(_author, WithBarcode());

        Assert.Equal(HttpStatusCode.Forbidden, (await FromProductAsync(_other, published.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await FromProductAsync(_other, draft.Id)).StatusCode);
        Assert.Equal(0, _source.Downloads);
    }

    [Fact]
    public async Task Post_RecipeWithoutABarcodeOrAProductSource_IsRefused()
    {
        var noBarcode = await ShareKit.CreateDraftAsync(_author, PhotoKit.Product());
        var website = await ShareKit.CreateDraftAsync(_author);

        Assert.Equal(HttpStatusCode.BadRequest, (await FromProductAsync(_author, noBarcode.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await FromProductAsync(_author, website.Id)).StatusCode);
        Assert.Equal(0, _source.Lookups);
    }

    [Fact]
    public async Task Post_SignedOut_Is401_AndAFormPostIs415()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author, WithBarcode());
        var form = await _author.PostAsync(new Uri(PhotoPaths.BoxFromProduct(recipe.Id), UriKind.Relative), Text("a=b", "application/x-www-form-urlencoded"), Token);
        var signedOut = await _app.CreateClient().PostAsync(new Uri(PhotoPaths.BoxFromProduct(recipe.Id), UriKind.Relative), content: null, Token);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, form.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, signedOut.StatusCode);
    }

    [Fact]
    public async Task Post_CountsAsAnUpload_SoTheHourlyLimitHolds()
    {
        var recipe = await ShareKit.CreateDraftAsync(_author, WithBarcode());
        _source.Photo = null;
        for (var call = 0; call < PhotoOrchestrator.UploadsPerHour; call++)
        {
            Assert.Equal(HttpStatusCode.NotFound, (await FromProductAsync(_author, recipe.Id)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await FromProductAsync(_author, recipe.Id)).StatusCode);
    }
}
