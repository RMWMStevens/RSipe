using System.Globalization;
using Microsoft.EntityFrameworkCore.Migrations;

namespace RSipe.DAL.Seed;

/// <summary>
/// Reads the file that links catalogue ingredients to NEVO foods and writes the links into <c>Ingredients.NevoCode</c>. Like
/// <see cref="IngredientSeed"/>, the file never changes once a migration uses it.
/// </summary>
/// <remarks>
/// Columns: <c>name_en,nevo_code,confidence,note</c>. The confidence of a link is <c>high</c>, <c>medium</c> or <c>low</c>. A row
/// with no code is an ingredient left out on purpose: its confidence may be empty and its note starts with <c>left out:</c>. Fields are split on commas only,
/// so the note holds no comma and no quote. The ingredient is found by its normalized English name; a name that is not in the
/// catalogue changes nothing. How the first links were matched is not recorded; the confidence column records how sure each match is.
/// </remarks>
public static class NevoLinkSeed
{
    /// <summary>The seed file the migration <c>AddNutrition</c> uses.</summary>
    public const string First = "20261218-nevo-links.csv";

    private const string Header = "name_en,nevo_code,confidence,note";

    /// <summary>The seed file the migration <c>FixNevoLinks</c> uses: the links it changes, and the ones it takes away.</summary>
    public const string Fixes = "20261218-nevo-link-fixes.csv";

    /// <summary>The seed file the migration <c>AddNevoAdditions</c> uses for the link it changes: vegetarian mince.</summary>
    public const string MinceFix = "20261219-nevo-link-fixes.csv";

    /// <summary>
    /// The seed file the migration <c>AddNevoAdditions</c> uses for the links of the ingredients it adds
    /// (<see cref="IngredientSeed.NevoAdditions"/>). The note of each row also says what the labels of the new row rest on.
    /// </summary>
    public const string Additions = "20261219-nevo-additions-links.csv";

    /// <summary>The seed file the migration <c>AddDutchIngredients</c> uses for the links of the ingredients it adds (<see cref="IngredientSeed.Dutch"/>).</summary>
    public const string Dutch = "20261222-dutch-links.csv";

    /// <summary>The start of the note of a row that has no NEVO food.</summary>
    public const string LeftOut = "left out:";

    /// <summary>
    /// Links each ingredient named in the embedded file <paramref name="fileName"/> to its NEVO food, and clears the link of a row
    /// that is left out. A row the admin has edited, and a name that an earlier removal holds, stays as it is
    /// (docs/migrations.md, rule 5).
    /// </summary>
    public static void Apply(MigrationBuilder migrationBuilder, string fileName)
    {
        foreach (var row in Read(fileName))
        {
            var name = row.NameEnNormalized.Replace("'", "''", StringComparison.Ordinal);
            var code = row.Code?.ToString(CultureInfo.InvariantCulture) ?? "NULL";
            migrationBuilder.Sql(
                $"UPDATE \"Ingredients\" SET \"NevoCode\" = {code} WHERE \"NameEnNormalized\" = '{name}' AND \"EditedByAdminAt\" IS NULL " +
                $"AND NOT EXISTS (SELECT 1 FROM \"RemovedIngredients\" WHERE \"NameEnNormalized\" = '{name}');");
        }
    }

    /// <summary>Reads the embedded seed file <paramref name="fileName"/>.</summary>
    /// <exception cref="InvalidDataException">The file breaks the format; the message names the line.</exception>
    public static IReadOnlyList<NevoLinkSeedRow> Read(string fileName) => Parse(IngredientSeed.ReadText(fileName), fileName);

    /// <summary>Reads rows from CSV text; <paramref name="source"/> names it in error messages.</summary>
    public static IReadOnlyList<NevoLinkSeedRow> Parse(string csv, string source) =>
        SeedCsv.Parse(csv, source, Header, 4, (fields, line) =>
        {
            int? code = null;
            if (fields[1].Length > 0)
            {
                if (!int.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out var number))
                    throw new InvalidDataException($"{source}, line {line}: nevo_code '{fields[1]}' is not a whole number.");

                code = number;
            }

            if (code is not null && fields[2] is not ("high" or "medium" or "low"))
                throw new InvalidDataException($"{source}, line {line}: confidence '{fields[2]}' is not high, medium or low.");
            if (code is null && !fields[3].StartsWith(LeftOut, StringComparison.Ordinal))
                throw new InvalidDataException($"{source}, line {line}: a row with no nevo_code needs a note that starts with '{LeftOut}'.");
            if (code is not null && fields[3].Length == 0)
                throw new InvalidDataException($"{source}, line {line}: the note is empty.");

            return new NevoLinkSeedRow(fields[0], code, fields[2], fields[3]);
        });
}
