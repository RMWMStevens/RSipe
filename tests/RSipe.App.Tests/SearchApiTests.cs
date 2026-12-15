using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

// The search text of GET /api/v1/recipes, and the cooks list. The filters are in SearchFilterApiTests.
public sealed class SearchApiTests : SearchApiBase
{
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
}
