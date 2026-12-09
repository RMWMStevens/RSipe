using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.Lib.Import;

/// <summary>An ingredient line of a draft, with the amount as a number.</summary>
public sealed record DraftLine(
    decimal? Amount, Unit Unit, IngredientName? Ingredient, string NewName, string? Section, string Note, bool ToCheck);

/// <summary>What came in, for the summary line on page 1 of the editor.</summary>
/// <param name="Ingredients">How many ingredient lines the draft holds.</param>
/// <param name="Steps">How many steps the draft holds.</param>
/// <param name="UsConverted">How many US amounts and °F temperatures were turned into metric ones.</param>
/// <param name="Cut">How many lines, steps or texts were dropped or shortened to fit the save limits.</param>
public sealed record ImportReport(int Ingredients, int Steps, int UsConverted, int Cut);

/// <summary>A recipe ready to put in the editor: every value inside the save limits.</summary>
public sealed record ImportDraft(
    string Name,
    string Description,
    int YieldAmount,
    int? ReadyInMinutes,
    SourceKind SourceKind,
    string SourceName,
    string SourceLink,
    IReadOnlyList<DraftLine> Lines,
    IReadOnlyList<string> Steps,
    ImportReport Report);

/// <summary>
/// Turns an <see cref="ImportedRecipe"/> into an <see cref="ImportDraft"/>: reads each ingredient
/// line, turns °F in the steps into °C, and keeps within the limits of <see cref="RecipeRules"/>. What
/// does not fit is cut, and the report says so.
/// </summary>
public static class ImportDraftBuilder
{
    /// <summary>The yield of a draft whose source gave none, as in a new recipe.</summary>
    public const int DefaultYield = 4;

    /// <param name="recipe">What the page or the text gave.</param>
    /// <param name="catalogue">The catalogue the ingredient names match.</param>
    /// <param name="gramsPerCup">Grams in a cup per ingredient id, or <see langword="null"/> for none.</param>
    public static ImportDraft Build(
        ImportedRecipe recipe, IReadOnlyList<IngredientName> catalogue, IReadOnlyDictionary<int, int>? gramsPerCup)
    {
        var cut = 0;
        string Fit(string? text, int max, bool oneLine)
        {
            var value = oneLine ? TextNormalizer.ReplaceControls(text).Trim() : (text ?? "").Trim();
            if (value.Length <= max)
                return value;
            cut++;
            return value[..max].TrimEnd();
        }

        var parser = new IngredientLineParser(catalogue, gramsPerCup);
        var lines = new List<DraftLine>();
        var converted = 0;
        foreach (var imported in recipe.Ingredients.Where(line => !string.IsNullOrWhiteSpace(line.Text)))
        {
            if (lines.Count == RecipeRules.IngredientsMax)
            {
                cut++;
                continue;
            }

            var parsed = parser.Parse(imported.Text);
            converted += parsed.UsConverted ? 1 : 0;
            var name = parsed.Ingredient is null ? Fit(parsed.NewName, RecipeRules.IngredientNameMax, oneLine: true) : "";
            var shortened = parsed.Ingredient is null && name.Length < TextNormalizer.ReplaceControls(parsed.NewName).Trim().Length;
            var section = Fit(imported.Section, RecipeRules.SectionMax, oneLine: true);
            lines.Add(new DraftLine(
                parsed.Amount,
                parsed.Unit,
                parsed.Ingredient,
                name,
                section.Length > 0 ? section : null,
                Fit(parsed.Note, RecipeRules.NoteMax, oneLine: true),
                parsed.ToCheck || shortened));
        }

        var steps = new List<string>();
        foreach (var step in recipe.Steps.Where(step => !string.IsNullOrWhiteSpace(step)))
        {
            if (steps.Count == RecipeRules.StepsMax)
            {
                cut++;
                continue;
            }

            var celsius = TemperatureText.ToCelsius(step, out var turned);
            converted += turned;
            steps.Add(Fit(celsius, RecipeRules.StepTextMax, oneLine: false));
        }

        var link = recipe.SourceLink?.Trim() ?? "";
        var sourceName = Fit(string.IsNullOrWhiteSpace(recipe.SourceName) ? RecipeJsonLd.HostOf(link) : recipe.SourceName, RecipeRules.SourceNameMax, oneLine: true);
        var isWebsite = link.Length > 0 && link.Length <= RecipeRules.SourceLinkMax && RecipeRules.IsWebLink(link) && sourceName.Length > 0;

        return new ImportDraft(
            Fit(recipe.Name, RecipeRules.NameMax, oneLine: true),
            Fit(recipe.Description, RecipeRules.DescriptionMax, oneLine: false),
            recipe.YieldAmount is >= RecipeRules.YieldMin and <= RecipeRules.YieldMax ? recipe.YieldAmount.Value : DefaultYield,
            recipe.ReadyInMinutes is > 0 and <= RecipeRules.ReadyInMax ? recipe.ReadyInMinutes : null,
            isWebsite ? SourceKind.Website : SourceKind.Own,
            isWebsite ? sourceName : "",
            isWebsite ? link : "",
            lines,
            steps,
            new ImportReport(lines.Count, steps.Count, converted, cut));
    }
}
