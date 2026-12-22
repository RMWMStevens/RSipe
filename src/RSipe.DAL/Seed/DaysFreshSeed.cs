using System.Globalization;
using Microsoft.EntityFrameworkCore.Migrations;

namespace RSipe.DAL.Seed;

/// <summary>
/// Reads the days-fresh seed file and writes its values into <c>Ingredients.DaysFresh</c>. Like
/// <see cref="IngredientSeed"/>, the file never changes once a migration uses it.
/// </summary>
/// <remarks>
/// Columns: <c>name_en,days_fresh,source</c>. Fields are split on commas only, so the source holds
/// no comma and no quote. The ingredient is found by its normalized English name; a name that is not in the
/// catalogue changes nothing. The days are the days after the day of buying that the item keeps, unopened
/// and stored as advised (0 = use the buying day); an ingredient without a row never warns.
/// It does not skip rows the admin edited (docs/migrations.md, rule 5): the admin cannot change days fresh,
/// and skipping would leave an edited row without a value.
/// </remarks>
public static class DaysFreshSeed
{
    /// <summary>The seed file the migration <c>AddDaysFresh</c> uses.</summary>
    public const string First = "20261219-days-fresh.csv";

    /// <summary>The USDA FoodKeeper values the migration <c>UseUsdaValues</c> uses.</summary>
    public const string Usda = "20261222-usda-days-fresh.csv";

    private const string Header = "name_en,days_fresh,source";

    /// <summary>Sets the days fresh of each ingredient named in the embedded file <paramref name="fileName"/>.</summary>
    public static void Apply(MigrationBuilder migrationBuilder, string fileName)
    {
        foreach (var row in Read(fileName))
        {
            migrationBuilder.UpdateData(
                table: "Ingredients",
                keyColumn: "NameEnNormalized",
                keyValue: row.NameEnNormalized,
                column: "DaysFresh",
                value: row.Days);
        }
    }

    /// <summary>Reads the embedded seed file <paramref name="fileName"/>.</summary>
    /// <exception cref="InvalidDataException">The file breaks the format; the message names the line.</exception>
    public static IReadOnlyList<DaysFreshSeedRow> Read(string fileName) => Parse(IngredientSeed.ReadText(fileName), fileName);

    /// <summary>Reads rows from CSV text; <paramref name="source"/> names it in error messages.</summary>
    public static IReadOnlyList<DaysFreshSeedRow> Parse(string csv, string source) =>
        SeedCsv.Parse(csv, source, Header, 3, (fields, line) =>
        {
            if (!int.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out var days) || days is < 0 or > 60)
                throw new InvalidDataException($"{source}, line {line}: days_fresh '{fields[1]}' is not a whole number from 0 to 60.");
            if (fields[2].Length == 0)
                throw new InvalidDataException($"{source}, line {line}: the source is empty.");

            return new DaysFreshSeedRow(fields[0], days, fields[2]);
        });
}
