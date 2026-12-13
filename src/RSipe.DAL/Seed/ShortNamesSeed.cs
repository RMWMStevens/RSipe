using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.Lib.Recipes;

namespace RSipe.DAL.Seed;

/// <summary>
/// Reads the short-names seed file and writes its words into <c>Ingredients.ShortNames</c>. Like
/// <see cref="IngredientSeed"/>, the file never changes once a migration uses it.
/// </summary>
/// <remarks>
/// Columns: <c>name_en,name_nl,short_names</c>. Fields are split on commas only, so no field holds one. The words
/// of both languages sit in <c>short_names</c>, separated by <c>;</c>. The ingredient is found by its normalized
/// English name; a name that is not in the catalogue changes nothing.
/// </remarks>
public static class ShortNamesSeed
{
    /// <summary>The seed file the migration <c>AddIngredientShortNames</c> uses.</summary>
    public const string First = "20261213-short-names.csv";

    private const string Header = "name_en,name_nl,short_names";

    /// <summary>Sets the short words of each ingredient named in the embedded file <paramref name="fileName"/>.</summary>
    public static void Apply(MigrationBuilder migrationBuilder, string fileName)
    {
        foreach (var row in Read(fileName))
        {
            migrationBuilder.UpdateData(
                table: "Ingredients",
                keyColumn: "NameEnNormalized",
                keyValue: row.NameEnNormalized,
                column: "ShortNames",
                value: row.Stored);
        }
    }

    /// <summary>Reads the embedded seed file <paramref name="fileName"/>.</summary>
    /// <exception cref="InvalidDataException">The file breaks the format; the message names the line.</exception>
    public static IReadOnlyList<ShortNamesSeedRow> Read(string fileName) => Parse(IngredientSeed.ReadText(fileName), fileName);

    /// <summary>Reads rows from CSV text; <paramref name="source"/> names it in error messages.</summary>
    public static IReadOnlyList<ShortNamesSeedRow> Parse(string csv, string source)
    {
        var lines = csv.Split('\n').Select(line => line.TrimEnd('\r')).ToList();
        if (lines[^1].Length == 0)
            lines.RemoveAt(lines.Count - 1);
        if (lines.Count == 0 || lines[0] != Header)
            throw new InvalidDataException($"{source}: the first line must be '{Header}'.");

        var rows = new List<ShortNamesSeedRow>(lines.Count - 1);
        for (var index = 1; index < lines.Count; index++)
        {
            var fields = lines[index].Split(',');
            if (fields.Length != 3)
                throw new InvalidDataException($"{source}, line {index + 1}: {fields.Length} fields instead of 3.");
            if (fields[0].Length == 0)
                throw new InvalidDataException($"{source}, line {index + 1}: name_en is empty.");

            var words = fields[2].Split(IngredientName.ShortNamesSeparator);
            if (words.Any(word => word.Length == 0 || word != word.Trim()))
                throw new InvalidDataException($"{source}, line {index + 1}: short_names must hold words separated by '{IngredientName.ShortNamesSeparator}', with no empty word and no space at the edges.");

            rows.Add(new ShortNamesSeedRow(fields[0], fields[1].Length == 0 ? null : fields[1], words));
        }

        return rows;
    }
}
