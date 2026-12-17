using Microsoft.EntityFrameworkCore;

namespace RSipe.App.Tests.Support;

/// <summary>Reads a database's tables with their columns, for the migration tests that compare the schema before and after.</summary>
internal static class MigrationSchema
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Returns each table with its columns: name, type and "not null".</summary>
    public static async Task<Dictionary<string, string>> TablesAsync(DbContext database)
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

    /// <summary>Returns each table with its columns: name, type, not null, default and primary key, plus its foreign keys.</summary>
    public static async Task<Dictionary<string, string>> SchemaAsync(DbContext database)
    {
        var connection = database.Database.GetDbConnection();
        await connection.OpenAsync(Token);
        try
        {
            var schema = new Dictionary<string, string>(StringComparer.Ordinal);
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT m.name,
                    (SELECT group_concat(c.name || ':' || c.type || ':' || c."notnull" || ':' || ifnull(c.dflt_value, '') || ':' || c.pk, ';') FROM pragma_table_info(m.name) c),
                    (SELECT ifnull(group_concat(f."from" || '>' || f."table" || '.' || f."to" || ':' || f.on_delete, ';'), '') FROM pragma_foreign_key_list(m.name) f)
                FROM sqlite_master m
                WHERE m.type = 'table' AND m.name NOT LIKE 'sqlite_%'
                """;
            await using var reader = await command.ExecuteReaderAsync(Token);
            while (await reader.ReadAsync(Token))
            {
                schema[reader.GetString(0)] = $"{reader.GetString(1)}|{reader.GetString(2)}";
            }

            return schema;
        }
        finally
        {
            await connection.CloseAsync();
        }
    }
}
