using System.Globalization;
using Microsoft.EntityFrameworkCore.Migrations;

namespace RSipe.DAL.Seed;

/// <summary>
/// Reads the grams-per-piece seed file and writes its values into <c>Ingredients.GramsPerPiece</c>. Like
/// <see cref="IngredientSeed"/>, the file never changes once a migration uses it.
/// </summary>
/// <remarks>
/// Columns: <c>name_en,grams_per_piece,confidence,source</c>. The numbers are estimates of the weight of one typical piece,
/// and the confidence (<c>high</c>, <c>medium</c> or <c>low</c>) says how sure the estimate is. Fields are split on commas
/// only, so the source holds no comma and no quote. The ingredient is found by its normalized English name; a name that is not
/// in the catalogue changes nothing.
/// </remarks>
public static class GramsPerPieceSeed
{
    /// <summary>The seed file the migration <c>AddNutrition</c> uses.</summary>
    public const string First = "20261218-grams-per-piece.csv";

    /// <summary>The seed file the migration <c>FixNevoLinks</c> uses: the weights it changes.</summary>
    public const string Fixes = "20261218-grams-per-piece-fixes.csv";

    /// <summary>The seed file the migration <c>AddNevoAdditions</c> uses: the weights of the ingredients it adds that are counted in pieces.</summary>
    public const string Additions = "20261219-nevo-additions-grams-per-piece.csv";

    /// <summary>The seed file the migration <c>AddDutchIngredients</c> uses: the weights of new rows, and the ones it adds or changes on older rows.</summary>
    public const string Dutch = "20261222-dutch-grams-per-piece.csv";

    private const string Header = "name_en,grams_per_piece,confidence,source";

    // The seed's own limit: a file that a migration already used must keep loading if the admin rule changes later.
    private const int SeedMax = 2000;

    /// <summary>
    /// Sets the grams per piece of each ingredient named in the embedded file <paramref name="fileName"/>. A row the admin has
    /// edited, and a name that an earlier removal holds, stays as it is (docs/migrations.md, rule 5).
    /// </summary>
    public static void Apply(MigrationBuilder migrationBuilder, string fileName)
    {
        foreach (var row in Read(fileName))
        {
            var name = row.NameEnNormalized.Replace("'", "''", StringComparison.Ordinal);
            migrationBuilder.Sql(
                $"UPDATE \"Ingredients\" SET \"GramsPerPiece\" = '{row.Grams.ToString(CultureInfo.InvariantCulture)}' WHERE \"NameEnNormalized\" = '{name}' AND \"EditedByAdminAt\" IS NULL " +
                $"AND NOT EXISTS (SELECT 1 FROM \"RemovedIngredients\" WHERE \"NameEnNormalized\" = '{name}');");
        }
    }

    /// <summary>Reads the embedded seed file <paramref name="fileName"/>.</summary>
    /// <exception cref="InvalidDataException">The file breaks the format; the message names the line.</exception>
    public static IReadOnlyList<GramsPerPieceSeedRow> Read(string fileName) => Parse(IngredientSeed.ReadText(fileName), fileName);

    /// <summary>Reads rows from CSV text; <paramref name="source"/> names it in error messages.</summary>
    public static IReadOnlyList<GramsPerPieceSeedRow> Parse(string csv, string source) =>
        SeedCsv.Parse(csv, source, Header, 4, (fields, line) =>
        {
            if (!decimal.TryParse(fields[1], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var grams) || grams <= 0 || grams > SeedMax)
                throw new InvalidDataException($"{source}, line {line}: grams_per_piece '{fields[1]}' is not a number above 0 and up to {SeedMax}.");
            if (fields[2] is not ("high" or "medium" or "low"))
                throw new InvalidDataException($"{source}, line {line}: confidence '{fields[2]}' is not high, medium or low.");
            if (fields[3].Length == 0)
                throw new InvalidDataException($"{source}, line {line}: the source is empty.");

            return new GramsPerPieceSeedRow(fields[0], grams, fields[2], fields[3]);
        });
}
