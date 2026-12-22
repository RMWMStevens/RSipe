using Microsoft.EntityFrameworkCore.Migrations;

namespace RSipe.DAL.Seed;

/// <summary>
/// Reads a label-changes seed file and writes the diet and allergens of ingredients that are in the catalogue already. Like
/// <see cref="IngredientSeed"/>, a file never changes once a migration uses it.
/// </summary>
/// <remarks>
/// Columns: <c>name_en,diet,allergens,reason</c>, with the diet and allergen codes of <see cref="IngredientSeed"/>. Fields are
/// split on commas only, so a reason holds no comma and no quote. The ingredient is found by its normalized English name; a name
/// that is not in the catalogue changes nothing. A migration that uses it raises the stamps of the recipes first
/// (<see cref="RecipeStamps"/>).
/// </remarks>
public static class LabelChangeSeed
{
    /// <summary>The seed file the migration <c>AddDutchIngredients</c> uses.</summary>
    public const string Dutch = "20261222-label-changes.csv";

    private const string Header = "name_en,diet,allergens,reason";

    /// <summary>
    /// Sets the diet and allergens of each ingredient named in the embedded file <paramref name="fileName"/>. A row the admin has
    /// edited, and a name that an earlier removal holds, stays as it is (docs/migrations.md, rule 5).
    /// </summary>
    public static void Apply(MigrationBuilder migrationBuilder, string fileName)
    {
        foreach (var row in Read(fileName))
        {
            var name = row.NameEnNormalized.Replace("'", "''", StringComparison.Ordinal);
            migrationBuilder.Sql(
                $"UPDATE \"Ingredients\" SET \"Diet\" = {(int)row.Diet}, \"Allergens\" = {(int)row.Allergens} WHERE \"NameEnNormalized\" = '{name}' AND \"EditedByAdminAt\" IS NULL " +
                $"AND NOT EXISTS (SELECT 1 FROM \"RemovedIngredients\" WHERE \"NameEnNormalized\" = '{name}');");
        }
    }

    /// <summary>Reads the embedded seed file <paramref name="fileName"/>.</summary>
    /// <exception cref="InvalidDataException">The file breaks the format; the message names the line.</exception>
    public static IReadOnlyList<LabelChangeSeedRow> Read(string fileName) => Parse(IngredientSeed.ReadText(fileName), fileName);

    /// <summary>Reads rows from CSV text; <paramref name="source"/> names it in error messages.</summary>
    public static IReadOnlyList<LabelChangeSeedRow> Parse(string csv, string source) =>
        SeedCsv.Parse(csv, source, Header, 4, (fields, line) =>
        {
            if (fields[3].Length == 0)
                throw new InvalidDataException($"{source}, line {line}: the reason is empty.");

            var (diet, allergens) = IngredientSeed.ReadLabels(fields[1], fields[2], source, line);
            return new LabelChangeSeedRow(fields[0], diet, allergens, fields[3]);
        });
}
