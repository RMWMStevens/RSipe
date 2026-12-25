using System.Net;
using System.Text.Json;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

// The typo rule over the API: a word that finds nothing is corrected to the nearest known words, the answer names the
// correction in a header, and a word of someone else's draft is never used.
public sealed class TypoSearchApiTests : SearchApiBase
{
    [Fact]
    public async Task Search_AWordOfSomeoneElsesDraft_IsNotUsed_AndTheNearestKnownWordIs()
    {
        // Bas's draft holds the typo itself; if drafts counted as known words, "brocolli" would stay and find nothing.
        await AddRecipeAsync(_basId, "Brocolli soup", published: false);
        await AddRecipeAsync(_miaId, "Broccoli pasta");

        var (names, corrections) = await SearchWithCorrectionsAsync("?q=brocolli");

        Assert.Equal(["Broccoli pasta"], names);
        var correction = Assert.Single(corrections);
        Assert.Equal("brocolli", correction.Typed);
        Assert.Equal(["broccoli"], correction.Words);
    }

    [Fact]
    public async Task Search_AWordOfAnIngredientInSomeoneElsesDraft_IsNotUsed()
    {
        // Bas's draft holds a new, unchecked ingredient, the only row with this word. Its name must stay hidden
        // from Mia: the word is not known, so it corrects to the nearest word Mia may see instead of finding nothing.
        await AddRecipeWithNewIngredientAsync(_basId, "Test soup", "Brocolli", published: false);
        await AddRecipeAsync(_miaId, "Broccoli pasta");

        var (names, corrections) = await SearchWithCorrectionsAsync("?q=brocolli");

        Assert.Equal(["Broccoli pasta"], names);
        var correction = Assert.Single(corrections);
        Assert.Equal("brocolli", correction.Typed);
        Assert.Equal(["broccoli"], correction.Words);
    }

    [Fact]
    public async Task Search_ATypo_CorrectsToTheNearestWord_AndNamesItInTheHeader()
    {
        await AddRecipeAsync(_miaId, "Spaghetti with basil");

        var (names, corrections) = await SearchWithCorrectionsAsync("?q=spagetti");

        Assert.Equal(["Spaghetti with basil"], names);
        var correction = Assert.Single(corrections);
        Assert.Equal("spagetti", correction.Typed);
        Assert.Equal(["spaghetti"], correction.Words);
    }

    [Fact]
    public async Task Search_AKnownWord_IsNeverChanged_AndGetsNoHeader()
    {
        await AddRecipeAsync(_miaId, "Spaghetti with basil");

        var (names, corrections) = await SearchWithCorrectionsAsync("?q=spaghetti");

        Assert.Equal(["Spaghetti with basil"], names);
        Assert.Empty(corrections);
    }

    [Fact]
    public async Task Search_AShortWord_IsNeverChanged()
    {
        await AddRecipeAsync(_miaId, "Spaghetti with basil");

        var (names, corrections) = await SearchWithCorrectionsAsync("?q=zz");

        Assert.Empty(names);
        Assert.Empty(corrections);
    }

    [Fact]
    public async Task Search_NothingNear_GivesNoCorrectionAndNoResults()
    {
        await AddRecipeAsync(_miaId, "Spaghetti with basil");

        var (names, corrections) = await SearchWithCorrectionsAsync("?q=zzzzzz");

        Assert.Empty(names);
        Assert.Empty(corrections);
    }

    [Fact]
    public async Task Search_TheCorrectionStillAppliesTheOtherFilters()
    {
        await AddRecipeAsync(_miaId, "Spaghetti with basil", readyIn: 20);
        await AddRecipeAsync(_miaId, "Spaghetti with cream", readyIn: 60);

        var (names, corrections) = await SearchWithCorrectionsAsync("?q=spagetti&ready=30");

        Assert.Equal(["Spaghetti with basil"], names);
        Assert.Single(corrections);
    }

    private async Task<(string[] Names, SearchCorrection[] Corrections)> SearchWithCorrectionsAsync(string query)
    {
        var response = await _mia.GetAsync(RecipePaths.Recipes + query, Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var recipes = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeSummaryArray, Token))!;
        var corrections = response.Headers.TryGetValues("X-RSipe-Corrected", out var values)
            ? JsonSerializer.Deserialize(Uri.UnescapeDataString(values.Single()), RSipeJsonContext.Default.SearchCorrectionArray) ?? []
            : [];
        return (recipes.Select(recipe => recipe.Name).ToArray(), corrections);
    }
}
