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
/// Columns: <c>from_en,to_en,factor,unit,tip_en,tip_nl</c>. Fields are split on commas only, so a tip holds none. The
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

    /// <summary>Reads the embedded seed file <paramref name="fileName"/>.</summary>
    /// <exception cref="InvalidDataException">The file breaks the format; the message names the line.</exception>
    public static IReadOnlyList<SwapSeedRow> Read(string fileName) => Parse(IngredientSeed.ReadText(fileName), fileName);

    /// <summary>Reads rows from CSV text; <paramref name="source"/> names it in error messages.</summary>
    public static IReadOnlyList<SwapSeedRow> Parse(string csv, string source)
    {
        var lines = SeedCsv.Rows(csv, source, Header);
        var rows = new List<SwapSeedRow>(lines.Count);
        var perFrom = new Dictionary<string, int>(StringComparer.Ordinal);
        var pairs = new HashSet<(string, string)>();
        for (var index = 0; index < lines.Count; index++)
        {
            var line = index + 2;
            var fields = lines[index].Split(',');
            if (fields.Length != 6)
            {
                throw new InvalidDataException($"{source}, line {line}: {fields.Length} fields instead of 6.");
            }
            if (fields[0].Length == 0 || fields[1].Length == 0)
            {
                throw new InvalidDataException($"{source}, line {line}: from_en and to_en must not be empty.");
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
            if (SwapRules.Check(new SwapSave(row.FromEnNormalized == row.ToEnNormalized ? 1 : 0, 1, factor, unit, row.TipNl, row.TipEn)) is { } problem)
            {
                throw new InvalidDataException($"{source}, line {line}: {problem}.");
            }
            if (!pairs.Add((row.FromEnNormalized, row.ToEnNormalized)))
            {
                throw new InvalidDataException($"{source}, line {line}: the pair '{row.FromEn}' to '{row.ToEn}' is there twice.");
            }

            perFrom.TryGetValue(row.FromEnNormalized, out var position);
            perFrom[row.FromEnNormalized] = position + 1;
            rows.Add(row with { Position = position });
        }

        return rows;
    }

    private static string? Tip(string field) => field.Length > 0 ? field : null;

    // A SQL text with its single quotes doubled, or NULL.
    private static string Quote(string? text) => text is null ? "NULL" : "'" + text.Replace("'", "''", StringComparison.Ordinal) + "'";
}
