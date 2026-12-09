using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.Lib.Text;

namespace RSipe.DAL.Seed;

/// <summary>A row of the grams-per-cup seed file: the ingredient's English name, the grams and where the number comes from.</summary>
public sealed record GramsPerCupRow(string NameEn, int Grams, string Source)
{
    public string NameEnNormalized => TextNormalizer.Normalize(NameEn);
}

/// <summary>
/// Reads the grams-per-cup seed file and writes its values into <c>Ingredients.GramsPerCup</c>. Like
/// <see cref="IngredientSeed"/>, the file never changes once a migration uses it.
/// </summary>
/// <remarks>
/// Columns: <c>name_en,grams_per_cup,source</c>. Fields are split on commas only, so the source holds
/// none. The ingredient is found by its normalized English name; a name that is not in the
/// catalogue changes nothing.
/// </remarks>
public static class GramsPerCupSeed
{
    /// <summary>The seed file the migration <c>AddGramsPerCup</c> uses.</summary>
    public const string First = "20261210-grams-per-cup.csv";

    private const string Header = "name_en,grams_per_cup,source";

    /// <summary>Sets the grams per cup of each ingredient named in the embedded file <paramref name="fileName"/>.</summary>
    public static void Apply(MigrationBuilder migrationBuilder, string fileName)
    {
        foreach (var row in Read(fileName))
        {
            migrationBuilder.UpdateData(
                table: "Ingredients",
                keyColumn: "NameEnNormalized",
                keyValue: row.NameEnNormalized,
                column: "GramsPerCup",
                value: row.Grams);
        }
    }

    /// <summary>Reads the embedded seed file <paramref name="fileName"/>.</summary>
    /// <exception cref="InvalidDataException">The file breaks the format; the message names the line.</exception>
    public static IReadOnlyList<GramsPerCupRow> Read(string fileName) => Parse(IngredientSeed.ReadText(fileName), fileName);

    /// <summary>Reads rows from CSV text; <paramref name="source"/> names it in error messages.</summary>
    public static IReadOnlyList<GramsPerCupRow> Parse(string csv, string source)
    {
        var lines = csv.Split('\n').Select(line => line.TrimEnd('\r')).ToList();
        if (lines[^1].Length == 0)
            lines.RemoveAt(lines.Count - 1);
        if (lines.Count == 0 || lines[0] != Header)
            throw new InvalidDataException($"{source}: the first line must be '{Header}'.");

        var rows = new List<GramsPerCupRow>(lines.Count - 1);
        for (var index = 1; index < lines.Count; index++)
        {
            var fields = lines[index].Split(',');
            if (fields.Length != 3)
                throw new InvalidDataException($"{source}, line {index + 1}: {fields.Length} fields instead of 3.");
            if (fields[0].Length == 0)
                throw new InvalidDataException($"{source}, line {index + 1}: name_en is empty.");
            if (!int.TryParse(fields[1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var grams) || grams is < 1 or > 1000)
                throw new InvalidDataException($"{source}, line {index + 1}: grams_per_cup '{fields[1]}' is not a whole number from 1 to 1000.");
            if (fields[2].Length == 0)
                throw new InvalidDataException($"{source}, line {index + 1}: the source is empty.");

            rows.Add(new GramsPerCupRow(fields[0], grams, fields[2]));
        }

        return rows;
    }
}
