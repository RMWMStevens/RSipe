using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.App.Tests;

// The search text and the filters of GET /api/v1/recipes, and the cooks list.
public sealed class SearchApiTests : IAsyncLifetime
{
    private static readonly DateTime Start = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly AppFactory _app = new();
    private int _minute;
    private HttpClient _mia = null!;
    private int _miaId;
    private int _basId;
    private int _cleoId;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _miaId = await AddUserAsync("Mia");
        _basId = await AddUserAsync("Bas");
        _cleoId = await AddUserAsync("Cleo");
        _mia = _app.CreateClientFor("Mia");
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private Task<int> AddUserAsync(string name, bool left = false) =>
        _app.WithDatabaseAsync(async database =>
        {
            var user = new User { DisplayName = left ? "" : name, LeftAt = left ? Start : null };
            database.Users.Add(user);
            await database.SaveChangesAsync(Token);
            return user.Id;
        });

    // Adds a recipe straight to the database, each one a minute newer than the one before. The
    // ingredients are seed catalogue names in Dutch.
    private Task<int> AddRecipeAsync(int author, string name, RecipeTypes types = RecipeTypes.Dinner, int? readyIn = null, bool published = true, params string[] ingredients) =>
        _app.WithDatabaseAsync(async database =>
        {
            var created = Start.AddMinutes(++_minute);
            var recipe = new Recipe
            {
                AuthorId = author,
                Name = name,
                NameNormalized = TextNormalizer.Normalize(name),
                Types = types,
                YieldAmount = 4,
                ReadyInMinutes = readyIn,
                CreatedAt = created,
                UpdatedAt = created,
                PublishedAt = published ? created : null,
                Version = 1,
            };
            var position = 0;
            foreach (var nameNl in ingredients)
            {
                var ingredient = await database.Ingredients.SingleAsync(i => i.NameNl == nameNl, Token);
                recipe.Ingredients.Add(new RecipeIngredient { IngredientId = ingredient.Id, Position = position++ });
            }

            database.Recipes.Add(recipe);
            await database.SaveChangesAsync(Token);
            return recipe.Id;
        });

    private Task<int> IngredientIdAsync(string nameNl) =>
        _app.WithDatabaseAsync(async database => (await database.Ingredients.SingleAsync(i => i.NameNl == nameNl, Token)).Id);

    private async Task<RecipeSummary[]> SearchAsync(string query, HttpClient? client = null) =>
        (await (client ?? _mia).GetFromJsonAsync(RecipePaths.Recipes + query, RSipeJsonContext.Default.RecipeSummaryArray, Token))!;

    private async Task<string[]> NamesAsync(string query, HttpClient? client = null) =>
        (await SearchAsync(query, client)).Select(recipe => recipe.Name).ToArray();

    [Theory]
    [InlineData("?q=soep", "Kippensoep")]
    [InlineData("?q=SOEP", "Kippensoep")]
    [InlineData("?q=creme", "Crème brûlée")]
    [InlineData("?q=CR%C3%88ME%20BR%C3%9BL", "Crème brûlée")]
    [InlineData("?q=%20%20soep%20%20", "Kippensoep")]
    public async Task Search_NamePart_IgnoresCaseAccentsAndSpaces(string query, string expected)
    {
        await AddRecipeAsync(_basId, "Kippensoep");
        await AddRecipeAsync(_basId, "Crème brûlée", RecipeTypes.Dessert);
        await AddRecipeAsync(_basId, "Pannenkoeken", RecipeTypes.Breakfast);

        Assert.Equal([expected], await NamesAsync(query));
    }

    [Theory]
    [InlineData("kip, curry")]
    [InlineData("kip,curry")]
    [InlineData("kip ,  curry.")]
    [InlineData("  KIP;  Curry!! ")]
    [InlineData("kip-curry")]
    [InlineData("\"kip\" (curry)")]
    [InlineData("kip\tcurry")]
    [InlineData("kip\u00A0curry")]
    [InlineData("ki\u200Bp curry")]
    public async Task Search_PunctuationAndOtherSlips_GiveTheResultOfTheCleanText(string typed)
    {
        // "Kip curry" holds both words in its name; "Curry met rijst" holds "kip" only through its
        // ingredient; the others miss a word.
        await AddRecipeAsync(_basId, "Pannenkoeken");
        await AddRecipeAsync(_basId, "Kippenpasta", ingredients: ["kipfilet"]);
        await AddRecipeAsync(_basId, "Curry met rijst", ingredients: ["kipfilet", "rijst"]);
        await AddRecipeAsync(_basId, "Kip curry", ingredients: ["rijst"]);

        var clean = await NamesAsync("?q=kip%20curry");
        var slipped = await NamesAsync("?q=" + Uri.EscapeDataString(typed));

        Assert.Equal(["Kip curry", "Curry met rijst"], clean);
        Assert.Equal(clean, slipped);
    }

    [Theory]
    [InlineData("cre\u0301me")]
    [InlineData("CRE\u0300ME BRU\u0302LE\u0301E")]
    [InlineData("Crème, Brûlée.")]
    public async Task Search_AccentsInEitherForm_FindAnAccentedName(string typed)
    {
        await AddRecipeAsync(_basId, "Crème brûlée", RecipeTypes.Dessert);
        await AddRecipeAsync(_basId, "Pannenkoeken", RecipeTypes.Breakfast);

        Assert.Equal(["Crème brûlée"], await NamesAsync("?q=" + Uri.EscapeDataString(typed)));
    }

    [Fact]
    public async Task Search_ANameSavedWithDecomposedAccents_IsFoundWithoutThem()
    {
        await AddRecipeAsync(_basId, "Cre\u0300me bru\u0302le\u0301e", RecipeTypes.Dessert);

        Assert.Equal(["Cre\u0300me bru\u0302le\u0301e"], await NamesAsync("?q=creme"));
    }

    [Fact]
    public async Task Search_OnlyPunctuation_IsNoSearch_SoTheWholeListShows()
    {
        await AddRecipeAsync(_basId, "Kippensoep");
        await AddRecipeAsync(_basId, "Pannenkoeken");

        Assert.Equal(2, (await SearchAsync("?q=" + Uri.EscapeDataString(", ."))).Length);
        Assert.Equal(2, (await SearchAsync("?q=" + Uri.EscapeDataString("-- ?!"))).Length);
    }

    [Fact]
    public async Task Search_PluralOfAnIngredient_FindsTheRecipe()
    {
        await AddRecipeAsync(_basId, "Pastasaus", ingredients: ["tomaat"]);
        await AddRecipeAsync(_basId, "Rijstpap", ingredients: ["rijst"]);

        Assert.Equal(["Pastasaus"], await NamesAsync("?q=tomaten"));
        Assert.Equal(["Pastasaus"], await NamesAsync("?q=tomato"));
        Assert.Equal(["Pastasaus"], await NamesAsync("?q=tomatoes"));
    }

    [Fact]
    public async Task Search_TwoWords_NeedsBothSomewhere_AndNameMatchesComeFirst()
    {
        // "Kip curry" and "Curry met rijst zonder kip" hold both words in their name. "Curry met rijst"
        // holds "kip" only through kipfilet, and "Kippenpasta" has no "curry". The ingredient match is the
        // newest recipe, so only the name-first sort can put it last.
        await AddRecipeAsync(_basId, "Curry met rijst zonder kip", ingredients: ["rijst"]);
        await AddRecipeAsync(_basId, "Kip curry", ingredients: ["rijst"]);
        var noCurry = await AddRecipeAsync(_basId, "Kippenpasta", ingredients: ["kipfilet"]);
        var inIngredient = await AddRecipeAsync(_basId, "Curry met rijst", ingredients: ["kipfilet", "rijst"]);

        var found = await SearchAsync("?q=kip%20curry");

        // Newest first within each group.
        Assert.Equal(["Kip curry", "Curry met rijst zonder kip", "Curry met rijst"], found.Select(recipe => recipe.Name));
        Assert.Equal(inIngredient, found[^1].Id);
        Assert.DoesNotContain(found, recipe => recipe.Id == noCurry);
    }

    [Fact]
    public async Task Search_OneCharacter_IsIgnored()
    {
        await AddRecipeAsync(_basId, "Kippensoep");
        await AddRecipeAsync(_basId, "Pannenkoeken");

        Assert.Equal(2, (await SearchAsync("?q=k")).Length);
        Assert.Equal(2, (await SearchAsync("?q=%20%20")).Length);
    }

    [Fact]
    public async Task Search_NoMatch_ReturnsAnEmptyList()
    {
        await AddRecipeAsync(_basId, "Kippensoep");

        Assert.Empty(await SearchAsync("?q=zzz"));
    }

    [Fact]
    public async Task Search_SomeoneElsesDraft_NeverMatches_NotByNameAndNotByIngredient()
    {
        await AddRecipeAsync(_basId, "Kippensoep van Bas", published: false, ingredients: ["kipfilet"]);
        var own = await AddRecipeAsync(_miaId, "Kippensoep van Mia", published: false, ingredients: ["kipfilet"]);

        var ingredientId = await IngredientIdAsync("kipfilet");

        Assert.Equal(["Kippensoep van Mia"], await NamesAsync("?q=kippensoep"));
        Assert.Equal(["Kippensoep van Mia"], await NamesAsync("?q=kipfilet"));
        Assert.Equal(["Kippensoep van Mia"], await NamesAsync($"?with={ingredientId}"));
        Assert.Equal(own, (await SearchAsync("?by=mine"))[0].Id);
    }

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

    private Task PinAsync(int user, int recipe) =>
        _app.WithDatabaseAsync(async database =>
        {
            database.RecipePins.Add(new RecipePin { RecipeId = recipe, UserId = user, PinnedAt = Start.AddMinutes(++_minute) });
            await database.SaveChangesAsync(Token);
            return 0;
        });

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

    [Fact]
    public async Task Cooks_AreMembersWithAPublishedRecipe_WithoutMeAndWithoutFormerMembers()
    {
        var former = await AddUserAsync("Dora", left: true);
        await AddRecipeAsync(_miaId, "Mia publiceerde");
        await AddRecipeAsync(_basId, "Bas publiceerde");
        await AddRecipeAsync(_cleoId, "Cleo concept", published: false);
        await AddRecipeAsync(former, "Dora publiceerde");
        var other = await AddUserAsync("Anna");
        await AddRecipeAsync(other, "Anna publiceerde");

        var cooks = await _mia.GetFromJsonAsync(RecipePaths.Cooks, RSipeJsonContext.Default.CookArray, Token);

        Assert.Equal([new Cook(other, "Anna"), new Cook(_basId, "Bas")], cooks!);
    }

    [Fact]
    public async Task Cooks_AreSortedByNormalizedName_SoAnAccentedFirstLetterSortsWithItsLetter()
    {
        var emile = await AddUserAsync("Émile");
        var zoe = await AddUserAsync("Zoë");
        var anna = await AddUserAsync("anna");
        foreach (var author in new[] { zoe, emile, anna })
        {
            await AddRecipeAsync(author, "Recept " + author);
        }

        var cooks = await _mia.GetFromJsonAsync(RecipePaths.Cooks, RSipeJsonContext.Default.CookArray, Token);

        Assert.Equal(["anna", "Émile", "Zoë"], cooks!.Select(cook => cook.Name));
    }

    [Theory]
    [InlineData("?by=abc")]
    [InlineData("?by=0")]
    [InlineData("?by=-3")]
    [InlineData("?types=0")]
    [InlineData("?types=512")]
    [InlineData("?types=abc")]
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
    public async Task BadParameter_Returns400(string query)
    {
        var response = await _mia.GetAsync(new Uri(RecipePaths.Recipes + query, UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task SearchText_OverTheLimit_Returns400_AndAtTheLimit_Works()
    {
        var over = await _mia.GetAsync(new Uri(RecipePaths.Recipes + "?q=" + new string('a', RecipeQuery.TextMax + 1), UriKind.Relative), Token);
        var atLimit = await _mia.GetAsync(new Uri(RecipePaths.Recipes + "?q=" + new string('a', RecipeQuery.TextMax), UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.BadRequest, over.StatusCode);
        Assert.Equal(HttpStatusCode.OK, atLimit.StatusCode);
    }

    [Fact]
    public async Task SearchText_WithWildcardsAndQuotes_IsPlainText()
    {
        await AddRecipeAsync(_basId, "Soep 100% kip");
        await AddRecipeAsync(_basId, "Soep van '; DROP TABLE Recipes;--");

        // Only letters and digits reach the query: "%" and quotes end a word, so they are never a wildcard
        // or SQL. A text of only such characters is no search, so it lists everything.
        Assert.Equal(["Soep 100% kip"], await NamesAsync("?q=100%25"));
        Assert.Equal(2, (await SearchAsync("?q=%25%25")).Length);
        Assert.Equal(["Soep van '; DROP TABLE Recipes;--"], await NamesAsync("?q=%27%3B%20drop"));
        Assert.Equal(2, (await SearchAsync("")).Length);
    }

    [Fact]
    public async Task SearchText_IsNeverLogged_NotForAnAnswerNorForARejection()
    {
        await AddRecipeAsync(_basId, "Zuurkoolstamppot");

        await SearchAsync("?q=zuurkoolstamppot");
        await _mia.GetAsync(new Uri(RecipePaths.Recipes + "?q=zuurkoolstamppot&by=zuurkool", UriKind.Relative), Token);
        await _mia.GetAsync(new Uri(RecipePaths.Recipes + "?q=zuurkool" + new string('x', RecipeQuery.TextMax), UriKind.Relative), Token);

        Assert.DoesNotContain(_app.Logs.Lines, line => line.Contains("zuurkool", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(_app.Logs.Lines, line => line.Contains("search rejected", StringComparison.Ordinal));
    }
}
