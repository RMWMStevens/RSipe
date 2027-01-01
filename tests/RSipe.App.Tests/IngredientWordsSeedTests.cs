using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.Lib.Import;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.App.Tests;

// The rules for typed names against the whole catalogue of the seeds.
public sealed class IngredientWordsSeedTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static async Task<IngredientName[]> CatalogueAsync()
    {
        await using var factory = new AppFactory();
        await factory.MigrateDatabaseAsync(Token);
        return await factory.WithDatabaseAsync(async database =>
            (await database.Ingredients.AsNoTracking().OrderBy(row => row.Id).ToListAsync(Token))
                .Select(row => new IngredientName(row.Id, row.NameNl, row.PluralNl, row.NameEn, row.PluralEn, ShortNames: row.ShortNames))
                .ToArray());
    }

    [Fact]
    public async Task ParseLines_EveryCatalogueNameAndShortWord_StaysOneLine()
    {
        var catalogue = await CatalogueAsync();
        var parser = new IngredientLineParser(catalogue, new Dictionary<int, int>(), "nl");
        var names = new IngredientNames(catalogue);

        var split = catalogue
            .SelectMany(ingredient => new[] { ingredient.NameNl, ingredient.PluralNl, ingredient.NameEn, ingredient.PluralEn }.Concat(ingredient.ShortWords))
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .Where(word => names.Split(word).Count > 0 || parser.ParseLines(word).Count > 1)
            .ToList();

        Assert.Empty(split);
    }

    [Fact]
    public async Task Find_EverySeedPlural_GivesItsIngredient()
    {
        var catalogue = await CatalogueAsync();
        var names = new IngredientNames(catalogue);

        var wrong = catalogue
            .SelectMany(ingredient => new[] { ingredient.PluralNl, ingredient.PluralEn }.OfType<string>().Select(plural => (ingredient.Id, plural)))
            .Where(pair => TextNormalizer.Normalize(pair.plural) is not ("paprika's" or "paprikas"))
            .Where(pair => names.Find(pair.plural)?.Id != pair.Id)
            .Select(pair => pair.plural)
            .ToList();

        Assert.Empty(wrong);
        Assert.All(catalogue.Where(ingredient => ingredient.PluralNl is not null), ingredient =>
        {
            var found = IngredientMatch.Find(catalogue, ingredient.PluralNl!, name => name.NameNl ?? name.NameEn!, out var same);
            Assert.Contains(ingredient, found);
            Assert.True(same);
        });
    }
}
