using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.Lib.Import;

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
    /// <param name="gramsPerCup">Grams in a cup per ingredient id; may be empty.</param>
    /// <param name="appLanguage">The language the app shows, which the editor takes when the recipe's text does not decide.</param>
    /// <param name="pickedLanguage">The language the member picked for the recipe, or null to read it from the recipe.</param>
    public static ImportDraft Build(
        ImportedRecipe recipe, IReadOnlyList<IngredientName> catalogue, IReadOnlyDictionary<int, int> gramsPerCup,
        string appLanguage, string? pickedLanguage = null)
    {
        var cut = 0;
        string Fit(string? text, int max, bool oneLine)
        {
            var value = oneLine ? TextNormalizer.ReplaceControls(text).Trim() : (text ?? "").Trim();
            if (value.Length <= max)
                return value;
            cut++;
            // Cut one unit earlier when the cut would split an emoji (a surrogate pair).
            var end = char.IsHighSurrogate(value[max - 1]) ? max - 1 : max;
            return value[..end].TrimEnd();
        }

        var draftLanguage = pickedLanguage ?? DraftLanguage(recipe);
        var parser = new IngredientLineParser(catalogue, gramsPerCup, draftLanguage ?? appLanguage);
        var lines = new List<ImportDraftLine>();
        var converted = 0;
        foreach (var imported in recipe.Ingredients.Where(line => LineScan.StripBullets(line.Text).Length > 0))
        {
            foreach (var parsed in parser.ParseLines(imported.Text))
            {
                if (lines.Count == RecipeRules.IngredientsMax)
                {
                    cut++;
                    continue;
                }

                converted += parsed.UsConverted ? 1 : 0;
                var cutBefore = cut;
                var name = parsed.Ingredient is null ? Fit(parsed.NewName, RecipeRules.IngredientNameMax, oneLine: true) : "";
                var shortened = cut > cutBefore;
                var section = Fit(imported.Section, RecipeRules.SectionMax, oneLine: true);
                if (RecipeTextParser.IsIngredientsHeading(section))
                {
                    // The reader echoed the ingredients heading as a section: it is not one.
                    section = "";
                }
                lines.Add(new ImportDraftLine(
                    parsed.Amount,
                    parsed.Unit,
                    parsed.Ingredient,
                    name,
                    section.Length > 0 ? section : null,
                    Fit(parsed.Note, RecipeRules.NoteMax, oneLine: true),
                    parsed.ToCheck || shortened,
                    parsed.Uk));
            }
        }

        var steps = new List<string>();
        foreach (var step in recipe.Steps.Where(step => LineScan.StripBullets(step).Length > 0))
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
        // A page's answer carries the host already; this covers a name that came back blank.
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
            new ImportReport(lines.Count, steps.Count, converted, cut),
            draftLanguage);
    }

    // The page's own word first, then a guess from the text. Null when neither decides: the editor takes the app's language.
    private static string? DraftLanguage(ImportedRecipe recipe) =>
        RecipeLanguages.FromTag(recipe.Language)
        ?? RecipeLanguages.Guess([recipe.Name, recipe.Description ?? "", .. recipe.Ingredients.Select(line => line.Text), .. recipe.Steps]);
}
