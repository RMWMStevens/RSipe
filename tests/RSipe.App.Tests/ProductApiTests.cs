using RSipe.App.Products;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Products;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

// The product lookup: what OFF gives, what the server adds (the shared time, the recipes), and what happens when OFF is down.
public sealed class ProductApiTests : ProductApiBase
{
    [Fact]
    public async Task Get_KnownBox_GivesNameBrandAndAllergensFromTheSource()
    {
        var product = await ReadProductAsync(_author, FakeProductSource.Rice);

        Assert.Equal((FakeProductSource.Rice, true, false, "Basmati rice", "Knorr", true), (product.Barcode, product.Found, product.DetailsUnavailable, product.Name, product.Brand, product.HasPhoto));
        Assert.Equal(["gluten", "milk"], product.Allergens);
        Assert.Null(product.CookingMinutes);
        Assert.Empty(product.Recipes);
    }

    [Fact]
    public async Task Get_BoxTheSourceDoesNotKnow_IsNotFound_ButTheStoredTimeStillComes()
    {
        Assert.Equal(HttpStatusCode.NoContent, (await SetTimeAsync(_author, FakeProductSource.Unknown, 12, "Corner shop rice")).StatusCode);

        var product = await ReadProductAsync(_other, FakeProductSource.Unknown);

        Assert.False(product.Found);
        Assert.False(product.DetailsUnavailable);
        Assert.Null(product.Name);
        Assert.Equal((12, "Corner shop rice"), (product.CookingMinutes, product.StoredName));
    }

    [Fact]
    public async Task Get_SourceDown_GivesTheStoredTimeAndSaysDetailsAreNotAvailable_AndDoesNotKeepTheFailure()
    {
        await SetTimeAsync(_author, FakeProductSource.Rice, 9);
        _source.Down = true;

        var down = await ReadProductAsync(_author, FakeProductSource.Rice);
        _source.Down = false;
        var back = await ReadProductAsync(_author, FakeProductSource.Rice);

        Assert.Equal((false, true, 9), (down.Found, down.DetailsUnavailable, down.CookingMinutes));
        Assert.Equal((true, false, "Basmati rice"), (back.Found, back.DetailsUnavailable, back.Name));
    }

    [Fact]
    public async Task Get_TheSameBoxAgain_AsksTheSourceOnce()
    {
        await ReadProductAsync(_author, FakeProductSource.Rice);
        await ReadProductAsync(_other, FakeProductSource.Rice);
        await ReadProductAsync(_author, FakeProductSource.Unknown);
        await ReadProductAsync(_author, FakeProductSource.Unknown);

        Assert.Equal(2, _source.Lookups);
    }

    [Fact]
    public async Task Get_AnswerOfTheDayBefore_AsksTheSourceAgain()
    {
        await ReadProductAsync(_author, FakeProductSource.Rice);
        _app.Clock.Advance(ProductCache.Lifetime + TimeSpan.FromMinutes(1));

        await ReadProductAsync(_author, FakeProductSource.Rice);

        Assert.Equal(2, _source.Lookups);
    }

    [Theory]
    [InlineData("5412345678901")] // wrong check digit
    [InlineData("12345")]
    [InlineData("abc")]
    public async Task Get_BadBarcode_Is400_AndTheSourceIsNotAsked(string barcode)
    {
        var response = await GetProductAsync(_author, barcode);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, _source.Lookups);
    }

    [Fact]
    public async Task Get_AUpcA_ReadsAsTheThirteenDigitForm()
    {
        _source.Add("0036000291452", new ProductInfo("Tissues", null, [], null, null));

        var product = await ReadProductAsync(_author, "036000291452");

        Assert.Equal(("0036000291452", "Tissues", false), (product.Barcode, product.Name, product.HasPhoto));
    }

    [Fact]
    public async Task Get_SignedOut_Is401()
    {
        var response = await _app.CreateClient().GetAsync(new Uri(ProductPaths.Product(FakeProductSource.Rice), UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, _source.Lookups);
    }

    [Fact]
    public async Task Get_OverTheMemberLimit_Is429_AndAnotherMemberStillCan()
    {
        for (var call = 0; call < ProductRules.LookupsPerMinute; call++)
        {
            Assert.Equal(HttpStatusCode.OK, (await GetProductAsync(_author, FakeProductSource.Rice)).StatusCode);
        }

        var refused = await GetProductAsync(_author, FakeProductSource.Rice);

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.NotNull(refused.Headers.RetryAfter);
        Assert.Equal(HttpStatusCode.OK, (await GetProductAsync(_other, FakeProductSource.Rice)).StatusCode);

        _app.Clock.Advance(TimeSpan.FromMinutes(1) + TimeSpan.FromSeconds(1));
        Assert.Equal(HttpStatusCode.OK, (await GetProductAsync(_author, FakeProductSource.Rice)).StatusCode);
    }

    [Fact]
    public async Task Get_ManyBoxes_StaysUnderTheSourceLimit_ForAllMembersTogether()
    {
        // 20 lookups a member a minute, 80 calls to the source a minute in all: five members with 20 new boxes each reach it.
        var members = Enumerable.Range(0, 5).Select(index => _app.CreateClientFor($"Cook {index}")).ToList();
        var answered = 0;
        var unavailable = 0;
        for (var box = 0; box < ProductRules.LookupsPerMinute; box++)
        {
            foreach (var member in members)
            {
                var barcode = BoxNumber(members.IndexOf(member) * 100 + box);
                var product = await ReadProductAsync(member, barcode);
                answered++;
                unavailable += product.DetailsUnavailable ? 1 : 0;
            }
        }

        Assert.Equal(100, answered);
        Assert.Equal(ProductRules.SourceCallsPerMinute, _source.Lookups);
        Assert.Equal(100 - ProductRules.SourceCallsPerMinute, unavailable);
    }

    [Fact]
    public async Task Get_ListsThePublishedRecipesOfTheBox_AndOnlyYourOwnDrafts()
    {
        var mine = await ShareKit.CreatePublishedAsync(_author, Satay("Rice, my way"));
        var draft = await ShareKit.CreateDraftAsync(_author, Satay("Rice, draft"));
        var theirDraft = await ShareKit.CreateDraftAsync(_other, Satay("Rice, their draft"));
        var elsewhere = await ShareKit.CreatePublishedAsync(_author, Satay("Other box") with { SourceBarcode = FakeProductSource.Unknown });

        var seenByOther = await ReadProductAsync(_other, FakeProductSource.Rice);
        var seenByAuthor = await ReadProductAsync(_author, FakeProductSource.Rice);

        Assert.Equal([(mine.Id, false), (theirDraft.Id, true)], seenByOther.Recipes.Select(r => (r.Id, r.IsDraft)).OrderBy(r => r.Id));
        Assert.Equal([(mine.Id, false), (draft.Id, true)], seenByAuthor.Recipes.Select(r => (r.Id, r.IsDraft)).OrderBy(r => r.Id));
        Assert.DoesNotContain(seenByAuthor.Recipes, r => r.Id == elsewhere.Id);
    }

    [Fact]
    public async Task Save_ProductRecipeWithABarcode_KeepsTheStoredFormAndNoIngredientsFromTheBox()
    {
        var created = await ShareKit.CreateDraftAsync(_author, PhotoKit.Product() with { SourceBarcode = " 036000291452 ", Ingredients = [] });

        var details = await _author.GetRecipeAsync(created.Id);

        Assert.Equal("0036000291452", details.SourceBarcode);
        Assert.Empty(details.Ingredients);
    }

    [Fact]
    public async Task Save_BarcodeOnAnotherSource_IsDropped_AndABadBarcodeIsRefused()
    {
        var own = await ShareKit.CreateDraftAsync(_author, ShareKit.Satay(source: SourceKind.Own) with { SourceBarcode = FakeProductSource.Rice });
        var bad = await _author.PostAsync(
            RecipePaths.Recipes,
            JsonContent.Create(PhotoKit.Product() with { SourceBarcode = "5412345678901" }, RSipeJsonContext.Default.RecipeSave),
            Token);

        Assert.Null(own.SourceBarcode);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Contains("sourceBarcode", await bad.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Save_WithoutTheBarcodeField_KeepsTheStoredBarcode_AndAnEmptyOneRemovesIt()
    {
        var created = await ShareKit.CreateDraftAsync(_author, PhotoKit.Product() with { SourceBarcode = FakeProductSource.Rice });

        // A client from before the scan does not send the field.
        var kept = await SaveAsync(created, PhotoKit.Product() with { SourceBarcode = null, Version = created.Version });
        var removed = await SaveAsync(kept, PhotoKit.Product() with { SourceBarcode = "", Version = kept.Version });

        Assert.Equal(FakeProductSource.Rice, kept.SourceBarcode);
        Assert.Null(removed.SourceBarcode);
    }

    private async Task<RecipeDetails> SaveAsync(RecipeDetails recipe, RecipeSave save)
    {
        var response = await _author.PutAsync(RecipePaths.Recipe(recipe.Id), JsonContent.Create(save, RSipeJsonContext.Default.RecipeSave), Token);
        response.EnsureSuccessStatusCode();
        return await _author.GetRecipeAsync(recipe.Id);
    }

    [Fact]
    public async Task ScanFill_DoesNotChangeTheAllergensOfARecipe()
    {
        // The product page shows OFF's allergens; no recipe, list or chip takes them. A recipe with the barcode
        // has the same ingredients (which carry the labels) as the same recipe without it, after the box was looked up.
        await ReadProductAsync(_author, FakeProductSource.Rice);
        var without = await ShareKit.CreatePublishedAsync(_author, PhotoKit.Product());
        var with = await ShareKit.CreatePublishedAsync(_author, PhotoKit.Product() with { SourceBarcode = FakeProductSource.Rice });

        Assert.Equal(without.Ingredients, with.Ingredients);
    }

    // A valid EAN-13 for a number: twelve digits and the check digit.
    private static string BoxNumber(int number)
    {
        var body = (400000000000L + number).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var sum = body.Select((digit, index) => (digit - '0') * (index % 2 == 0 ? 1 : 3)).Sum();
        return body + ((10 - sum % 10) % 10);
    }

    private static RecipeSave Satay(string name) => ShareKit.Satay(name, SourceKind.Product) with { SourceBrand = "Knorr", SourceBarcode = FakeProductSource.Rice };
}
