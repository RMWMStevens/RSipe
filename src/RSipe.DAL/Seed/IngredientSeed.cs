using System.Text;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.Lib.Ingredients;

namespace RSipe.DAL.Seed;

/// <summary>
/// Reads an ingredient seed file: a CSV in this folder, embedded in the assembly. A seed file never
/// changes once a migration inserts it, because a new database runs that migration again; a later
/// change comes as a new file and a new migration.
/// </summary>
/// <remarks>
/// Columns: <c>name_nl,plural_nl,name_en,plural_en,diet,allergens,section,staple</c>. Diet is
/// vegan, vegetarian, fish or meat; allergens are codes separated by ";", such as
/// <c>gluten;soybeans</c>; section is a code such as <c>vegetables-fruit</c>; staple is yes or no.
/// Fields are split on commas only: no field holds a comma or a quote.
/// </remarks>
public static class IngredientSeed
{
    /// <summary>The seed file the migration <c>AddRecipes</c> inserts.</summary>
    public const string First = "20261208-ingredients.csv";

    /// <summary>
    /// The seed file the migration <c>AddNevoAdditions</c> inserts, with <see cref="SwapSeed.InsertIngredients"/>: common foods
    /// that NEVO has and the catalogue lacked. Its links and weights are in <see cref="NevoLinkSeed.Additions"/> and
    /// <see cref="GramsPerPieceSeed.Additions"/>.
    /// </summary>
    public const string NevoAdditions = "20261219-nevo-additions.csv";

    /// <summary>
    /// The seed file the migration <c>AddDutchIngredients</c> inserts, with <see cref="SwapSeed.InsertIngredients"/>: everyday
    /// Dutch foods the catalogue lacked. The other files of that migration have the same date and start with <c>dutch</c>, apart
    /// from <see cref="LabelChangeSeed.Dutch"/>.
    /// </summary>
    public const string Dutch = "20261222-dutch-ingredients.csv";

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

    /// <summary>The diet and allergens of the codes a seed file uses.</summary>
    internal static (DietLevel Diet, Allergens Allergens) ReadLabels(string diet, string allergens, string source, int line) =>
        (Lookup(Diets, diet, source, line, "diet"), ReadAllergens(allergens, source, line));

    /// <summary>Reads the embedded seed file <paramref name="fileName"/>.</summary>
    /// <exception cref="InvalidDataException">The file breaks the format; the message names the line.</exception>
    public static IReadOnlyList<IngredientSeedRow> Read(string fileName) => Parse(ReadText(fileName), fileName);

    /// <summary>Returns the text of the embedded seed file <paramref name="fileName"/>.</summary>
    public static string ReadText(string fileName)
    {
        var assembly = typeof(IngredientSeed).Assembly;
        var resource = $"{typeof(IngredientSeed).Namespace}.{fileName}";
        using var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidDataException($"The seed file {fileName} is not embedded in {assembly.GetName().Name}.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    /// <summary>Reads seed rows from CSV text; <paramref name="source"/> names it in error messages.</summary>
    public static IReadOnlyList<IngredientSeedRow> Parse(string csv, string source) =>
        SeedCsv.Parse(csv, source, string.Join(',', Header), Header.Length, (fields, line) =>
            new IngredientSeedRow(
                fields[0],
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
        {
            allergens |= Lookup(AllergenCodes, code, source, line, "allergens");
        }
        return allergens;
    }
}
