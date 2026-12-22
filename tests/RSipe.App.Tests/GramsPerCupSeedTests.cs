using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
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

        // UseUsdaValues replaces or removes every weight of the two older files, but couscous, which is from Portie-online.
        var couscous = GramsPerCupSeed.Read(GramsPerCupSeed.Dutch).Where(row => row.NameEnNormalized == "couscous");
        Assert.Equal(GramsPerCupSeed.Read(GramsPerCupSeed.Usda).Concat(couscous).ToDictionary(row => row.NameEnNormalized, row => row.Grams), stored);
    }

    [Fact]
    public void Usda_IsTheFileTheMigrationUses()
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(IngredientSeed.ReadText(GramsPerCupSeed.Usda))));

        Assert.True(hash == "ae4b792f6c28b7b6f1bf1e65a63b1a2de703478219ea1f1bd2af307ec83ea617",
            $"{GramsPerCupSeed.Usda} changed. Put the change in a new seed file with a new migration, and leave this file as it was.");
    }

    [Fact]
    public void Usda_RowsNameOlderWeights_AndTheirSource()
    {
        var rows = GramsPerCupSeed.Read(GramsPerCupSeed.Usda);
        var older = Rows.Concat(GramsPerCupSeed.Read(GramsPerCupSeed.Dutch)).Select(row => row.NameEnNormalized).ToHashSet(StringComparer.Ordinal);

        Assert.All(rows, row => Assert.StartsWith("USDA FoodData Central", row.Source, StringComparison.Ordinal));
        Assert.All(rows, row => Assert.Contains(row.NameEnNormalized, older));
        Assert.Equal(rows.Count, rows.Select(row => row.NameEnNormalized).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public async Task Migrate_UsdaWeights_RaisesTheStampsOfRecipesThatShowThem()
    {
        await using var factory = new AppFactory();
        var token = TestContext.Current.CancellationToken;
        await factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_UseUsdaValues", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], token);

            // Recipes that show a weight that changes (sugar), one that goes (mascarpone) and one that stays (couscous).
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Users (Id, DisplayName, Role, MailLanguage) VALUES (7, 'Mia', 0, 0)", token);
            foreach (var (recipe, ingredient) in new[] { (1, "sugar"), (2, "mascarpone"), (3, "couscous") })
            {
                await database.Database.ExecuteSqlAsync(
                    $"INSERT INTO Recipes (Id, AuthorId, Name, NameNormalized, Types, YieldAmount, YieldUnit, StepLayout, SourceKind, CreatedAt, UpdatedAt, Version) VALUES ({recipe}, 7, 'Soup', 'soup', 1, 4, 0, 0, 0, '2026-12-01', '2026-12-01', 1)", token);
                await database.Database.ExecuteSqlAsync(
                    $"INSERT INTO RecipeIngredients (RecipeId, Position, IngredientId, Unit, DontScale) SELECT {recipe}, 0, Id, 0, 0 FROM Ingredients WHERE NameEnNormalized = {ingredient}", token);
            }

            var before = await StampsAsync();
            await migrator.MigrateAsync(target, token);

            Assert.Equal([before[0] + 1, before[1] + 1, before[2]], await StampsAsync());
            var mascarpone = await database.Ingredients.AsNoTracking().SingleAsync(row => row.NameEnNormalized == "mascarpone", token);
            Assert.Null(mascarpone.GramsPerCup);
            return 0;

            Task<List<int>> StampsAsync() => database.Recipes.AsNoTracking().OrderBy(row => row.Id).Select(row => row.ContentStamp).ToListAsync(token);
        });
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
