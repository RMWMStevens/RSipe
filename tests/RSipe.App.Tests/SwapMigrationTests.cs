using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;
using RSipe.DAL.Seed;

namespace RSipe.App.Tests;

/// <summary>
/// The swaps migration adds a table and new catalogue rows only, so the release before it runs on the new schema
/// (docs/migrations.md, rule 1), and a database with data keeps all of it.
/// </summary>
public sealed class SwapMigrationTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Migration_AddsTheSwapsTable_AndKeepsTheDataOfAFilledDatabase()
    {
        await using var factory = new AppFactory();
        await factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddIngredientSwaps", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            var before = await TablesAsync(database);
            var ingredientsBefore = await CountAsync(database, "Ingredients");
            Assert.DoesNotContain("IngredientSwaps", before.Keys);

            await database.Database.ExecuteSqlRawAsync("INSERT INTO Users (Id, DisplayName, Role, MailLanguage) VALUES (7, 'Mia', 0, 0)", Token);
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO Recipes (Id, AuthorId, Name, NameNormalized, Types, YieldAmount, YieldUnit, StepLayout, SourceKind, CreatedAt, UpdatedAt, Version) " +
                "VALUES (3, 7, 'Soup', 'soup', 1, 4, 0, 0, 0, '2026-12-01', '2026-12-01', 1)", Token);

            // Members typed plant ingredients before: the unique names do not stop the migration, and the swaps still find each ingredient.
            // One row has the Dutch name and another English name ("oat milk"); two rows each hold one name of the soy drink.
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO Ingredients (NameNl, NameNlNormalized, NameEn, NameEnNormalized, LabelsVerified) VALUES ('haverdrink', 'haverdrink', 'oat milk', 'oat milk', 0)", Token);
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Ingredients (NameNl, NameNlNormalized, LabelsVerified) VALUES ('sojadrink', 'sojadrink', 0)", Token);
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Ingredients (NameEn, NameEnNormalized, LabelsVerified) VALUES ('soy drink', 'soy drink', 0)", Token);
            // A row with only the English name, and no other row holding the Dutch name: it takes the Dutch name of the seed.
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Ingredients (NameEn, NameEnNormalized, LabelsVerified) VALUES ('vegan pesto', 'vegan pesto', 0)", Token);
            ingredientsBefore += 4;

            await migrator.MigrateAsync(target, Token);
            var after = await TablesAsync(database);
            Assert.Equal(1, await database.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS \"Value\" FROM Ingredients WHERE NameNlNormalized = 'haverdrink' AND NameEnNormalized = 'oat drink' AND LabelsVerified = 1 AND Allergens = 1 AND Diet = 1").SingleAsync(Token));
            Assert.Equal(2, await database.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS \"Value\" FROM Ingredients WHERE (NameNlNormalized = 'sojadrink' OR NameEnNormalized = 'soy drink') AND LabelsVerified = 1 AND Allergens = 32 AND Diet = 1").SingleAsync(Token));

            Assert.Equal(1, await database.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS \"Value\" FROM Ingredients WHERE NameEnNormalized = 'vegan pesto' AND NameNlNormalized = 'vegan pesto' AND LabelsVerified = 1 AND Allergens = 128").SingleAsync(Token));

            // Every table keeps its columns, and only IngredientSwaps is new.
            foreach (var (table, columns) in before.Where(pair => pair.Key != "__EFMigrationsHistory"))
            {
                Assert.Equal(columns, after[table]);
            }
            Assert.Equal(["IngredientSwaps"], after.Keys.Except(before.Keys));
            Assert.Equal(1, await CountAsync(database, "Recipes"));
            Assert.Equal(ingredientsBefore + IngredientSeed.Read(SwapSeed.PlantIngredients).Count - 3, await CountAsync(database, "Ingredients"));
            Assert.Equal(SwapSeed.Read(SwapSeed.First).Count, await CountAsync(database, "IngredientSwaps"));
            return 0;
        });
    }

    private static async Task<int> CountAsync(DbContext database, string table) =>
        table switch
        {
            "Ingredients" => await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM Ingredients").SingleAsync(Token),
            "IngredientSwaps" => await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM IngredientSwaps").SingleAsync(Token),
            _ => await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM Recipes WHERE Id = 3 AND Name = 'Soup'").SingleAsync(Token),
        };

    // Each table with its columns: name, type and "not null".
    private static async Task<Dictionary<string, string>> TablesAsync(DbContext database)
    {
        var connection = database.Database.GetDbConnection();
        await connection.OpenAsync(Token);
        try
        {
            var tables = new Dictionary<string, string>(StringComparer.Ordinal);
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT m.name, (SELECT group_concat(c.name || ':' || c.type || ':' || c."notnull", ';') FROM pragma_table_info(m.name) c)
                FROM sqlite_master m
                WHERE m.type = 'table' AND m.name NOT LIKE 'sqlite_%'
                """;
            await using var reader = await command.ExecuteReaderAsync(Token);
            while (await reader.ReadAsync(Token))
            {
                tables[reader.GetString(0)] = reader.GetString(1);
            }

            return tables;
        }
        finally
        {
            await connection.CloseAsync();
        }
    }
}
