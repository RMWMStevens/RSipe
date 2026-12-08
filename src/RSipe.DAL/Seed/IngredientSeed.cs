using System.Text;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Text;

namespace RSipe.DAL.Seed;

/// <summary>A row of an ingredient seed file, with its labels read.</summary>
public sealed record IngredientSeedRow(
    string NameNl,
    string? PluralNl,
    string NameEn,
    string? PluralEn,
    DietLevel Diet,
    Allergens Allergens,
    SupermarketSection Section,
    bool IsStaple)
{
    public string NameNlNormalized => TextNormalizer.Normalize(NameNl);

    public string NameEnNormalized => TextNormalizer.Normalize(NameEn);
}

/// <summary>
/// Reads an ingredient seed file: a CSV in this folder, embedded in the assembly. A seed file never
/// changes once a migration inserts it, because a new database runs that migration again; a later
/// change comes as a new file and a new migration.
/// </summary>
/// <remarks>
/// Columns: <c>name_nl,plural_nl,name_en,plural_en,diet,allergens,section,staple</c>. Diet is
/// vegan, vegetarian, fish or meat; allergens are codes separated by ";", such as
/// <c>gluten;soybeans</c>; section is a code such as <c>vegetables-fruit</c>; staple is yes or no.
/// </remarks>
public static class IngredientSeed
{
    /// <summary>The seed file the migration <c>AddRecipes</c> inserts.</summary>
    public const string First = "20261208-ingredients.csv";

    private static readonly string[] Header = ["name_nl", "plural_nl", "name_en", "plural_en", "diet", "allergens", "section", "staple"];

    private static readonly Dictionary<string, DietLevel> Diets = new(StringComparer.Ordinal)
    {
        ["vegan"] = DietLevel.Vegan,
        ["vegetarian"] = DietLevel.Vegetarian,
        ["fish"] = DietLevel.Fish,
        ["meat"] = DietLevel.Meat,
    };

    private static readonly Dictionary<string, Allergens> AllergenCodes = new(StringComparer.Ordinal)
    {
        ["gluten"] = Allergens.Gluten,
        ["crustaceans"] = Allergens.Crustaceans,
        ["eggs"] = Allergens.Eggs,
        ["fish"] = Allergens.Fish,
        ["peanuts"] = Allergens.Peanuts,
        ["soybeans"] = Allergens.Soybeans,
        ["milk"] = Allergens.Milk,
        ["nuts"] = Allergens.Nuts,
        ["celery"] = Allergens.Celery,
        ["mustard"] = Allergens.Mustard,
        ["sesame"] = Allergens.Sesame,
        ["sulphites"] = Allergens.Sulphites,
        ["lupin"] = Allergens.Lupin,
        ["molluscs"] = Allergens.Molluscs,
    };

    private static readonly Dictionary<string, SupermarketSection> Sections = new(StringComparer.Ordinal)
    {
        ["vegetables-fruit"] = SupermarketSection.VegetablesFruit,
        ["meat-fish-vegetarian"] = SupermarketSection.MeatFishVegetarian,
        ["cheese-cold-cuts"] = SupermarketSection.CheeseColdCuts,
        ["dairy-eggs"] = SupermarketSection.DairyEggs,
        ["bread-bakery"] = SupermarketSection.BreadBakery,
        ["breakfast-spreads"] = SupermarketSection.BreakfastSpreads,
        ["pasta-rice-world"] = SupermarketSection.PastaRiceWorld,
        ["soups-sauces-herbs-oil"] = SupermarketSection.SoupsSaucesHerbsOil,
        ["tins-jars"] = SupermarketSection.TinsJars,
        ["baking"] = SupermarketSection.Baking,
        ["frozen"] = SupermarketSection.Frozen,
        ["drinks"] = SupermarketSection.Drinks,
        ["snacks"] = SupermarketSection.Snacks,
        ["other"] = SupermarketSection.Other,
    };

    /// <summary>
    /// Inserts the rows of the embedded seed file <paramref name="fileName"/> into <c>Ingredients</c>,
    /// with their labels marked as verified. Only for a migration: it names the columns as they were
    /// when <c>AddRecipes</c> made the table, and a later seed needs a method of its own that never
    /// overwrites a label someone changed.
    /// </summary>
    public static void Insert(MigrationBuilder migrationBuilder, string fileName)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        var rows = Read(fileName);
        var values = new object?[rows.Count, 11];
        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            values[index, 0] = row.NameNl;
            values[index, 1] = row.PluralNl;
            values[index, 2] = row.NameEn;
            values[index, 3] = row.PluralEn;
            values[index, 4] = row.NameNlNormalized;
            values[index, 5] = row.NameEnNormalized;
            values[index, 6] = (int)row.Diet;
            values[index, 7] = (int)row.Allergens;
            values[index, 8] = (int)row.Section;
            values[index, 9] = row.IsStaple;
            values[index, 10] = true;
        }

        migrationBuilder.InsertData(
            table: "Ingredients",
            columns: ["NameNl", "PluralNl", "NameEn", "PluralEn", "NameNlNormalized", "NameEnNormalized", "Diet", "Allergens", "Section", "IsStaple", "LabelsVerified"],
            columnTypes: ["TEXT", "TEXT", "TEXT", "TEXT", "TEXT", "TEXT", "INTEGER", "INTEGER", "INTEGER", "INTEGER", "INTEGER"],
            values: values);
    }

    /// <summary>Reads the embedded seed file <paramref name="fileName"/>.</summary>
    /// <exception cref="InvalidDataException">The file breaks the format; the message names the line.</exception>
    public static IReadOnlyList<IngredientSeedRow> Read(string fileName)
    {
        var assembly = typeof(IngredientSeed).Assembly;
        var resource = $"{typeof(IngredientSeed).Namespace}.{fileName}";
        using var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidDataException($"The seed file {fileName} is not embedded in {assembly.GetName().Name}.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return Parse(reader.ReadToEnd(), fileName);
    }

    /// <summary>Reads seed rows from CSV text; <paramref name="source"/> names it in error messages.</summary>
    public static IReadOnlyList<IngredientSeedRow> Parse(string csv, string source)
    {
        ArgumentNullException.ThrowIfNull(csv);

        var lines = ReadRecords(csv);
        if (lines.Count == 0 || !lines[0].SequenceEqual(Header))
            throw new InvalidDataException($"{source}: the first line must be '{string.Join(',', Header)}'.");

        var rows = new List<IngredientSeedRow>(lines.Count - 1);
        for (var index = 1; index < lines.Count; index++)
        {
            var fields = lines[index];
            var line = index + 1;
            if (fields.Length != Header.Length)
                throw new InvalidDataException($"{source}, line {line}: {fields.Length} fields instead of {Header.Length}.");

            rows.Add(new IngredientSeedRow(
                Required(fields[0], source, line, "name_nl"),
                Optional(fields[1]),
                Required(fields[2], source, line, "name_en"),
                Optional(fields[3]),
                Lookup(Diets, fields[4], source, line, "diet"),
                ReadAllergens(fields[5], source, line),
                Lookup(Sections, fields[6], source, line, "section"),
                fields[7] switch
                {
                    "yes" => true,
                    "no" => false,
                    _ => throw new InvalidDataException($"{source}, line {line}: staple is '{fields[7]}', not yes or no."),
                }));
        }

        return rows;
    }

    private static string Required(string value, string source, int line, string column) =>
        value.Length > 0 ? value : throw new InvalidDataException($"{source}, line {line}: {column} is empty.");

    private static string? Optional(string value) => value.Length > 0 ? value : null;

    private static T Lookup<T>(Dictionary<string, T> codes, string value, string source, int line, string column) =>
        codes.TryGetValue(value, out var result)
            ? result
            : throw new InvalidDataException($"{source}, line {line}: {column} '{value}' is not one of {string.Join(", ", codes.Keys)}.");

    private static Allergens ReadAllergens(string value, string source, int line)
    {
        var allergens = Allergens.None;
        if (value.Length == 0)
            return allergens;

        foreach (var code in value.Split(';'))
            allergens |= Lookup(AllergenCodes, code, source, line, "allergens");
        return allergens;
    }

    // RFC 4180: fields separated by commas, a field in quotes may hold commas, quotes ("") and line breaks.
    private static List<string[]> ReadRecords(string csv)
    {
        var records = new List<string[]>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var quoted = false;

        for (var index = 0; index < csv.Length; index++)
        {
            var character = csv[index];
            if (quoted)
            {
                if (character != '"')
                    field.Append(character);
                else if (index + 1 < csv.Length && csv[index + 1] == '"')
                    field.Append(csv[++index]);
                else
                    quoted = false;
                continue;
            }

            switch (character)
            {
                case '"':
                    quoted = true;
                    break;
                case ',':
                    fields.Add(field.ToString());
                    field.Clear();
                    break;
                case '\r':
                    break;
                case '\n':
                    fields.Add(field.ToString());
                    field.Clear();
                    records.Add([.. fields]);
                    fields.Clear();
                    break;
                default:
                    field.Append(character);
                    break;
            }
        }

        if (field.Length > 0 || fields.Count > 0)
        {
            fields.Add(field.ToString());
            records.Add([.. fields]);
        }

        return records;
    }
}
