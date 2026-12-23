using Microsoft.EntityFrameworkCore.Migrations;

namespace RSipe.DAL.Seed;

/// <summary>The SQL that the seed files share. Shipped migrations run it, so its text must not change.</summary>
internal static class SeedSql
{
    /// <summary>
    /// Writes <paramref name="setClause"/> into the ingredient with this normalized English name. A row the admin has edited,
    /// and a name that an earlier removal holds, stays as it is (docs/migrations.md, rule 5).
    /// </summary>
    public static void UpdateUnedited(MigrationBuilder migrationBuilder, string nameEnNormalized, string setClause)
    {
        var name = nameEnNormalized.Replace("'", "''", StringComparison.Ordinal);
        migrationBuilder.Sql(
            $"UPDATE \"Ingredients\" SET {setClause} WHERE \"NameEnNormalized\" = '{name}' AND \"EditedByAdminAt\" IS NULL " +
            $"AND NOT EXISTS (SELECT 1 FROM \"RemovedIngredients\" WHERE \"NameEnNormalized\" = '{name}');");
    }
}
