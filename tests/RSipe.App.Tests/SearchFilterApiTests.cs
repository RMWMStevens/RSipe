using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

// The filters of GET /api/v1/recipes: by, types, ready time, ingredients, and the bad parameters. The search text is in SearchApiTests.
public sealed class SearchFilterApiTests : SearchApiBase
{
    [Fact]
    public async Task By_Mine_IncludesOwnDrafts_AndNobodyElses()
    {
        await AddRecipeAsync(_miaId, "Mia publiceerde");
        await AddRecipeAsync(_miaId, "Mia concept", published: false);
        await AddRecipeAsync(_basId, "Bas publiceerde");
        await AddRecipeAsync(_basId, "Bas concept", published: false);

        Assert.Equal(["Mia concept", "Mia publiceerde"], await NamesAsync("?by=mine"));
    }

    [Fact]
    public async Task By_ACook_GivesOnlyThatCooksPublishedRecipes()
    {
        await AddRecipeAsync(_miaId, "Mia publiceerde");
        await AddRecipeAsync(_basId, "Bas publiceerde");
        await AddRecipeAsync(_basId, "Bas concept", published: false);
        await AddRecipeAsync(_cleoId, "Cleo publiceerde");

        Assert.Equal(["Bas publiceerde"], await NamesAsync($"?by={_basId}"));
        Assert.Empty(await SearchAsync("?by=99999"));
    }

    [Fact]
    public async Task By_Home_GivesOwnRecipesDraftsIncluded_AndThePinnedOnesOfOthers()
    {
        await AddRecipeAsync(_miaId, "Mia publiceerde");
        await AddRecipeAsync(_miaId, "Mia concept", published: false);
        var pinned = await AddRecipeAsync(_basId, "Bas vastgezet");
        await AddRecipeAsync(_basId, "Bas niet vastgezet");
        await AddRecipeAsync(_basId, "Bas concept", published: false);
        await AddRecipeAsync(_cleoId, "Cleo publiceerde");
        await PinAsync(_miaId, pinned);
        // Another member's pin is not Mia's.
        await PinAsync(_cleoId, await AddRecipeAsync(_basId, "Bas vastgezet door Cleo"));

        Assert.Equal(["Bas vastgezet", "Mia concept", "Mia publiceerde"], (await NamesAsync("?by=home")).Order().ToArray());
    }

    [Fact]
    public async Task By_Home_WithASearchOrAFilter_StaysInsideTheHomeSet()
    {
        await AddRecipeAsync(_miaId, "Pasta van Mia", RecipeTypes.Dinner);
        await AddRecipeAsync(_miaId, "Ontbijt van Mia", RecipeTypes.Breakfast);
        await PinAsync(_miaId, await AddRecipeAsync(_basId, "Pasta van Bas", RecipeTypes.Dinner));
        await AddRecipeAsync(_basId, "Pasta niet vastgezet", RecipeTypes.Dinner);
        await AddRecipeAsync(_cleoId, "Pasta van Cleo", RecipeTypes.Dinner);

        Assert.Equal(["Pasta van Bas", "Pasta van Mia"], (await NamesAsync("?by=home&q=pasta")).Order().ToArray());
        Assert.Equal(["Ontbijt van Mia"], await NamesAsync($"?by=home&types={(int)RecipeTypes.Breakfast}"));
        Assert.Empty(await SearchAsync("?by=home&q=cleo"));
    }

    [Fact]
    public async Task By_Others_GivesThePublishedRecipesOfOtherMembersOnly()
    {
        await AddRecipeAsync(_miaId, "Mia publiceerde");
        await AddRecipeAsync(_miaId, "Mia concept", published: false);
        await PinAsync(_miaId, await AddRecipeAsync(_basId, "Bas vastgezet"));
        await AddRecipeAsync(_basId, "Bas concept", published: false);
        await AddRecipeAsync(_cleoId, "Cleo publiceerde");

        Assert.Equal(["Bas vastgezet", "Cleo publiceerde"], (await NamesAsync("?by=others")).Order().ToArray());
        Assert.Equal(["Cleo publiceerde"], await NamesAsync("?by=others&q=cleo"));
        Assert.Empty(await SearchAsync("?by=others&q=mia"));
    }

    [Fact]
    public async Task WithoutBy_StillGivesEveryVisibleRecipe_ForAnAppThatIsStillCachedOnAPhone()
    {
        await AddRecipeAsync(_miaId, "Mia publiceerde");
        await AddRecipeAsync(_miaId, "Mia concept", published: false);
        await AddRecipeAsync(_basId, "Bas publiceerde");
        await AddRecipeAsync(_basId, "Bas concept", published: false);

        Assert.Equal(["Bas publiceerde", "Mia concept", "Mia publiceerde"], (await NamesAsync("")).Order().ToArray());
    }

    [Theory]
    [InlineData("?by=everyone")]
    [InlineData("?by=home,others")]
    public async Task By_AnUnknownValue_IsRefused(string query)
    {
        var response = await _mia.GetAsync(RecipePaths.Recipes + query, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Types_TwoTypes_GiveTheUnion()
    {
        await AddRecipeAsync(_basId, "Diner", RecipeTypes.Dinner);
        await AddRecipeAsync(_basId, "Lunch", RecipeTypes.Lunch);
        await AddRecipeAsync(_basId, "Toetje", RecipeTypes.Dessert);
        await AddRecipeAsync(_basId, "Beide", RecipeTypes.Dinner | RecipeTypes.Dessert);
        await AddRecipeAsync(_basId, "Zonder type", RecipeTypes.None);

        var found = await NamesAsync($"?types={(int)(RecipeTypes.Dinner | RecipeTypes.Dessert)}");

        Assert.Equal(["Beide", "Toetje", "Diner"], found);
    }

    [Fact]
    public async Task Seasons_TwoSeasons_GiveTheUnion_AndCombineWithTheTypes()
    {
        await AddSeasonRecipeAsync(_basId, "Zomer", RecipeSeasons.Summer);
        await AddSeasonRecipeAsync(_basId, "Winter en kerst", RecipeSeasons.Winter | RecipeSeasons.Christmas);
        await AddSeasonRecipeAsync(_basId, "Kersttoetje", RecipeSeasons.Christmas, RecipeTypes.Dessert);
        await AddSeasonRecipeAsync(_basId, "Herfst", RecipeSeasons.Autumn);
        await AddRecipeAsync(_basId, "Zonder seizoen");
        var picked = (int)(RecipeSeasons.Summer | RecipeSeasons.Christmas);

        Assert.Equal(["Kersttoetje", "Winter en kerst", "Zomer"], await NamesAsync($"?seasons={picked}"));
        Assert.Equal(["Winter en kerst", "Zomer"], await NamesAsync($"?seasons={picked}&types={(int)RecipeTypes.Dinner}"));
    }

    [Fact]
    public async Task Ready_30Minutes_Keeps30_AndDrops31AndEmpty()
    {
        await AddRecipeAsync(_basId, "Dertig", readyIn: 30);
        await AddRecipeAsync(_basId, "Eenendertig", readyIn: 31);
        await AddRecipeAsync(_basId, "Geen tijd", readyIn: null);
        await AddRecipeAsync(_basId, "Tien", readyIn: 10);

        Assert.Equal(["Tien", "Dertig"], await NamesAsync("?ready=30"));
    }

    [Fact]
    public async Task ReadyMin_30Minutes_Keeps30_AndDrops29AndEmpty()
    {
        await AddRecipeAsync(_basId, "Dertig", readyIn: 30);
        await AddRecipeAsync(_basId, "Negenentwintig", readyIn: 29);
        await AddRecipeAsync(_basId, "Geen tijd", readyIn: null);
        await AddRecipeAsync(_basId, "Twee uur", readyIn: 120);

        Assert.Equal(["Twee uur", "Dertig"], await NamesAsync("?readymin=30"));
    }

    [Fact]
    public async Task ReadyMin_WithReady_GivesTheRange_ThatEndsIncluded()
    {
        await AddRecipeAsync(_basId, "Tien", readyIn: 10);
        await AddRecipeAsync(_basId, "Vijftien", readyIn: 15);
        await AddRecipeAsync(_basId, "Dertig", readyIn: 30);
        await AddRecipeAsync(_basId, "Vijfenveertig", readyIn: 45);
        await AddRecipeAsync(_basId, "Zestig", readyIn: 60);
        await AddRecipeAsync(_basId, "Geen tijd", readyIn: null);

        Assert.Equal(["Vijfenveertig", "Dertig", "Vijftien"], await NamesAsync("?readymin=15&ready=45"));
        Assert.Equal(["Dertig"], await NamesAsync("?readymin=30&ready=30"));
    }

    [Fact]
    public async Task ReadyMin_Missing_ListAnswersAsBefore()
    {
        await AddRecipeAsync(_basId, "Dertig", readyIn: 30);
        await AddRecipeAsync(_basId, "Geen tijd", readyIn: null);

        Assert.Equal(["Geen tijd", "Dertig"], await NamesAsync(""));
        Assert.Equal(["Dertig"], await NamesAsync("?ready=30"));
    }

    [Fact]
    public async Task ReadyMin_OverReady_Returns400_ThatNamesTheParameter()
    {
        var response = await _mia.GetAsync(new Uri(RecipePaths.Recipes + "?readymin=46&ready=45", UriKind.Relative), Token);
        var body = await response.Content.ReadAsStringAsync(Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("readymin", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task With_TwoIngredients_NeedsBoth()
    {
        await AddRecipeAsync(_basId, "Kip en ui", ingredients: ["kipfilet", "ui"]);
        await AddRecipeAsync(_basId, "Alleen kip", ingredients: ["kipfilet"]);
        await AddRecipeAsync(_basId, "Alleen ui", ingredients: ["ui"]);
        var chicken = await IngredientIdAsync("kipfilet");
        var onion = await IngredientIdAsync("ui");

        Assert.Equal(["Kip en ui"], await NamesAsync($"?with={chicken},{onion}"));
    }

    [Fact]
    public async Task Without_LeavesOutRecipesWithAnyOfThem()
    {
        await AddRecipeAsync(_basId, "Kip en champignons", ingredients: ["kipfilet", "champignons"]);
        await AddRecipeAsync(_basId, "Kip en ui", ingredients: ["kipfilet", "ui"]);
        await AddRecipeAsync(_basId, "Alleen champignons", ingredients: ["champignons"]);
        await AddRecipeAsync(_basId, "Zonder ingrediënten");
        var mushrooms = await IngredientIdAsync("champignons");
        var onion = await IngredientIdAsync("ui");

        Assert.Equal(["Zonder ingrediënten", "Kip en ui"], await NamesAsync($"?without={mushrooms}"));
        Assert.Equal(["Zonder ingrediënten"], await NamesAsync($"?without={mushrooms},{onion}"));
    }

    [Fact]
    public async Task WithAndWithout_Together_AndWithTheOtherFilters()
    {
        await AddRecipeAsync(_basId, "Kip en champignons", RecipeTypes.Dinner, 30, ingredients: ["kipfilet", "champignons"]);
        await AddRecipeAsync(_basId, "Kip uit de oven", RecipeTypes.Dinner, 30, ingredients: ["kipfilet"]);
        await AddRecipeAsync(_basId, "Kip als lunch", RecipeTypes.Lunch, 30, ingredients: ["kipfilet"]);
        await AddRecipeAsync(_basId, "Langzame kip", RecipeTypes.Dinner, 120, ingredients: ["kipfilet"]);
        var chicken = await IngredientIdAsync("kipfilet");
        var mushrooms = await IngredientIdAsync("champignons");

        var found = await NamesAsync($"?q=kip&by={_basId}&types={(int)RecipeTypes.Dinner}&ready=45&with={chicken}&without={mushrooms}");

        Assert.Equal(["Kip uit de oven"], found);
    }

    [Fact]
    public async Task NoParameters_GivesTheWholeList_NewestFirst_WithMyDraft()
    {
        await AddRecipeAsync(_basId, "Eerste");
        await AddRecipeAsync(_miaId, "Concept", published: false);
        await AddRecipeAsync(_basId, "Bas concept", published: false);
        await AddRecipeAsync(_basId, "Laatste");

        Assert.Equal(["Laatste", "Concept", "Eerste"], await NamesAsync(""));
    }

    [Theory]
    [InlineData("?by=abc")]
    [InlineData("?by=0")]
    [InlineData("?by=-3")]
    [InlineData("?types=0")]
    [InlineData("?types=512")]
    [InlineData("?types=abc")]
    [InlineData("?seasons=0")]
    [InlineData("?seasons=256")]
    [InlineData("?seasons=summer")]
    [InlineData("?ready=0")]
    [InlineData("?ready=10081")]
    [InlineData("?ready=soon")]
    [InlineData("?readymin=0")]
    [InlineData("?readymin=10081")]
    [InlineData("?readymin=soon")]
    [InlineData("?readymin=31&ready=30")]
    [InlineData("?with=1,x")]
    [InlineData("?with=0")]
    [InlineData("?without=1,,2")]
    [InlineData("?with=1,2,3,4,5,6,7,8,9,10,11")]
    [InlineData("?without=1,2,3,4,5,6,7,8,9,10,11")]
    [InlineData("?status=all")]
    [InlineData("?status=Draft")]
    public async Task BadParameter_Returns400(string query)
    {
        var response = await _mia.GetAsync(new Uri(RecipePaths.Recipes + query, UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("?status=draft", new[] { "Mia concept" })]
    [InlineData("?by=home&status=draft", new[] { "Mia concept" })]
    [InlineData("?status=published", new[] { "Bas publiceerde", "Mia publiceerde" })]
    [InlineData("?by=home&status=published", new[] { "Bas publiceerde", "Mia publiceerde" })]
    [InlineData("?by=others&status=draft", new string[0])]
    public async Task Status_GivesDraftsOrPublished_AndNeverAnothersDraft(string query, string[] expected)
    {
        await AddRecipeAsync(_miaId, "Mia publiceerde");
        await AddRecipeAsync(_miaId, "Mia concept", published: false);
        await PinAsync(_miaId, await AddRecipeAsync(_basId, "Bas publiceerde"));
        await PinAsync(_miaId, await AddRecipeAsync(_basId, "Bas concept", published: false));

        Assert.Equal(expected, (await NamesAsync(query)).Order().ToArray());
    }
}
