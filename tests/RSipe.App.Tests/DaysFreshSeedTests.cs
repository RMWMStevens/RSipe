using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.DAL.Seed;
using RSipe.Lib.Text;

namespace RSipe.App.Tests;

public sealed class DaysFreshSeedTests
{
    private const string Header = "name_en,days_fresh,source\n";

    private static readonly IReadOnlyList<DaysFreshSeedRow> Rows = DaysFreshSeed.Read(DaysFreshSeed.First);

    [Fact]
    public void First_IsTheFileTheMigrationUsed()
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(IngredientSeed.ReadText(DaysFreshSeed.First))));

        // A new database runs AddDaysFresh again, so an edited file would give it other values than rsipe.com.
        Assert.True(hash == "69af68a44f890c8e00d376047d1f2e08c737a6e441e5547f9d1cc641a6966f27",
            $"{DaysFreshSeed.First} changed. Put the change in a new seed file with a new migration, and leave this file as it was.");
    }

    [Fact]
    public void Usda_IsTheFileTheMigrationUses()
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(IngredientSeed.ReadText(DaysFreshSeed.Usda))));

        Assert.True(hash == "a6251b66d75e23e8b6875eedb96add1fcaeefee35aa9a53b07f257102635b0ca",
            $"{DaysFreshSeed.Usda} changed. Put the change in a new seed file with a new migration, and leave this file as it was.");
    }

    [Fact]
    public void Usda_RowsNameSeededIngredients_AndTheirSource()
    {
        var rows = DaysFreshSeed.Read(DaysFreshSeed.Usda);
        var catalogue = new[] { IngredientSeed.First, SwapSeed.PlantIngredients, IngredientSeed.NevoAdditions, IngredientSeed.Dutch }
            .SelectMany(IngredientSeed.Read)
            .Select(row => row.NameEnNormalized)
            .ToHashSet(StringComparer.Ordinal);

        Assert.All(rows, row => Assert.StartsWith("USDA FoodKeeper", row.Source, StringComparison.Ordinal));
        Assert.All(rows, row => Assert.Contains(row.NameEnNormalized, catalogue));
        Assert.Equal(rows.Count, rows.Select(row => row.NameEnNormalized).Distinct(StringComparer.Ordinal).Count());
        Assert.Empty(rows.Select(row => row.NameEnNormalized).Intersect(Rows.Select(row => row.NameEnNormalized)));
    }

    [Fact]
    public void Read_HoldsRSipesOwnValuesOnly()
    {
        Assert.Equal(48, Rows.Count);
        Assert.All(Rows, row => Assert.StartsWith("Not checked online", row.Source, StringComparison.Ordinal));
    }

    [Fact]
    public void Read_EveryNameIsAnIngredientOfTheSeedList_AndNoNameTwice()
    {
        // The whole catalogue: the first seed file, the plant ingredients and the NEVO additions.
        var catalogue = IngredientSeed.Read(IngredientSeed.First)
            .Concat(IngredientSeed.Read(SwapSeed.PlantIngredients))
            .Concat(IngredientSeed.Read(IngredientSeed.NevoAdditions))
            .Select(row => row.NameEnNormalized)
            .ToHashSet(StringComparer.Ordinal);

        Assert.All(Rows, row => Assert.Contains(row.NameEnNormalized, catalogue));
        Assert.Equal(Rows.Count, Rows.Select(row => row.NameEnNormalized).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Read_EveryValueIsAWholeNumberOfDaysFrom0To60()
    {
        Assert.All(Rows, row => Assert.InRange(row.Days, 0, 60));
    }

    [Fact]
    public async Task Migrate_SeedList_FillsTheValuesAndNoOtherIngredient()
    {
        await using var factory = new AppFactory();
        await factory.MigrateDatabaseAsync(TestContext.Current.CancellationToken);

        var stored = await factory.WithDatabaseAsync(database =>
            database.Ingredients.Where(ingredient => ingredient.DaysFresh != null).ToDictionaryAsync(ingredient => ingredient.NameEnNormalized!, ingredient => ingredient.DaysFresh!.Value, TestContext.Current.CancellationToken));

        var expected = Rows.Concat(DaysFreshSeed.Read(DaysFreshSeed.Usda));
        Assert.Equal(expected.ToDictionary(row => row.NameEnNormalized, row => row.Days), stored);
    }

    [Theory]
    [InlineData("wrong,header\nflour,2,https://example.com\n")]
    [InlineData(Header + "flour,2\n")]
    [InlineData(Header + ",2,https://example.com\n")]
    [InlineData(Header + "flour,-1,https://example.com\n")]
    [InlineData(Header + "flour,61,https://example.com\n")]
    [InlineData(Header + "flour,2.5,https://example.com\n")]
    [InlineData(Header + "flour,2,\n")]
    public void Parse_ABrokenFile_NamesTheProblem(string csv)
    {
        Assert.Throws<InvalidDataException>(() => DaysFreshSeed.Parse(csv, "test.csv"));
    }

    [Fact]
    public void Parse_ReadsRows_AndNormalizesTheName()
    {
        var rows = DaysFreshSeed.Parse(Header + "Salmon Fillet,1,https://example.com\r\n", "test.csv");

        var row = Assert.Single(rows);
        Assert.Equal(new DaysFreshSeedRow("Salmon Fillet", 1, "https://example.com"), row);
        Assert.Equal(TextNormalizer.Normalize("Salmon Fillet"), row.NameEnNormalized);
    }
}
