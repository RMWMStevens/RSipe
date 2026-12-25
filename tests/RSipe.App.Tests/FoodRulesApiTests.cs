using System.Text;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

// GET and PUT /api/v1/me/food-rules: the caller's own diet and rules.
public sealed class FoodRulesApiTests : IAsyncLifetime
{
    private readonly AppFactory _app = new();
    private HttpClient _mia = null!;
    private HttpClient _bas = null!;
    private int _milk;
    private int _rice;
    private int _mushrooms;
    private int _onion;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _mia = _app.CreateClientFor("Mia");
        _bas = _app.CreateClientFor("Bas");
        // The first call of a Development user adds the user.
        await _mia.GetRulesAsync();
        await _bas.GetRulesAsync();
        _milk = await _app.IngredientIdAsync("melk");
        _rice = await _app.IngredientIdAsync("rijst");
        _mushrooms = await _app.IngredientIdAsync("champignons");
        _onion = await _app.IngredientIdAsync("ui");
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task Get_ANewMember_HasNoRules()
    {
        var rules = await _mia.GetRulesAsync();

        Assert.False(rules.HasRules);
        Assert.Null(rules.Diet);
        Assert.Equal(Allergens.None, rules.AvoidAllergens);
        Assert.Empty(rules.AvoidIngredients);
        Assert.Empty(rules.DislikeIngredients);
    }

    [Fact]
    public async Task Get_HoldsTheStoredFieldsOnly_NoneOfTheComputedOnes()
    {
        var json = await (await _mia.GetAsync(FoodRulePaths.FoodRules, Token)).Content.ReadAsStringAsync(Token);

        using var document = System.Text.Json.JsonDocument.Parse(json);
        Assert.Equal(["diet", "avoidAllergens", "avoidIngredients", "dislikeIngredients", "shareWithGroups", "rememberWhatIAte", "spiceMax"], document.RootElement.EnumerateObject().Select(property => property.Name));
    }

    [Fact]
    public async Task Put_ThenGet_GivesTheDietTheAllergensAndTheIngredientsWithTheirNames()
    {
        await _app.LabelAsync("champignons", DietLevel.Vegan, Allergens.None);

        var response = await _mia.PutRulesAsync(new FoodRulesSave(DietLevel.Vegetarian, Allergens.Milk | Allergens.Gluten, [_milk], [_mushrooms]));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await _mia.GetRulesAsync();
        Assert.Equal(DietLevel.Vegetarian, saved.Diet);
        Assert.Equal(Allergens.Milk | Allergens.Gluten, saved.AvoidAllergens);
        Assert.Equal("melk", Assert.Single(saved.AvoidIngredients).NameNl);
        var disliked = Assert.Single(saved.DislikeIngredients);
        Assert.Equal(("champignons", DietLevel.Vegan, Allergens.None), (disliked.NameNl, disliked.Diet, disliked.Allergens));
        Assert.True(saved.HasRules);
    }

    [Fact]
    public async Task Put_ReturnsTheSavedRules()
    {
        var response = await _mia.PutRulesAsync(new FoodRulesSave(DietLevel.Vegan, Allergens.Eggs, [_milk], []));

        var body = await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.FoodRules, Token);
        Assert.Equal(DietLevel.Vegan, body!.Diet);
        Assert.Equal(Allergens.Eggs, body.AvoidAllergens);
        Assert.Equal([_milk], body.AvoidIngredients.Select(ingredient => ingredient.Id));
    }

    [Fact]
    public async Task Put_ReplacesEveryEarlierRule()
    {
        await _mia.SetRulesAsync(DietLevel.Vegan, Allergens.Milk | Allergens.Eggs, [_milk], [_mushrooms]);

        await _mia.SetRulesAsync(null, Allergens.Eggs, [], [_onion]);

        var saved = await _mia.GetRulesAsync();
        Assert.Null(saved.Diet);
        Assert.Equal(Allergens.Eggs, saved.AvoidAllergens);
        Assert.Empty(saved.AvoidIngredients);
        Assert.Equal([_onion], saved.DislikeIngredients.Select(ingredient => ingredient.Id));
        // One row per allergen and per ingredient, and nothing left of the first save.
        Assert.Equal(2, await _app.WithDatabaseAsync(database => database.FoodRules.CountAsync(Token)));
    }

    [Fact]
    public async Task Put_NothingAtAll_ClearsTheRules()
    {
        await _mia.SetRulesAsync(DietLevel.Vegan, Allergens.Milk, [_milk], [_mushrooms]);

        await _mia.SetRulesAsync();

        Assert.False((await _mia.GetRulesAsync()).HasRules);
        Assert.Equal(0, await _app.WithDatabaseAsync(database => database.FoodRules.CountAsync(Token)));
    }

    [Fact]
    public async Task GetAndPut_RulesAreTheCallersOwn_OneMemberNeverSeesOrChangesTheOthers()
    {
        await _mia.SetRulesAsync(DietLevel.Vegan, Allergens.Milk, [_milk], []);
        await _bas.SetRulesAsync(null, Allergens.Eggs, [], [_rice]);

        var mia = await _mia.GetRulesAsync();
        var bas = await _bas.GetRulesAsync();

        Assert.Equal((DietLevel.Vegan, Allergens.Milk), (mia.Diet, mia.AvoidAllergens));
        Assert.Equal((null, Allergens.Eggs), (bas.Diet, bas.AvoidAllergens));
        Assert.Equal([_rice], bas.DislikeIngredients.Select(ingredient => ingredient.Id));
        Assert.Empty(bas.AvoidIngredients);
    }

    [Fact]
    public async Task GetAndPut_WithoutAMember_BothAnswer401()
    {
        var anonymous = _app.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(FoodRulePaths.FoodRules, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutRulesAsync(new FoodRulesSave(null, Allergens.None, [], []))).StatusCode);
    }

    [Fact]
    public async Task Routes_NoRouteTakesAUserId()
    {
        // The rules path of another member does not exist: only the caller's own rules have a route.
        var response = await _mia.GetAsync(FoodRulePaths.FoodRules + "/1", Token);

        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Put_ABodyThatIsNotJsonOfRules_Answers400()
    {
        var response = await _mia.PutAsync(FoodRulePaths.FoodRules, new StringContent("not json", Encoding.UTF8, "application/json"), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Put_AFormBody_Answers415()
    {
        var form = new StringContent("diet=Vegan", Encoding.UTF8, "application/x-www-form-urlencoded");

        var response = await _mia.PutAsync(FoodRulePaths.FoodRules, form, Token);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"diet":null,"avoidAllergens":"None","avoidIngredients":null,"dislikeIngredients":[]}""")]
    public async Task Put_ABodyWithoutAListOfIngredients_Answers400_AndChangesNothing(string body)
    {
        await _mia.SetRulesAsync(DietLevel.Vegan, Allergens.Milk, [_milk], [_mushrooms]);

        var response = await _mia.PutAsync(FoodRulePaths.FoodRules, new StringContent(body, Encoding.UTF8, "application/json"), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var saved = await _mia.GetRulesAsync();
        Assert.Equal((DietLevel.Vegan, Allergens.Milk), (saved.Diet, saved.AvoidAllergens));
        Assert.Equal([_milk], saved.AvoidIngredients.Select(ingredient => ingredient.Id));
        Assert.Equal([_mushrooms], saved.DislikeIngredients.Select(ingredient => ingredient.Id));
    }

    [Theory]
    [InlineData(DietLevel.Fish)]
    [InlineData(DietLevel.Meat)]
    public async Task Put_ADietThatIsNotVegetarianOrVegan_Answers400(DietLevel diet)
    {
        var response = await _mia.PutRulesAsync(new FoodRulesSave(diet, Allergens.None, [], []));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Put_AnUndefinedAllergen_Answers400_AndSavesNothing()
    {
        await _mia.SetRulesAsync(null, Allergens.Milk);
        var body = """{"diet":null,"avoidAllergens":1048576,"avoidIngredients":[],"dislikeIngredients":[]}""";

        var response = await _mia.PutAsync(FoodRulePaths.FoodRules, new StringContent(body, Encoding.UTF8, "application/json"), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(Allergens.Milk, (await _mia.GetRulesAsync()).AvoidAllergens);
    }

    [Fact]
    public async Task Put_MoreThanFiftyIngredientRules_Answers400_FiftyIsFine()
    {
        var ids = await _app.WithDatabaseAsync(database => database.Ingredients.OrderBy(row => row.Id).Select(row => row.Id).Take(51).ToListAsync(Token));

        var tooMany = await _mia.PutRulesAsync(new FoodRulesSave(null, Allergens.None, ids[..30], ids[30..]));
        var fifty = await _mia.PutRulesAsync(new FoodRulesSave(null, Allergens.None, ids[..30], ids[30..50]));

        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
        Assert.Equal(HttpStatusCode.OK, fifty.StatusCode);
    }

    [Fact]
    public async Task Put_ARepeatedIngredient_Answers400()
    {
        var response = await _mia.PutRulesAsync(new FoodRulesSave(null, Allergens.None, [_milk, _milk], []));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Put_AnIngredientInBothLists_Answers400()
    {
        var response = await _mia.PutRulesAsync(new FoodRulesSave(null, Allergens.None, [_milk], [_milk]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Put_AnUnknownIngredient_Answers400()
    {
        var response = await _mia.PutRulesAsync(new FoodRulesSave(null, Allergens.None, [999_999], []));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // A new ingredient typed in someone else's draft is hidden from the catalogue until a published recipe uses it.
    [Fact]
    public async Task Put_AnIngredientHiddenFromTheCaller_Answers400_ForTheOwnerOfTheDraftItIsFine()
    {
        var hidden = await _app.WithDatabaseAsync(async database =>
        {
            var author = await database.Users.SingleAsync(user => user.DisplayName == "Bas", Token);
            var ingredient = new Ingredient { NameNl = "geheim", NameNlNormalized = "geheim" };
            var draft = new Recipe { AuthorId = author.Id, Name = "Draft", NameNormalized = "draft", YieldAmount = 2, Version = 1, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
            draft.Ingredients.Add(new RecipeIngredient { Ingredient = ingredient, Position = 0 });
            database.Recipes.Add(draft);
            await database.SaveChangesAsync(Token);
            return ingredient.Id;
        });

        var refused = await _mia.PutRulesAsync(new FoodRulesSave(null, Allergens.None, [hidden], []));
        var allowed = await _bas.PutRulesAsync(new FoodRulesSave(null, Allergens.None, [hidden], []));

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);

        // The draft goes, the ingredient is hidden for Bas too, and Bas can still save the rules he has.
        await _app.WithDatabaseAsync(async database =>
        {
            await database.Recipes.ExecuteDeleteAsync(Token);
            return 0;
        });
        var again = await _bas.PutRulesAsync(new FoodRulesSave(DietLevel.Vegan, Allergens.None, [hidden], []));
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
    }

    [Fact]
    public async Task Put_ARejectedSave_ChangesNothing()
    {
        await _mia.SetRulesAsync(DietLevel.Vegan, Allergens.Milk, [_milk], [_mushrooms]);

        var response = await _mia.PutRulesAsync(new FoodRulesSave(DietLevel.Vegetarian, Allergens.Eggs, [_rice, 999_999], []));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var saved = await _mia.GetRulesAsync();
        Assert.Equal((DietLevel.Vegan, Allergens.Milk), (saved.Diet, saved.AvoidAllergens));
        Assert.Equal([_milk], saved.AvoidIngredients.Select(ingredient => ingredient.Id));
    }

    [Fact]
    public async Task Catalogue_CarriesTheAllergens_NullWhileUnknown()
    {
        await _app.LabelAsync("melk", DietLevel.Vegetarian, Allergens.Milk);
        await _app.LabelAsync("rijst", DietLevel.Vegan, Allergens.None);
        await _app.LabelAsync("ui", null, null);

        var catalogue = (await _mia.GetFromJsonAsync(RecipePaths.Ingredients, RSipeJsonContext.Default.IngredientNameArray, Token))!;

        Assert.Equal(Allergens.Milk, catalogue.Single(ingredient => ingredient.Id == _milk).Allergens);
        Assert.Equal(Allergens.None, catalogue.Single(ingredient => ingredient.Id == _rice).Allergens);
        Assert.Null(catalogue.Single(ingredient => ingredient.Id == _onion).Allergens);
    }

    [Fact]
    public async Task RecipeDetails_CarryTheAllergens_OnTheLinesAndOnTheLinesOfAVariation()
    {
        await _app.LabelAsync("melk", DietLevel.Vegetarian, Allergens.Milk);
        await _app.LabelAsync("rijst", DietLevel.Vegan, Allergens.None);
        var bas = await _app.UserIdAsync("Bas");
        var recipeId = await _app.AddRecipeAsync(bas, "Rice pudding", "melk", "rijst");
        await _app.WithDatabaseAsync(async database =>
        {
            var variation = new Variation { RecipeId = recipeId, Position = 0, Name = "Vegan", Code = VariationCode.Vegan };
            variation.Changes.Add(new VariationChange { Position = 0, Kind = VariationChangeKind.Replace, FromLine = 0, IngredientId = _rice });
            database.Set<Variation>().Add(variation);
            await database.SaveChangesAsync(Token);
            return 0;
        });

        var recipe = (await _mia.GetFromJsonAsync(RecipePaths.Recipe(recipeId), RSipeJsonContext.Default.RecipeDetails, Token))!;

        Assert.Equal([Allergens.Milk, Allergens.None], recipe.Ingredients.Select(line => line.Ingredient.Allergens));
        Assert.Equal(Allergens.None, recipe.Variations[0].Changes[0].To!.Ingredient.Allergens);
    }
}
