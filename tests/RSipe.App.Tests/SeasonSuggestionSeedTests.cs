using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;
using static RSipe.App.Tests.Support.RecipeApiKit;

namespace RSipe.App.Tests;

public sealed class SeasonSuggestionSeedTests : IAsyncLifetime
{
    private readonly AppFactory _factory = new();

    public async ValueTask InitializeAsync() => await _factory.MigrateDatabaseAsync(Token);

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    // The catalogue after every migration: the first seed list and the ones added since.
    [Fact]
    public async Task EveryNameThatGivesASuggestion_IsInTheSeededCatalogue()
    {
        var catalogue = await _factory.WithDatabaseAsync(database => database.Ingredients.Select(ingredient => ingredient.NameEnNormalized).ToListAsync(Token));

        Assert.All(SeasonSuggestion.Names, name => Assert.Contains(TextNormalizer.Normalize(name), catalogue));
    }
}
