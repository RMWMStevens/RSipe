using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.DAL.Seed;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

// The admin links an ingredient to a NEVO food and sets its grams per piece, and recipes carry the values (docs/features/nutrition.md).
public sealed class IngredientNutritionApiTests : IAsyncLifetime
{
    private const string BoEmail = "bo@example.com";

    private static readonly IReadOnlyDictionary<int, NevoFoodSeedRow> Foods = NevoFoodSeed.Read(NevoFoodSeed.First).ToDictionary(food => food.Code);

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _bo = null!;
    private HttpClient _admin = null!;
    private int _boId;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _boId = await _app.AddMemberAsync("Bo", BoEmail);
        _bo = _app.ClientWithSession(await _app.SignInAsync(BoEmail));
        _admin = _app.ClientWithSession(await _app.SignInAsync(AppFactory.AdminEmail));
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private Task<Ingredient> RowAsync(int id) =>
        _app.WithDatabaseAsync(database => database.Ingredients.AsNoTracking().SingleAsync(row => row.Id == id, Token));

    // The code of the seed's link for an English name: the fixes file wins over the first file.
    private static int SeedCode(string nameEn) =>
        NevoLinkSeed.Read(NevoLinkSeed.First).Concat(NevoLinkSeed.Read(NevoLinkSeed.Fixes)).Last(row => row.NameEn == nameEn).Code!.Value;

    [Fact]
    public async Task Search_ForAMember_Is403_AndNotSignedIn_Is401()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await _bo.GetAsync(IngredientAdminPaths.NevoSearch("ui"), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _app.CreateClient().GetAsync(IngredientAdminPaths.NevoSearch("ui"), Token)).StatusCode);
    }

    [Fact]
    public async Task Search_FindsByDutchOrEnglishName_BestMatchFirst_AtMost20()
    {
        var dutch = await _admin.SearchNevoAsync("aardappelen rauw");
        var english = await _admin.SearchNevoAsync("POTATOES RAW");
        var many = await _admin.SearchNevoAsync("kaas");

        Assert.Equal(1, dutch[0].Code);
        Assert.Equal("Aardappelen rauw", dutch[0].NameNl);
        Assert.Contains(english, food => food.Code == 1 && food.NameEn == "Potatoes raw" && food.Kcal == 88m);
        Assert.Equal(20, many.Length);
    }

    [Fact]
    public async Task Search_TwoCharacters_IsTheShortestQueryThatSearches()
    {
        Assert.Equal(2, IngredientAdminRules.NevoSearchMinLength);
        Assert.Contains(await _admin.SearchNevoAsync("aa"), food => food.Code == 1);
    }

    [Theory]
    [InlineData("")]
    [InlineData("a")]
    [InlineData("%%")]
    [InlineData("_")]
    [InlineData("zzzzzz no such food")]
    public async Task Search_ShortQueryOrNoMatch_FindsNothing_AndWildcardsAreNotWildcards(string query)
    {
        Assert.Empty(await _admin.SearchNevoAsync(query));
    }

    [Fact]
    public async Task Change_LinksAFoodAndSetsGramsPerPiece_AndRaisesTheStampOfTheRecipesThatUseIt()
    {
        var id = await _app.AddIngredientAsync(null, "lovaje");
        var recipe = await _app.AddRecipeUsingAsync(_boId, "Soup", id, ["Chop the lovaje."]);

        var response = await _admin.ChangeAsync(id, IngredientAdminKit.Save(nameEn: "lovaje", nevoCode: 63, gramsPerPiece: 150m));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var changed = await IngredientAdminKit.ReadAsync(response);
        Assert.Equal(63, changed.Nevo!.Code);
        Assert.Equal(Foods[63].NameNl, changed.Nevo.NameNl);
        Assert.Equal(150m, changed.GramsPerPiece);
        var row = await RowAsync(id);
        Assert.Equal((63, 150m), (row.NevoCode, row.GramsPerPiece));
        Assert.NotNull(row.EditedByAdminAt);
        Assert.Equal(63, (await _admin.AdminListAsync()).Single(ingredient => ingredient.Id == id).Nevo!.Code);
        var soup = await VariationApiKit.GetAsync(_bo, recipe);
        Assert.Equal(6, soup.ContentStamp);
        Assert.Equal(Foods[63].Kcal, soup.Ingredients.Single().Ingredient.Nutrition!.Kcal);
    }

    [Fact]
    public async Task Change_OnlyTheGramsPerPiece_IsAChange()
    {
        var id = await _app.AddIngredientAsync(null, "lovaje");
        var recipe = await _app.AddRecipeUsingAsync(_boId, "Soup", id, ["Chop the lovaje."]);

        await _admin.ChangeAsync(id, IngredientAdminKit.Save(nameEn: "lovaje", diet: null, allergens: null, gramsPerPiece: 12.5m));

        Assert.Equal(12.5m, (await RowAsync(id)).GramsPerPiece);
        Assert.Equal(6, (await VariationApiKit.GetAsync(_bo, recipe)).ContentStamp);
    }

    [Fact]
    public async Task Change_WithNoFoodAndNoGrams_ClearsBoth()
    {
        var id = await _app.AddIngredientAsync(null, "lovaje");
        await _admin.ChangeAsync(id, IngredientAdminKit.Save(nameEn: "lovaje", nevoCode: 63, gramsPerPiece: 150m));

        var response = await _admin.ChangeAsync(id, IngredientAdminKit.Save(nameEn: "lovaje"));

        var changed = await IngredientAdminKit.ReadAsync(response);
        Assert.Equal((null, null), (changed.Nevo, changed.GramsPerPiece));
        var row = await RowAsync(id);
        Assert.Equal((null, null), (row.NevoCode, row.GramsPerPiece));
    }

    [Fact]
    public async Task Change_AnUnknownFoodOrBadGrams_Is400_WithTheFields_AndChangesNothing()
    {
        var id = await _app.AddIngredientAsync(null, "lovaje");

        var unknown = await RecipeApiKit.ErrorsAsync(await _admin.ChangeAsync(id, IngredientAdminKit.Save(nameEn: "lovaje", nevoCode: 999_999)));
        var zero = await RecipeApiKit.ErrorsAsync(await _admin.ChangeAsync(id, IngredientAdminKit.Save(nameEn: "lovaje", gramsPerPiece: 0m)));
        var big = await RecipeApiKit.ErrorsAsync(await _admin.ChangeAsync(id, IngredientAdminKit.Save(nameEn: "lovaje", gramsPerPiece: 2001m)));

        Assert.Equal(["UnknownValue"], unknown["nevoCode"]);
        Assert.Equal(["OutOfRange"], zero["gramsPerPiece"]);
        Assert.Equal(["OutOfRange"], big["gramsPerPiece"]);
        var row = await RowAsync(id);
        Assert.Equal((null, null, null), (row.NevoCode, row.GramsPerPiece, row.EditedByAdminAt));
    }

    [Fact]
    public async Task Add_WithAFood_LinksIt_AndAnUnknownFoodAddsNothing()
    {
        var before = (await _admin.AdminListAsync()).Length;

        var bad = await RecipeApiKit.ErrorsAsync(await _admin.AddAsync(IngredientAdminKit.Save(nevoCode: 999_999)));
        var added = await IngredientAdminKit.ReadAsync(await _admin.AddAsync(IngredientAdminKit.Save(nevoCode: 63, gramsPerPiece: 150m)));

        Assert.Equal(["UnknownValue"], bad["nevoCode"]);
        Assert.Equal((63, 150m), (added.Nevo!.Code, added.GramsPerPiece));
        Assert.Equal(before + 1, (await _admin.AdminListAsync()).Length);
    }

    [Fact]
    public async Task Recipe_LinesCarryTheValuesOfTheirFood_AndTheGramsPerPieceAndCup()
    {
        var onion = await _app.IngredientIdAsync("ui");
        var recipe = await _app.AddRecipeUsingAsync(_boId, "Soup", onion, ["Chop the onion."]);

        var nutrition = (await VariationApiKit.GetAsync(_bo, recipe)).Ingredients.Single().Ingredient.Nutrition!;

        var food = Foods[SeedCode("onion")];
        Assert.Equal((food.Kcal, food.Protein, food.Carbohydrate, food.Fat), (nutrition.Kcal, nutrition.Protein, nutrition.Carbohydrate, nutrition.Fat));
        Assert.True(nutrition.GramsPerPiece > 0);
    }

    [Fact]
    public async Task Recipe_AnIngredientWithNoFood_HasNoValues()
    {
        var id = await _app.AddIngredientAsync(null, "lovaje");
        var recipe = await _app.AddRecipeUsingAsync(_boId, "Soup", id, ["Chop the lovaje."]);

        Assert.Null((await VariationApiKit.GetAsync(_bo, recipe)).Ingredients.Single().Ingredient.Nutrition);
    }

    [Fact]
    public async Task Catalogue_ForThePicker_HasNoValues()
    {
        var picker = await RecipeApiKit.IngredientsAsync(_bo);

        Assert.All(picker, ingredient => Assert.Null(ingredient.Nutrition));
    }

    [Fact]
    public async Task Swaps_TheIngredientASwapBringsIn_CarriesItsValues()
    {
        var swaps = await _bo.GetFromJsonAsync(RSipe.Lib.Swaps.SwapPaths.Swaps, RSipe.Lib.RSipeJsonContext.Default.CatalogueSwapArray, Token);

        var linked = swaps!.Where(swap => swap.To.Nutrition is not null).ToList();
        Assert.NotEmpty(linked);
        var stored = await _app.WithDatabaseAsync(database => database.Ingredients.AsNoTracking().Where(row => row.NevoCode != null).Select(row => row.Id).ToListAsync(Token));
        Assert.All(linked, swap => Assert.Contains(swap.To.Id, stored));
    }
}
