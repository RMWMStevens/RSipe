using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;

namespace RSipe.App.Tests;

/// <summary>Checks that the tests keep their database in memory, so a test run does not write database files to the disk.</summary>
public sealed class AppFactoryDatabaseTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AppFactory_UsedAndDisposed_LeavesNoDatabaseFile()
    {
        // Looks only for files named after this factory's database, so another test run on the same PC
        // that still writes its own database files in temp cannot fail this test. A database name
        // without a path becomes a file in the current folder, so both folders are searched.
        string name;
        await using (var factory = new AppFactory())
        {
            var connection = new SqliteConnectionStringBuilder(factory.ConnectionString);
            name = connection.DataSource;
            Assert.StartsWith("rsipe-test-", name, StringComparison.Ordinal);
            Assert.Equal(SqliteOpenMode.Memory, connection.Mode);
            await factory.MigrateDatabaseAsync(Token);
            await factory.WithDatabaseAsync(async database => await database.Users.CountAsync(Token));
            Assert.Empty(FilesNamed(name));
        }

        Assert.Empty(FilesNamed(name));
    }

    [Fact]
    public async Task AppFactory_TwoFactoriesAtOnce_KeepTheirRowsApart()
    {
        await using var first = new AppFactory();
        await using var second = new AppFactory();
        await first.MigrateDatabaseAsync(Token);
        await second.MigrateDatabaseAsync(Token);

        await first.WithDatabaseAsync(async database =>
        {
            database.Users.Add(new User { DisplayName = "Jane Example" });
            await database.SaveChangesAsync(Token);
            return 0;
        });

        // The row is read on a later connection, so it also shows that the database outlives each connection.
        Assert.Equal(1, await first.WithDatabaseAsync(database => database.Users.CountAsync(Token)));
        Assert.Equal(0, await second.WithDatabaseAsync(database => database.Users.CountAsync(Token)));
    }

    private static string[] FilesNamed(string name) =>
        [.. Directory.GetFileSystemEntries(Path.GetTempPath(), name + "*"), .. Directory.GetFileSystemEntries(Environment.CurrentDirectory, name + "*")];
}
