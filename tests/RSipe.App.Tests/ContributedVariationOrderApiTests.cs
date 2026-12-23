using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Tests.Support;
using RSipe.App.Translations;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using static RSipe.App.Tests.Support.ContributedVariationApiKit;

namespace RSipe.App.Tests;

/// <summary>
/// The order of the contributed variations (docs/features/contributed-variations.md): best rated first, oldest first
/// when there are no ratings, also in the translated copies a reader gets. Ann writes the recipe, Bo and Cy contribute
/// a variation each.
/// </summary>
public sealed class ContributedVariationOrderApiTests : ContributedVariationApiBase
{
    public ContributedVariationOrderApiTests() : base(new FakeTranslator())
    {
    }

    [Fact]
    public async Task Get_TwoVariations_AreListedOldestFirst()
    {
        var recipe = await PublishedSatayAsync();
        await AddedAsync(_cy, recipe.Id, Vegan(recipe.Version, "Second"));
        await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version, "Third"));

        var seen = (await GetAsync(_ann, recipe.Id)).ContributedVariations;

        Assert.Equal(["Second", "Third"], seen.Select(item => item.Variation.Name));
    }

    [Fact]
    public async Task Get_Variations_AreListedBestRatedFirst_AnUnratedOneCountsAsThree()
    {
        var recipe = await PublishedSatayAsync();
        // Created in this order: the rated 1, the unrated one, the rated 5.
        var low = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version, "Low"));
        var unrated = await AddedAsync(_cy, recipe.Id, Vegan(recipe.Version, "Unrated"));
        var high = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version, "High"));
        Assert.Equal(HttpStatusCode.OK, (await RateAsync(_cy, recipe.Id, 1, low.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RateAsync(_bo, recipe.Id, 5, high.Id)).StatusCode);

        var seen = (await GetAsync(_ann, recipe.Id)).ContributedVariations;

        Assert.Equal(["High", "Unrated", "Low"], seen.Select(item => item.Variation.Name));
    }

    [Fact]
    public async Task Get_AnAverageTie_GoesToTheMostRatings()
    {
        var recipe = await PublishedSatayAsync();
        var single = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version, "Single"));
        var twice = await AddedAsync(_cy, recipe.Id, Vegan(recipe.Version, "Twice"));
        Assert.Equal(HttpStatusCode.OK, (await RateAsync(_cy, recipe.Id, 4, single.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RateAsync(_bo, recipe.Id, 5, twice.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RateAsync(_admin, recipe.Id, 3, twice.Id)).StatusCode);

        var seen = (await GetAsync(_ann, recipe.Id)).ContributedVariations;

        // Both average 4.0; the one with two ratings goes first.
        Assert.Equal(["Twice", "Single"], seen.Select(item => item.Variation.Name));
    }

    [Fact]
    public async Task Get_ARatingOnTheOriginalOrAnAuthorsVariation_CountsForNoContributedVariation()
    {
        var save = Satay() with
        {
            Variations = [new RecipeVariationSave("Vegetarian", [new(VariationChangeKind.Replace, 0, Typed("tofu", 400m, Unit.Gram))], [], VariationCode.Vegetarian)],
        };
        var created = await _ann.PostAsync(RecipePaths.Recipes, JsonContent.Create(save, RSipeJsonContext.Default.RecipeSave), Token);
        var draft = (await created.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
        Assert.Equal(HttpStatusCode.OK, (await _ann.PostAsync(RecipePaths.Publish(draft.Id), content: null, Token)).StatusCode);
        var recipe = await GetAsync(_ann, draft.Id);
        var older = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version, "Older"));
        var newer = await AddedAsync(_cy, recipe.Id, Vegan(recipe.Version, "Newer"));
        Assert.Equal(HttpStatusCode.OK, (await RateAsync(_bo, recipe.Id, 5)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RateAsync(_admin, recipe.Id, 5, authorVariationName: "Vegetarian")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RateAsync(_cy, recipe.Id, 4, newer.Id)).StatusCode);

        var seen = (await GetAsync(_ann, recipe.Id)).ContributedVariations;

        // Only the rating given with the contributed variation counts: the rated 4 goes before the unrated one.
        // Counting the two 5-star ratings for every variation would put Older (5.0) before Newer (4.7).
        Assert.Equal(["Newer", "Older"], seen.Select(item => item.Variation.Name));
    }

    [Fact]
    public async Task Get_TheTranslatedCopies_KeepTheBestRatedOrder()
    {
        var created = await _ann.PostAsync(RecipePaths.Recipes, JsonContent.Create(Satay() with { Language = "en" }, RSipeJsonContext.Default.RecipeSave), Token);
        var draft = (await created.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
        Assert.Equal(HttpStatusCode.OK, (await _ann.PostAsync(RecipePaths.Publish(draft.Id), content: null, Token)).StatusCode);
        var recipe = (await _ann.GetFromJsonAsync(RecipePaths.Recipe(draft.Id), RSipeJsonContext.Default.RecipeDetails, Token))!;
        var low = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version, "Low"));
        var high = await AddedAsync(_cy, recipe.Id, Vegan(recipe.Version, "High"));
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            Assert.True(await scope.ServiceProvider.GetRequiredService<TranslationOrchestrator>().SweepAsync(Token));
        }
        Assert.Equal(HttpStatusCode.OK, (await RateAsync(_bo, recipe.Id, 1, low.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RateAsync(_cy, recipe.Id, 5, high.Id)).StatusCode);

        var read = (await _ann.GetFromJsonAsync(RecipePaths.Recipe(draft.Id), RSipeJsonContext.Default.RecipeDetails, Token))!;

        Assert.Equal([high.Id, low.Id], read.ContributedVariations.Select(variation => variation.Id));
        Assert.Equal([high.Id, low.Id], read.Translated!.Dutch!.ContributedVariations.Select(variation => variation.Id));
    }
}
