using System.Net;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.App.Tests;

// The new filters of GET /api/v1/recipes: spice at most, easy or fancy, rating and source, each with its borders and
// its bad values. The recipes are added straight to the database with the tags the filter reads.
public sealed class TagFilterApiTests : SearchApiBase
{
    [Fact]
    public async Task SpiceAtMost_MatchesThePickedLevelAndLower_AndDropsRecipesWithoutALevel()
    {
        await AddTagRecipeAsync(_miaId, "Not spicy", spice: RecipeSpice.NotSpicy);
        await AddTagRecipeAsync(_miaId, "Mild", spice: RecipeSpice.Mild);
        await AddTagRecipeAsync(_miaId, "Medium", spice: RecipeSpice.Medium);
        await AddTagRecipeAsync(_miaId, "Hot", spice: RecipeSpice.Hot);
        await AddTagRecipeAsync(_miaId, "No level");

        Assert.Equal(["Not spicy"], (await NamesAsync("?spice=1")).Order().ToArray());
        Assert.Equal(["Mild", "Not spicy"], (await NamesAsync("?spice=2")).Order().ToArray());
        Assert.Equal(["Medium", "Mild", "Not spicy"], (await NamesAsync("?spice=3")).Order().ToArray());
        Assert.Equal(["Hot", "Medium", "Mild", "Not spicy"], (await NamesAsync("?spice=4")).Order().ToArray());
    }

    [Fact]
    public async Task EasyOrFancy_MatchesThePickedStyle_AndDropsRecipesWithoutOne()
    {
        await AddTagRecipeAsync(_miaId, "Easy", style: RecipeStyle.Easy);
        await AddTagRecipeAsync(_miaId, "Fancy", style: RecipeStyle.Fancy);
        await AddTagRecipeAsync(_miaId, "No style");

        Assert.Equal(["Easy"], await NamesAsync("?style=1"));
        Assert.Equal(["Fancy"], await NamesAsync("?style=2"));
    }

    [Fact]
    public async Task Rating_MatchesTheAverageTheCardShows_AndDropsUnratedRecipes()
    {
        await AddTagRecipeAsync(_miaId, "Two point nine", ratingSum: 29, ratingCount: 10);
        await AddTagRecipeAsync(_miaId, "Three point oh", ratingSum: 30, ratingCount: 10);
        await AddTagRecipeAsync(_miaId, "Two point nine five", ratingSum: 59, ratingCount: 20);
        await AddTagRecipeAsync(_miaId, "Four", ratingSum: 40, ratingCount: 10);
        await AddTagRecipeAsync(_miaId, "Unrated");

        Assert.Equal(["Four", "Three point oh", "Two point nine five"], (await NamesAsync("?rating=3")).Order().ToArray());
        Assert.Equal(["Four"], await NamesAsync("?rating=4"));
    }

    [Fact]
    public async Task Source_MatchesAnyPickedSource()
    {
        await AddTagRecipeAsync(_miaId, "Own", source: SourceKind.Own);
        await AddTagRecipeAsync(_miaId, "Website", source: SourceKind.Website);
        await AddTagRecipeAsync(_miaId, "Product", source: SourceKind.Product);

        Assert.Equal(["Own"], await NamesAsync("?source=0"));
        Assert.Equal(["Product", "Website"], (await NamesAsync("?source=1,2")).Order().ToArray());
        Assert.Equal(["Own", "Product", "Website"], (await NamesAsync("?source=0,1,2")).Order().ToArray());
        Assert.Equal(["Own", "Website"], (await NamesAsync("?source=0,1,1")).Order().ToArray());
    }

    [Theory]
    [InlineData("?spice=0")]
    [InlineData("?spice=5")]
    [InlineData("?spice=hot")]
    [InlineData("?style=0")]
    [InlineData("?style=3")]
    [InlineData("?style=easy")]
    [InlineData("?rating=2")]
    [InlineData("?rating=5")]
    [InlineData("?rating=many")]
    [InlineData("?source=3")]
    [InlineData("?source=9")]
    [InlineData("?source=own")]
    [InlineData("?source=1,,2")]
    public async Task BadParameter_Returns400(string query)
    {
        var response = await _mia.GetAsync(new Uri(RecipePaths.Recipes + query, UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    private Task<int> AddTagRecipeAsync(
        int author, string name, RecipeStyle style = RecipeStyle.None, RecipeSpice spice = RecipeSpice.None,
        SourceKind source = SourceKind.Own, int ratingSum = 0, int ratingCount = 0) =>
        _app.WithDatabaseAsync(async database =>
        {
            var created = Start.AddMinutes(1);
            var recipe = new Recipe
            {
                AuthorId = author,
                Name = name,
                NameNormalized = TextNormalizer.Normalize(name),
                Types = RecipeTypes.Dinner,
                Style = style,
                Spice = spice,
                SourceKind = source,
                RatingSum = ratingSum,
                RatingCount = ratingCount,
                YieldAmount = 4,
                CreatedAt = created,
                UpdatedAt = created,
                PublishedAt = created,
                Version = 1,
            };
            database.Recipes.Add(recipe);
            await database.SaveChangesAsync(Token);
            return recipe.Id;
        });
}
