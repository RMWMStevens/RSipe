using System.Globalization;
using Microsoft.EntityFrameworkCore.Migrations;

namespace RSipe.DAL.Seed;

/// <summary>
/// Reads the grams-per-cup seed file and writes its values into <c>Ingredients.GramsPerCup</c>. Like
/// <see cref="IngredientSeed"/>, the file never changes once a migration uses it.
/// </summary>
/// <remarks>
/// Columns: <c>name_en,grams_per_cup,source</c>. Fields are split on commas only, so the source holds
/// no comma and no quote. The ingredient is found by its normalized English name; a name that is not in the
/// catalogue changes nothing.
/// </remarks>
public static class GramsPerCupSeed
{
    /// <summary>The seed file the migration <c>AddGramsPerCup</c> uses.</summary>
    public const string First = "20261210-grams-per-cup.csv";

    /// <summary>The seed file the migration <c>AddDutchIngredients</c> uses: cup weights of new and older rows.</summary>
    public const string Dutch = "20261222-dutch-grams-per-cup.csv";

    /// <summary>The seed file the migration <c>UseUsdaValues</c> uses: cup weights from USDA FoodData Central (CC0).</summary>
    public const string Usda = "20261222-usda-grams-per-cup.csv";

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
    public static IReadOnlyList<GramsPerCupSeedRow> Read(string fileName) => Parse(IngredientSeed.ReadText(fileName), fileName);

    /// <summary>Reads rows from CSV text; <paramref name="source"/> names it in error messages.</summary>
    public static IReadOnlyList<GramsPerCupSeedRow> Parse(string csv, string source) =>
        SeedCsv.Parse(csv, source, Header, 3, (fields, line) =>
        {
            if (!int.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out var grams) || grams is < 1 or > 1000)
                throw new InvalidDataException($"{source}, line {line}: grams_per_cup '{fields[1]}' is not a whole number from 1 to 1000.");
            if (fields[2].Length == 0)
                throw new InvalidDataException($"{source}, line {line}: the source is empty.");

            return new GramsPerCupSeedRow(fields[0], grams, fields[2]);
        });
}
