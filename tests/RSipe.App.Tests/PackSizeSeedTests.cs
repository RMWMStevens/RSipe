using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;
using RSipe.DAL.Seed;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.App.Tests;

/// <summary>
/// The pack-size seed file and the migration that uses it. The migration only adds two columns, so the release before
/// it runs on the new schema (docs/migrations.md, rule 1), and the catalogue's rows stay.
/// </summary>
public sealed class PackSizeSeedTests
{
    private const string Header = "name_en,pack,unit,source\n";

    private static readonly IReadOnlyList<PackSizeSeedRow> Rows = PackSizeSeed.Read(PackSizeSeed.First);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void First_IsTheFileTheMigrationUsed()
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(IngredientSeed.ReadText(PackSizeSeed.First))));

        // A new database runs AddPackSizes again, so an edited file would give it other values than rsipe.com.
        Assert.True(hash == "1bf5414bd130de367ee1ef0dadcd9228aebc97686f46c91bc04cf589a5924e6b",
            $"{PackSizeSeed.First} changed. Put the change in a new seed file with a new migration, and leave this file as it was.");
    }

    [Fact]
    public void Read_EveryNameIsAnIngredientOfTheSeedList_AndNoNameTwice()
    {
        var catalogue = IngredientSeed.Read(IngredientSeed.First).Select(row => row.NameEnNormalized).ToHashSet(StringComparer.Ordinal);

        Assert.NotEmpty(Rows);
        Assert.All(Rows, row => Assert.Contains(row.NameEnNormalized, catalogue));
        Assert.Equal(Rows.Count, Rows.Select(row => row.NameEnNormalized).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public async Task Migrate_ACatalogueWithRows_KeepsThemAndFillsOnlyTheNamedOnes()
    {
        await using var factory = new AppFactory();
        await factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddPackSizes", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO Ingredients (NameEn, NameEnNormalized, LabelsVerified) VALUES ('test root', 'test root', 0)", Token);
            var before = await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM Ingredients").SingleAsync(Token);

            await migrator.MigrateAsync(target, Token);

            var stored = await database.Database.SqlQueryRaw<string>(
                "SELECT NameEnNormalized || ':' || PackAmount || ':' || PackUnit AS \"Value\" FROM Ingredients WHERE PackAmount IS NOT NULL OR PackUnit IS NOT NULL").ToListAsync(Token);
            Assert.Equal(Rows.Select(row => $"{row.NameEnNormalized}:{row.Pack}:{(int)row.Unit}").Order(StringComparer.Ordinal), stored.Order(StringComparer.Ordinal));
            Assert.Equal(before, await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM Ingredients").SingleAsync(Token));
            return 0;
        });
    }

    [Theory]
    [InlineData("wrong,header\nbutter,250,g,AH Roomboter\n")]
    [InlineData(Header + "butter,250,g\n")]
    [InlineData(Header + ",250,g,AH Roomboter\n")]
    [InlineData(Header + "butter,0,g,AH Roomboter\n")]
    [InlineData(Header + "butter,10001,g,AH Roomboter\n")]
    [InlineData(Header + "butter,2.5,g,AH Roomboter\n")]
    [InlineData(Header + "butter,250,kg,AH Roomboter\n")]
    [InlineData(Header + "butter,250,g,\n")]
    [InlineData(Header + "butter,250,g,AH Roomboter, 250 g\n")]
    public void Parse_ABrokenFile_NamesTheProblem(string csv)
    {
        Assert.Throws<InvalidDataException>(() => PackSizeSeed.Parse(csv, "test.csv"));
    }

    [Fact]
    public void Parse_ReadsRows_AndNormalizesTheName()
    {
        var rows = PackSizeSeed.Parse(Header + "Cooking Cream,200,ml,AH Kookroom\r\negg,6,piece,AH Eieren\ngouda,10000,g,AH Kaas\n", "test.csv");

        Assert.Equal(
            [new PackSizeSeedRow("Cooking Cream", 200, Unit.Millilitre, "AH Kookroom"),
                new PackSizeSeedRow("egg", 6, Unit.Piece, "AH Eieren"),
                new PackSizeSeedRow("gouda", 10_000, Unit.Gram, "AH Kaas")],
            rows);
        Assert.Equal(TextNormalizer.Normalize("Cooking Cream"), rows[0].NameEnNormalized);
    }
}
