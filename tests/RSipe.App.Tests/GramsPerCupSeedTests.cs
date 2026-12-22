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

    [Fact]
    public void First_IsTheFileTheMigrationUsed()
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(IngredientSeed.ReadText(GramsPerCupSeed.First))));

        // A new database runs AddGramsPerCup again, so an edited file would give it other values than rsipe.com.
        Assert.True(hash == "cb52cfc543ed98b09c11b91b0df96da8eaaa549a1bd96c13ae2d1e1c22ab84e2",
            $"{GramsPerCupSeed.First} changed. Put the change in a new seed file with a new migration, and leave this file as it was.");
    }

    [Fact]
    public async Task Migrate_SeedList_FillsTheValuesAndNoOtherIngredient()
    {
        await using var factory = new AppFactory();
        await factory.MigrateDatabaseAsync(TestContext.Current.CancellationToken);

        var stored = await factory.WithDatabaseAsync(database =>
            database.Ingredients.Where(ingredient => ingredient.GramsPerCup != null).ToDictionaryAsync(ingredient => ingredient.NameEnNormalized!, ingredient => ingredient.GramsPerCup!.Value, TestContext.Current.CancellationToken));

        // The USDA weights, and the one row of the Dutch file: couscous, from Portie-online.
        var expected = GramsPerCupSeed.Read(GramsPerCupSeed.Usda).Concat(GramsPerCupSeed.Read(GramsPerCupSeed.Dutch));
        Assert.Equal(expected.ToDictionary(row => row.NameEnNormalized, row => row.Grams), stored);
    }

    [Fact]
    public void Usda_IsTheFileTheMigrationUses()
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(IngredientSeed.ReadText(GramsPerCupSeed.Usda))));

        Assert.True(hash == "ae4b792f6c28b7b6f1bf1e65a63b1a2de703478219ea1f1bd2af307ec83ea617",
            $"{GramsPerCupSeed.Usda} changed. Put the change in a new seed file with a new migration, and leave this file as it was.");
    }

    [Fact]
    public void Usda_RowsNameSeededIngredients_AndTheirSource()
    {
        var rows = GramsPerCupSeed.Read(GramsPerCupSeed.Usda);
        var catalogue = new[] { IngredientSeed.First, SwapSeed.PlantIngredients, IngredientSeed.NevoAdditions, IngredientSeed.Dutch }
            .SelectMany(IngredientSeed.Read)
            .Select(row => row.NameEnNormalized)
            .ToHashSet(StringComparer.Ordinal);

        Assert.All(rows, row => Assert.StartsWith("USDA FoodData Central", row.Source, StringComparison.Ordinal));
        Assert.All(rows, row => Assert.Contains(row.NameEnNormalized, catalogue));
        Assert.Equal(rows.Count, rows.Select(row => row.NameEnNormalized).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public async Task Migrate_UsdaValues_RemovesWhatTheSourceLacks_AndRaisesTheStampsOfRecipesThatShowAChange()
    {
        await using var factory = new AppFactory();
        var token = TestContext.Current.CancellationToken;
        await factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_UseUsdaValues", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], token);

            // What a database can hold before: a weight the source lacks, and days fresh from another source than RSipe's own,
            // for an ingredient FoodKeeper has (onion) and one it gives no number for (tomato). The admin can rename an
            // ingredient (mascarpone) or empty its English name (fennel).
            await database.Database.ExecuteSqlRawAsync("UPDATE Ingredients SET GramsPerCup = 227, NameEnNormalized = 'italian cream cheese' WHERE NameEnNormalized = 'mascarpone'", token);
            await database.Database.ExecuteSqlRawAsync("UPDATE Ingredients SET DaysFresh = 6 WHERE NameEnNormalized IN ('onion', 'tomato')", token);
            await database.Database.ExecuteSqlRawAsync("UPDATE Ingredients SET DaysFresh = 6, NameEn = NULL, NameEnNormalized = NULL WHERE NameEnNormalized = 'fennel'", token);

            // Recipes that show a weight that changes (sugar), one that goes (mascarpone), days fresh that change (onion) or
            // go (tomato), and two that stay (couscous, and chicken thigh with its own days).
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Users (Id, DisplayName, Role, MailLanguage) VALUES (7, 'Mia', 0, 0)", token);
            foreach (var (recipe, ingredient) in new[] { (1, "sugar"), (2, "italian cream cheese"), (3, "onion"), (4, "tomato"), (5, "couscous"), (6, "chicken thigh") })
            {
                await database.Database.ExecuteSqlAsync(
                    $"INSERT INTO Recipes (Id, AuthorId, Name, NameNormalized, Types, YieldAmount, YieldUnit, StepLayout, SourceKind, CreatedAt, UpdatedAt, Version) VALUES ({recipe}, 7, 'Soup', 'soup', 1, 4, 0, 0, 0, '2026-12-01', '2026-12-01', 1)", token);
                await database.Database.ExecuteSqlAsync(
                    $"INSERT INTO RecipeIngredients (RecipeId, Position, IngredientId, Unit, DontScale) SELECT {recipe}, 0, Id, 0, 0 FROM Ingredients WHERE NameEnNormalized = {ingredient}", token);
            }

            var before = await StampsAsync();
            await migrator.MigrateAsync(target, token);

            Assert.Equal([before[0] + 1, before[1] + 1, before[2] + 1, before[3] + 1, before[4], before[5]], await StampsAsync());
            var stored = await database.Ingredients.AsNoTracking().Where(row => row.NameEnNormalized != null).ToDictionaryAsync(row => row.NameEnNormalized!, token);
            Assert.Null(stored["italian cream cheese"].GramsPerCup);
            Assert.False(await database.Ingredients.AnyAsync(row => row.NameEnNormalized == null && row.DaysFresh != null, token));
            Assert.Equal(59, stored["onion"].DaysFresh);
            Assert.Null(stored["tomato"].DaysFresh);
            Assert.Equal(1, stored["chicken thigh"].DaysFresh);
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
