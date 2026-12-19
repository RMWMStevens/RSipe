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
        Assert.True(hash == "3213e6955081b87189cab105d06f11f495f558996e798a593eff062e91ded83a",
            $"{DaysFreshSeed.First} changed. Put the change in a new seed file with a new migration, and leave this file as it was.");
    }

    [Fact]
    public void Read_HasAbout137Rows_EachWithASource()
    {
        Assert.InRange(Rows.Count, 120, 150);
        Assert.All(Rows, row => Assert.True(
            row.Source.StartsWith("Voedingscentrum Bewaarwijzer;", StringComparison.Ordinal)
            || row.Source == "Not checked online"
            || row.Source == "Not checked online; Bewaarwijzer has opened-pack days only",
            $"{row.NameEn}: unexpected source '{row.Source}'"));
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

        Assert.Equal(Rows.ToDictionary(row => row.NameEnNormalized, row => row.Days), stored);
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
        var rows = DaysFreshSeed.Parse(Header + "Salmon Fillet,1,Voedingscentrum Bewaarwijzer; Zalm rauw\r\n", "test.csv");

        var row = Assert.Single(rows);
        Assert.Equal(new DaysFreshSeedRow("Salmon Fillet", 1, "Voedingscentrum Bewaarwijzer; Zalm rauw"), row);
        Assert.Equal(TextNormalizer.Normalize("Salmon Fillet"), row.NameEnNormalized);
    }
}
