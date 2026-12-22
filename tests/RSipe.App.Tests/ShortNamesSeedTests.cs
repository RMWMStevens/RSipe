using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.DAL.Seed;
using RSipe.Lib.Text;

namespace RSipe.App.Tests;

public sealed class ShortNamesSeedTests
{
    private const string Header = "name_en,name_nl,short_names\n";

    private static readonly IReadOnlyList<ShortNamesSeedRow> Rows = ShortNamesSeed.Read(ShortNamesSeed.First);

    private static readonly IReadOnlyList<IngredientSeedRow> Catalogue = IngredientSeed.Read(IngredientSeed.First);

    [Fact]
    public void First_IsTheFileTheMigrationUsed()
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(IngredientSeed.ReadText(ShortNamesSeed.First))));

        // A new database runs AddIngredientShortNames again, so an edited file would give it other words than rsipe.com.
        Assert.True(hash == "aaae9476faf60a0b27461e90c8f9ab0c2d698e113f392761217f4d09c00cddac",
            $"{ShortNamesSeed.First} changed. Put the change in a new seed file with a new migration, and leave this file as it was.");
    }

    [Fact]
    public void Read_HasARowForMostOfTheIngredients_AndNoNameTwice()
    {
        Assert.InRange(Rows.Count, 80, Catalogue.Count);
        Assert.Equal(Rows.Count, Rows.Select(row => row.NameEnNormalized).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Read_EveryRowNamesAnIngredientOfTheSeedList_ByBothNames()
    {
        var byEnglish = Catalogue.ToDictionary(row => row.NameEnNormalized, StringComparer.Ordinal);

        Assert.All(Rows, row =>
        {
            Assert.True(byEnglish.TryGetValue(row.NameEnNormalized, out var ingredient), $"'{row.NameEn}' is not in the seed list.");
            Assert.Equal(ingredient!.NameNlNormalized, TextNormalizer.Normalize(row.NameNl ?? ""));
        });
    }

    [Fact]
    public void Read_NoShortWordIsAWordOfTheIngredientItself_OrTwiceOnARow()
    {
        var byEnglish = Catalogue.ToDictionary(row => row.NameEnNormalized, StringComparer.Ordinal);

        Assert.All(Rows, row =>
        {
            var ingredient = byEnglish[row.NameEnNormalized];
            var own = new[] { ingredient.NameNl, ingredient.PluralNl, ingredient.NameEn, ingredient.PluralEn }
                .Where(name => name is not null)
                .Select(name => TextNormalizer.Normalize(name!))
                .ToHashSet(StringComparer.Ordinal);
            var words = row.ShortNames.Select(TextNormalizer.Normalize).ToList();

            Assert.All(words, word => Assert.False(own.Contains(word), $"'{word}' is a name of '{row.NameEn}' already."));
            Assert.Equal(words.Count, words.Distinct(StringComparer.Ordinal).Count());
        });
    }

    [Fact]
    public void Read_ForeignFoodWords_AreNotShortWordsOfAnotherFood()
    {
        // A word that means another food on its own: "kaas" for pindakaas, "milk" for coconut milk, "butter" for peanut butter.
        var wrong = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["peanut butter"] = ["kaas", "butter", "boter"],
            ["coconut milk"] = ["milk", "melk"],
            ["cream cheese"] = ["kaas", "cheese"],
            ["garlic clove"] = ["clove"],
            ["bay leaf"] = ["leaf"],
            // A word that is also a verb or a dish in a step: "Sla de eieren", "Mince the garlic", "wrap in foil", "serve the curry".
            ["iceberg lettuce"] = ["sla"],
            ["beef mince"] = ["mince"],
            ["whipping cream"] = ["room", "cream"],
            ["tortilla wrap"] = ["wrap", "wraps"],
            ["curry powder"] = ["curry"],
        };
        var rows = Rows.ToDictionary(row => row.NameEnNormalized, StringComparer.Ordinal);

        foreach (var (name, words) in wrong)
        {
            if (rows.TryGetValue(name, out var row))
            {
                Assert.Empty(row.ShortNames.Intersect(words, StringComparer.Ordinal));
            }
        }
    }

    [Fact]
    public async Task Migrate_SeedList_FillsTheWordsAndNoOtherIngredient()
    {
        await using var factory = new AppFactory();
        await factory.MigrateDatabaseAsync(TestContext.Current.CancellationToken);

        var stored = await factory.WithDatabaseAsync(database =>
            database.Ingredients.Where(ingredient => ingredient.ShortNames != null).ToDictionaryAsync(ingredient => ingredient.NameEnNormalized!, ingredient => ingredient.ShortNames!, TestContext.Current.CancellationToken));

        // The first file, with the whole lists AddDutchIngredients writes on top.
        var expected = Rows.ToDictionary(row => row.NameEnNormalized, row => row.Stored);
        foreach (var row in ShortNamesSeed.Read(ShortNamesSeed.Dutch))
        {
            expected[row.NameEnNormalized] = row.Stored;
        }
        // RemoveCustardWord takes its only word away.
        Assert.True(expected.Remove("custard powder"));
        Assert.Equal(expected, stored);
    }

    [Theory]
    [InlineData("wrong,header\nbutter,roomboter,boter\n")]
    [InlineData(Header + "butter,roomboter\n")]
    [InlineData(Header + ",roomboter,boter\n")]
    [InlineData(Header + "butter,roomboter,boter;\n")]
    [InlineData(Header + "butter,roomboter,boter; roomkaas\n")]
    [InlineData(Header + "butter,roomboter,\n")]
    public void Parse_ABrokenFile_NamesTheProblem(string csv)
    {
        Assert.Throws<InvalidDataException>(() => ShortNamesSeed.Parse(csv, "test.csv"));
    }

    [Fact]
    public void Parse_ReadsRows_AndKeepsTheWordsApart()
    {
        var rows = ShortNamesSeed.Parse(Header + "Goat's Cheese,geitenkaas,goat cheese;chevre\r\n", "test.csv");

        var row = Assert.Single(rows);
        Assert.Equal(["goat cheese", "chevre"], row.ShortNames);
        Assert.Equal("goat cheese;chevre", row.Stored);
        Assert.Equal(TextNormalizer.Normalize("Goat's Cheese"), row.NameEnNormalized);
    }
}
