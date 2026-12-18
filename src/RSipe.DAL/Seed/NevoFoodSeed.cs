using System.Globalization;
using Microsoft.EntityFrameworkCore.Migrations;

namespace RSipe.DAL.Seed;

/// <summary>
/// Reads the NEVO seed file and inserts its foods into <c>NevoFoods</c>. The file holds the NEVO 2025/9.0 table (RIVM)
/// reduced to the code, both names and the four values per 100 g, in NEVO's own order and with NEVO's own numbers. Like
/// <see cref="IngredientSeed"/>, the file never changes once a migration uses it.
/// </summary>
/// <remarks>
/// Columns: <c>nevo_code|name_nl|name_en|kcal|protein_g|carbohydrate_g|fat_g</c>, split on <c>|</c> as NEVO's own file is.
/// Numbers use a point as the decimal separator.
/// </remarks>
public static class NevoFoodSeed
{
    /// <summary>The seed file the migration <c>AddNutrition</c> uses.</summary>
    public const string First = "20261218-nevo-foods.csv";

    private const string Header = "nevo_code|name_nl|name_en|kcal|protein_g|carbohydrate_g|fat_g";

    /// <summary>Inserts the foods of the embedded file <paramref name="fileName"/> into <c>NevoFoods</c>.</summary>
    public static void Insert(MigrationBuilder migrationBuilder, string fileName)
    {
        var rows = Read(fileName);
        var values = new object[rows.Count, 7];
        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            values[index, 0] = row.Code;
            values[index, 1] = row.NameNl;
            values[index, 2] = row.NameEn;
            values[index, 3] = row.Kcal;
            values[index, 4] = row.Protein;
            values[index, 5] = row.Carbohydrate;
            values[index, 6] = row.Fat;
        }

        migrationBuilder.InsertData(
            table: "NevoFoods",
            columns: ["Code", "NameNl", "NameEn", "Kcal", "Protein", "Carbohydrate", "Fat"],
            columnTypes: ["INTEGER", "TEXT", "TEXT", "TEXT", "TEXT", "TEXT", "TEXT"],
            values: values);
    }

    /// <summary>Reads the embedded seed file <paramref name="fileName"/>.</summary>
    /// <exception cref="InvalidDataException">The file breaks the format; the message names the line.</exception>
    public static IReadOnlyList<NevoFoodSeedRow> Read(string fileName) => Parse(IngredientSeed.ReadText(fileName), fileName);

    /// <summary>Reads rows from text; <paramref name="source"/> names it in error messages.</summary>
    /// <exception cref="InvalidDataException">The header or a line breaks the format, or a code comes twice.</exception>
    public static IReadOnlyList<NevoFoodSeedRow> Parse(string text, string source)
    {
        var lines = text.Split('\n').Select(line => line.TrimEnd('\r')).ToList();
        if (lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }
        if (lines.Count == 0 || lines[0] != Header)
            throw new InvalidDataException($"{source}: the first line must be '{Header}'.");

        var rows = new List<NevoFoodSeedRow>(lines.Count - 1);
        var codes = new HashSet<int>();
        for (var index = 1; index < lines.Count; index++)
        {
            var number = index + 1;
            var fields = lines[index].Split('|');
            if (fields.Length != 7)
                throw new InvalidDataException($"{source}, line {number}: {fields.Length} fields instead of 7.");
            if (!int.TryParse(fields[0], NumberStyles.None, CultureInfo.InvariantCulture, out var code) || !codes.Add(code))
                throw new InvalidDataException($"{source}, line {number}: nevo_code '{fields[0]}' is not a new whole number.");
            if (fields[1].Length == 0 || fields[2].Length == 0)
                throw new InvalidDataException($"{source}, line {number}: a name is empty.");

            rows.Add(new NevoFoodSeedRow(code, fields[1], fields[2], Number(fields[3], source, number), Number(fields[4], source, number), Number(fields[5], source, number), Number(fields[6], source, number)));
        }

        return rows;
    }

    private static decimal Number(string text, string source, int line) =>
        decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new InvalidDataException($"{source}, line {line}: '{text}' is not a number.");
}
