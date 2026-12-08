using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>The whole recipe as the editor holds it, with numbers as typed.</summary>
public sealed class RecipeDraft
{
    public string Name { get; set; } = "";

    public string Description { get; set; } = "";

    public RecipeTypes Types { get; set; }

    public string YieldText { get; set; } = "4";

    public YieldUnit YieldUnit { get; set; }

    /// <summary>Empty while "Ready in" follows the sum of the step durations.</summary>
    public string ReadyInText { get; set; } = "";

    public StepLayout Layout { get; set; }

    public SourceKind Source { get; set; }

    public string SourceName { get; set; } = "";

    public string SourceBrand { get; set; } = "";

    public string SourceLink { get; set; } = "";

    public List<LineDraft> Lines { get; } = [];

    public List<StepDraft> Steps { get; } = [];

    /// <summary>The sum of the step durations, or <see langword="null"/> when no step has one.</summary>
    public int? StepMinutes => Steps.Any(step => step.Minutes is not null) ? Steps.Sum(step => step.Minutes ?? 0) : null;

    /// <summary>
    /// The ingredients of the recipe, once each in the order of the list, for the coverage check. The
    /// name is the one the list shows for the ingredient's first line, in <paramref name="language"/>
    /// ("nl" or "en"): the chip's label, and the word a tap puts into a step. A line without an
    /// ingredient or a name is left out.
    /// </summary>
    public List<(CoverageIngredient Ingredient, string Name)> CoverageEntries(string language)
    {
        var entries = new List<(CoverageIngredient, string)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in Lines)
        {
            var typed = line.NewName.Trim();
            if (line.Ingredient is null && typed.Length == 0)
                continue;

            var ingredient = line.Ingredient is { } known ? CoverageIngredient.Of(known) : CoverageIngredient.New(typed);
            if (!seen.Add(ingredient.Key))
                continue;

            var amount = AmountText.TryParse(line.AmountText, out var parsed) ? parsed : (decimal?)null;
            entries.Add((ingredient, line.Ingredient is { } catalogue ? IngredientText.Name(catalogue, amount, line.Unit, language) : typed));
        }

        return entries;
    }

    /// <summary>The coverage chips: each ingredient of the recipe, and whether a step names it.</summary>
    public List<CoverageChip> CoverageChips(string language)
    {
        var entries = CoverageEntries(language);
        var missing = IngredientCoverage.Missing(entries.Select(entry => entry.Ingredient), Steps.Select(step => step.Text)).ToHashSet(StringComparer.Ordinal);
        return [.. entries.Select(entry => new CoverageChip(entry.Name, !missing.Contains(entry.Ingredient.Key)))];
    }

    /// <summary>Puts the prep steps before the cook steps, each in their own order, as the prep-first layout lists them.</summary>
    public void OrderPrepFirst()
    {
        var ordered = Steps.Where(step => step.IsPrep).Concat(Steps.Where(step => !step.IsPrep)).ToList();
        Steps.Clear();
        Steps.AddRange(ordered);
    }
}

/// <summary>An ingredient in the bar above the steps: the name it shows and a tap inserts, and whether a step names it.</summary>
public sealed record CoverageChip(string Name, bool Named);
