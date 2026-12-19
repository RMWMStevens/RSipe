using System.Globalization;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.Lib.Recipes;
using RSipe.Lib.Swaps;

namespace RSipe.DAL.Seed;

/// <summary>
/// Reads a swaps seed file and writes its rows into <c>IngredientSwaps</c>. Like <see cref="IngredientSeed"/>, a file never
/// changes once a migration uses it. A seed only adds rows: the admin keeps the table after that, so a later seed never
/// overwrites an edit.
/// </summary>
/// <remarks>
/// Columns: <c>from_en,to_en,factor,unit,tip_en,tip_nl</c>. Fields are split on commas only, so a tip holds no comma and no quote. The
/// ingredients are found by their normalized English name, and a name that is not in the catalogue stops the migration. The
/// rows of one <c>from_en</c> are in preference order. The unit is one of <c>g kg ml l tbsp tsp piece pinch</c>, or empty
/// for the line's own unit.
/// </remarks>
public static class SwapSeed
{
    /// <summary>The seed file the migration <c>AddIngredientSwaps</c> uses.</summary>
    public const string First = "20261215-swaps.csv";

    /// <summary>The ingredient seed file with the plant ingredients the swaps need, which the same migration inserts.</summary>
    public const string PlantIngredients = "20261215-plant-ingredients.csv";

    private const string Header = "from_en,to_en,factor,unit,tip_en,tip_nl";

    private static readonly Dictionary<string, Unit> Units = new(StringComparer.Ordinal)
    {
        ["g"] = Unit.Gram,
        ["kg"] = Unit.Kilogram,
        ["ml"] = Unit.Millilitre,
        ["l"] = Unit.Litre,
        ["tbsp"] = Unit.Tablespoon,
        ["tsp"] = Unit.Teaspoon,
        ["piece"] = Unit.Piece,
        ["pinch"] = Unit.Pinch,
    };

    /// <summary>
    /// Inserts the rows of the embedded seed file <paramref name="fileName"/>. Only for a migration: it names the table as
    /// <c>AddIngredientSwaps</c> made it.
    /// </summary>
    public static void Insert(MigrationBuilder migrationBuilder, string fileName)
    {
        foreach (var row in Read(fileName))
        {
            migrationBuilder.Sql(
                "INSERT INTO \"IngredientSwaps\" (\"FromIngredientId\", \"ToIngredientId\", \"Factor\", \"Unit\", \"TipNl\", \"TipEn\", \"Position\") VALUES ("
                + $"(SELECT \"Id\" FROM \"Ingredients\" WHERE \"NameEnNormalized\" = {Quote(row.FromEnNormalized)}), "
                + $"(SELECT \"Id\" FROM \"Ingredients\" WHERE \"NameEnNormalized\" = {Quote(row.ToEnNormalized)}), "
                + $"{Quote(row.Factor.ToString(CultureInfo.InvariantCulture))}, "
                + $"{(row.Unit is { } unit ? ((int)unit).ToString(CultureInfo.InvariantCulture) : "NULL")}, "
                + $"{Quote(row.TipNl)}, {Quote(row.TipEn)}, {row.Position.ToString(CultureInfo.InvariantCulture)});");
        }
    }

    /// <summary>
    /// Adds the ingredients of the embedded ingredient seed file <paramref name="fileName"/> that the catalogue does not have
    /// yet, with their labels verified. A member may have typed one of the names already (an unverified row): the unique names
    /// would then stop the migration, so that row takes the seed's labels and is marked verified, and in the other language it
    /// gets the seed's name instead of the one the member typed, unless another row holds the seed's name. When two typed rows share one ingredient, each holds one of its names: the row
    /// with the English name is the one the swaps find, and both take the labels. A row that is verified already stays as it
    /// is. Only for a migration: it names the columns as <c>AddIngredientSwaps</c> found them. With <paramref name="leaveAdminWork"/>
    /// (for a migration after <c>AddIngredientAdmin</c>, which made <c>RemovedIngredients</c>), a seed row whose name an earlier
    /// removal holds is skipped, and so is a row with <c>EditedByAdminAt</c>, also one that is not verified (docs/migrations.md, rule 5).
    /// </summary>
    public static void InsertIngredients(MigrationBuilder migrationBuilder, string fileName, bool leaveAdminWork = false)
    {
        foreach (var row in IngredientSeed.Read(fileName))
        {
            var labels = $"{(int)row.Diet}, {(int)row.Allergens}, {(int)row.Section}, {(row.IsStaple ? 1 : 0)}";
            var taken = $"\"NameNlNormalized\" = {Quote(row.NameNlNormalized)} OR \"NameEnNormalized\" = {Quote(row.NameEnNormalized)}";
            var removed = leaveAdminWork ? $" AND NOT EXISTS (SELECT 1 FROM \"RemovedIngredients\" WHERE {taken})" : "";
            var edited = leaveAdminWork ? " AND \"EditedByAdminAt\" IS NULL" : "";
            migrationBuilder.Sql(
                "INSERT INTO \"Ingredients\" (\"NameNl\", \"PluralNl\", \"NameEn\", \"PluralEn\", \"NameNlNormalized\", \"NameEnNormalized\", \"Diet\", \"Allergens\", \"Section\", \"IsStaple\", \"LabelsVerified\") "
                + $"SELECT {Quote(row.NameNl)}, {Quote(row.PluralNl)}, {Quote(row.NameEn)}, {Quote(row.PluralEn)}, {Quote(row.NameNlNormalized)}, {Quote(row.NameEnNormalized)}, {labels}, 1 "
                + $"WHERE NOT EXISTS (SELECT 1 FROM \"Ingredients\" WHERE {taken}){removed};");
            // A typed row found by one name takes the seed's name in the other language, unless another row holds that name already:
            // then that row is the one the swaps find, and both rows take the labels below.
            migrationBuilder.Sql(
                $"UPDATE \"Ingredients\" SET \"NameEn\" = {Quote(row.NameEn)}, \"NameEnNormalized\" = {Quote(row.NameEnNormalized)} "
                + $"WHERE \"NameNlNormalized\" = {Quote(row.NameNlNormalized)} AND \"LabelsVerified\" = 0 "
                + $"AND NOT EXISTS (SELECT 1 FROM \"Ingredients\" other WHERE other.\"NameEnNormalized\" = {Quote(row.NameEnNormalized)}){edited}{removed};");
            migrationBuilder.Sql(
                $"UPDATE \"Ingredients\" SET \"NameNl\" = {Quote(row.NameNl)}, \"NameNlNormalized\" = {Quote(row.NameNlNormalized)} "
                + $"WHERE \"NameEnNormalized\" = {Quote(row.NameEnNormalized)} AND \"LabelsVerified\" = 0 "
                + $"AND NOT EXISTS (SELECT 1 FROM \"Ingredients\" other WHERE other.\"NameNlNormalized\" = {Quote(row.NameNlNormalized)}){edited}{removed};");
            migrationBuilder.Sql(
                "UPDATE \"Ingredients\" SET "
                + $"\"Diet\" = {(int)row.Diet}, \"Allergens\" = {(int)row.Allergens}, \"Section\" = {(int)row.Section}, \"IsStaple\" = {(row.IsStaple ? 1 : 0)}, \"LabelsVerified\" = 1 "
                + $"WHERE ({taken}) AND \"LabelsVerified\" = 0{edited}{removed};");
        }
    }

    /// <summary>Reads the embedded seed file <paramref name="fileName"/>.</summary>
    /// <exception cref="InvalidDataException">The file breaks the format; the message names the line.</exception>
    public static IReadOnlyList<SwapSeedRow> Read(string fileName) => Parse(IngredientSeed.ReadText(fileName), fileName);

    /// <summary>Reads rows from CSV text; <paramref name="source"/> names it in error messages.</summary>
    public static IReadOnlyList<SwapSeedRow> Parse(string csv, string source)
    {
        var perFrom = new Dictionary<string, int>(StringComparer.Ordinal);
        var pairs = new HashSet<(string, string)>();
        return SeedCsv.Parse(csv, source, Header, 6, (fields, line) =>
        {
            if (fields[1].Length == 0)
            {
                throw new InvalidDataException($"{source}, line {line}: to_en is empty.");
            }
            if (!decimal.TryParse(fields[2], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var factor))
            {
                throw new InvalidDataException($"{source}, line {line}: factor '{fields[2]}' is not a number.");
            }

            Unit? unit = null;
            if (fields[3].Length > 0)
            {
                unit = Units.TryGetValue(fields[3], out var found)
                    ? found
                    : throw new InvalidDataException($"{source}, line {line}: unit '{fields[3]}' is not one of {string.Join(", ", Units.Keys)}.");
            }

            var row = new SwapSeedRow(fields[0], fields[1], factor, unit, Tip(fields[4]), Tip(fields[5]), 0);
            if (row.FromEnNormalized == row.ToEnNormalized)
            {
                throw new InvalidDataException($"{source}, line {line}: {SwapProblem.SameIngredient}.");
            }
            if (SwapRules.Check(new SwapChange(factor, unit, row.TipNl, row.TipEn)) is { } problem)
            {
                throw new InvalidDataException($"{source}, line {line}: {problem}.");
            }
            if (!pairs.Add((row.FromEnNormalized, row.ToEnNormalized)))
            {
                throw new InvalidDataException($"{source}, line {line}: the pair '{row.FromEn}' to '{row.ToEn}' is there twice.");
            }

            perFrom.TryGetValue(row.FromEnNormalized, out var position);
            perFrom[row.FromEnNormalized] = position + 1;
            return row with { Position = position };
        });
    }

    private static string? Tip(string field) => field.Length > 0 ? field : null;

    // A SQL text with its single quotes doubled, or NULL.
    private static string Quote(string? text) => text is null ? "NULL" : "'" + text.Replace("'", "''", StringComparison.Ordinal) + "'";
}
