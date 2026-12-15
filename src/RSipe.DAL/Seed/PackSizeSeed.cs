using System.Globalization;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.Lib.Recipes;

namespace RSipe.DAL.Seed;

/// <summary>
/// Reads the pack-size seed file and writes its values into <c>Ingredients.PackAmount</c> and <c>PackUnit</c>. Like
/// <see cref="IngredientSeed"/>, the file never changes once a migration uses it.
/// </summary>
/// <remarks>
/// Columns: <c>name_en,pack,unit,source</c>, the unit <c>g</c>, <c>ml</c> or <c>piece</c>. Fields are split on commas
/// only, so the source holds none. The ingredient is found by its normalized English name; a name that is not in the
/// catalogue changes nothing.
/// </remarks>
public static class PackSizeSeed
{
    /// <summary>The seed file the migration <c>AddPackSizes</c> uses.</summary>
    public const string First = "20261215-pack-sizes.csv";

    private const string Header = "name_en,pack,unit,source";

    /// <summary>
    /// Sets the pack size of each ingredient named in the embedded file <paramref name="fileName"/>. It overwrites a
    /// value that is there, so a later file can change one.
    /// </summary>
    public static void Apply(MigrationBuilder migrationBuilder, string fileName)
    {
        foreach (var row in Read(fileName))
        {
            migrationBuilder.UpdateData(
                table: "Ingredients",
                keyColumn: "NameEnNormalized",
                keyValue: row.NameEnNormalized,
                columns: ["PackAmount", "PackUnit"],
                values: [row.Pack, (int)row.Unit]);
        }
    }

    /// <summary>Reads the embedded seed file <paramref name="fileName"/>.</summary>
    /// <exception cref="InvalidDataException">The file breaks the format; the message names the line.</exception>
    public static IReadOnlyList<PackSizeSeedRow> Read(string fileName) => Parse(IngredientSeed.ReadText(fileName), fileName);

    /// <summary>Reads rows from CSV text; <paramref name="source"/> names it in error messages.</summary>
    public static IReadOnlyList<PackSizeSeedRow> Parse(string csv, string source)
    {
        var lines = SeedCsv.Rows(csv, source, Header);
        var rows = new List<PackSizeSeedRow>(lines.Count);
        for (var index = 0; index < lines.Count; index++)
        {
            var line = index + 2;
            var fields = lines[index].Split(',');
            if (fields.Length != 4)
                throw new InvalidDataException($"{source}, line {line}: {fields.Length} fields instead of 4.");
            if (fields[0].Length == 0)
                throw new InvalidDataException($"{source}, line {line}: name_en is empty.");
            if (!int.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out var pack) || pack is < 1 or > 10_000)
                throw new InvalidDataException($"{source}, line {line}: pack '{fields[1]}' is not a whole number from 1 to 10000.");
            var unit = fields[2] switch
            {
                "g" => Unit.Gram,
                "ml" => Unit.Millilitre,
                "piece" => Unit.Piece,
                _ => throw new InvalidDataException($"{source}, line {line}: unit '{fields[2]}' is not g, ml or piece."),
            };
            if (fields[3].Length == 0)
                throw new InvalidDataException($"{source}, line {line}: the source is empty.");

            rows.Add(new PackSizeSeedRow(fields[0], pack, unit, fields[3]));
        }

        return rows;
    }
}
