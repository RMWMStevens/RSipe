using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.DAL.Seed;
using RSipe.Lib.Text;

namespace RSipe.App.Tests;

public sealed class GramsPerCupSeedTests
{
    private const string Header = "name_en,grams_per_cup,source\n";

    private static readonly IReadOnlyList<GramsPerCupSeedRow> Rows = GramsPerCupSeed.Read(GramsPerCupSeed.First);

    [Fact]
    public void First_IsTheFileTheMigrationUsed()
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(IngredientSeed.ReadText(GramsPerCupSeed.First))));

        // A new database runs AddGramsPerCup again, so an edited file would give it other values than rsipe.com.
        Assert.True(hash == "b92f0d95bc656829d430b67549bf8ea69b8d2f70745995a74b570df45c7eacd7",
            $"{GramsPerCupSeed.First} changed. Put the change in a new seed file with a new migration, and leave this file as it was.");
    }

    [Fact]
    public void Read_HasAbout20Rows_EachWithASource()
    {
        Assert.InRange(Rows.Count, 15, 40);
        Assert.All(Rows, row => Assert.Contains("ingredient weight chart", row.Source, StringComparison.Ordinal));
    }

    [Fact]
    public void Read_EveryNameIsAnIngredientOfTheSeedList_AndNoNameTwice()
    {
        var catalogue = IngredientSeed.Read(IngredientSeed.First).Select(row => row.NameEnNormalized).ToHashSet(StringComparer.Ordinal);

        Assert.All(Rows, row => Assert.Contains(row.NameEnNormalized, catalogue));
        Assert.Equal(Rows.Count, Rows.Select(row => row.NameEnNormalized).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public async Task Migrate_SeedList_FillsTheValuesAndNoOtherIngredient()
    {
        await using var factory = new AppFactory();
        await factory.MigrateDatabaseAsync(TestContext.Current.CancellationToken);

        var stored = await factory.WithDatabaseAsync(database =>
            database.Ingredients.Where(ingredient => ingredient.GramsPerCup != null).ToDictionaryAsync(ingredient => ingredient.NameEnNormalized!, ingredient => ingredient.GramsPerCup!.Value, TestContext.Current.CancellationToken));

        // The first file, with what AddDutchIngredients writes on top.
        Assert.Equal(Rows.Concat(GramsPerCupSeed.Read(GramsPerCupSeed.Dutch)).ToDictionary(row => row.NameEnNormalized, row => row.Grams), stored);
    }

    [Theory]
    [InlineData("wrong,header\nflour,120,https://example.com\n")]
    [InlineData(Header + "flour,120\n")]
    [InlineData(Header + ",120,https://example.com\n")]
    [InlineData(Header + "flour,0,https://example.com\n")]
    [InlineData(Header + "flour,1001,https://example.com\n")]
    [InlineData(Header + "flour,12.5,https://example.com\n")]
    [InlineData(Header + "flour,120,\n")]
    public void Parse_ABrokenFile_NamesTheProblem(string csv)
    {
        Assert.Throws<InvalidDataException>(() => GramsPerCupSeed.Parse(csv, "test.csv"));
    }

    [Fact]
    public void Parse_ReadsRows_AndNormalizesTheName()
    {
        var rows = GramsPerCupSeed.Parse(Header + "Plain Flour,120,https://example.com\r\n", "test.csv");

        var row = Assert.Single(rows);
        Assert.Equal(new GramsPerCupSeedRow("Plain Flour", 120, "https://example.com"), row);
        Assert.Equal(TextNormalizer.Normalize("Plain Flour"), row.NameEnNormalized);
    }
}
