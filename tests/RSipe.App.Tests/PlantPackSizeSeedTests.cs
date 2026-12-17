using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;
using RSipe.DAL.Seed;

namespace RSipe.App.Tests;

/// <summary>
/// The pack sizes of the plant ingredients that the swaps added, and the migration that writes them. Like the first
/// pack-size file (<see cref="PackSizeSeedTests"/>), a file never changes once a migration uses it.
/// </summary>
public sealed class PlantPackSizeSeedTests
{
    private static readonly IReadOnlyList<PackSizeSeedRow> Rows = PackSizeSeed.Read(PackSizeSeed.PlantIngredients);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void PlantIngredients_IsTheFileTheMigrationUsed()
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(IngredientSeed.ReadText(PackSizeSeed.PlantIngredients))));

        // A new database runs AddPlantPackSizes again, so an edited file would give it other values than rsipe.com.
        Assert.True(hash == "8d74a7b75ae6f3b36317866f7591231073060ea6ff23c483538546de0190748f",
            $"{PackSizeSeed.PlantIngredients} changed. Put the change in a new seed file with a new migration, and leave this file as it was.");
    }

    [Fact]
    public void Read_EveryNameIsAPlantIngredient_AndNoNameTwice()
    {
        var plant = IngredientSeed.Read(SwapSeed.PlantIngredients).Select(row => row.NameEnNormalized).ToHashSet(StringComparer.Ordinal);

        Assert.NotEmpty(Rows);
        Assert.All(Rows, row => Assert.Contains(row.NameEnNormalized, plant));
        Assert.Equal(Rows.Count, Rows.Select(row => row.NameEnNormalized).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public async Task Migrate_FillsThePackOfEachNamedPlantIngredient()
    {
        await using var factory = new AppFactory();
        await factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddPlantPackSizes", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            var before = await PacksAsync(database, Rows);
            Assert.All(before, pack => Assert.EndsWith("::", pack, StringComparison.Ordinal));

            await migrator.MigrateAsync(target, Token);

            var after = await PacksAsync(database, Rows);
            Assert.Equal(Rows.Select(row => $"{row.NameEnNormalized}:{row.Pack}:{(int)row.Unit}").Order(StringComparer.Ordinal), after.Order(StringComparer.Ordinal));
            return 0;
        });
    }

    // One text per named ingredient: "name:pack:unit", with nothing between the colons when it has no pack.
    private static async Task<List<string>> PacksAsync(DbContext database, IReadOnlyList<PackSizeSeedRow> rows)
    {
        var all = await database.Database.SqlQueryRaw<string>(
            "SELECT NameEnNormalized || ':' || COALESCE(PackAmount, '') || ':' || COALESCE(PackUnit, '') AS \"Value\" FROM Ingredients WHERE NameEnNormalized IS NOT NULL").ToListAsync(Token);
        var names = rows.Select(row => row.NameEnNormalized + ":").ToList();
        var stored = all.Where(pack => names.Any(name => pack.StartsWith(name, StringComparison.Ordinal))).ToList();
        Assert.Equal(rows.Count, stored.Count);
        return stored;
    }
}
