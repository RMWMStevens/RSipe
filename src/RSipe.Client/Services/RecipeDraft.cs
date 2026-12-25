using RSipe.Lib.Import;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>The whole recipe as the editor holds it, with numbers as typed.</summary>
public sealed class RecipeDraft
{
    public string Name { get; set; } = "";

    public string Description { get; set; } = "";

    public RecipeTypes Types { get; set; }

    /// <summary>Null only for a form kept by an app without the field: its save then keeps the stored seasons.</summary>
    public RecipeSeasons? Seasons { get; set; } = RecipeSeasons.None;

    /// <summary>Null only for a form kept by an app without the field: its save then keeps the stored style.</summary>
    public RecipeStyle? Style { get; set; } = RecipeStyle.None;

    /// <summary>Null only for a form kept by an app without the field: its save then keeps the stored spice level.</summary>
    public RecipeSpice? Spice { get; set; } = RecipeSpice.None;

    public string YieldText { get; set; } = "4";

    public YieldUnit YieldUnit { get; set; }

    /// <summary>Empty while "Ready in" follows the sum of the step durations.</summary>
    public string ReadyInText { get; set; } = "";

    public StepLayout Layout { get; set; }

    public SourceKind Source { get; set; }

    public string SourceName { get; set; } = "";

    public string SourceBrand { get; set; } = "";

    public string SourceLink { get; set; } = "";

    /// <summary>The barcode of the box, in its stored form, when a scan or the number field gave it; else empty. Only a product recipe keeps it.</summary>
    public string SourceBarcode { get; set; } = "";

    /// <summary>True from a scan until the first save after it: the saved recipe then asks for the box photo from the product, unless the author picked one.</summary>
    public bool BoxPhotoFromProduct { get; set; }

    /// <summary>The language the recipe is written in: <c>nl</c> or <c>en</c>. A new ingredient's name is saved in it.</summary>
    public string Language { get; set; } = RecipeLanguages.English;

    /// <summary>
    /// For a copy, the recipe it was made from. A save sends its id, which the server reads only when it creates the recipe.
    /// </summary>
    public RecipeBasedOn? BasedOn { get; set; }

    /// <summary>What an import put in the draft, or <see langword="null"/> for a recipe typed by hand.</summary>
    public ImportReport? Import { get; set; }

    /// <summary>True once the author closed the import banner on page 1: it stays closed for this draft.</summary>
    public bool ImportBannerClosed { get; set; }

    public List<LineDraft> Lines { get; } = [];

    public List<StepDraft> Steps { get; } = [];

    public List<VariationDraft> Variations { get; } = [];

    /// <summary>The sum of the step durations, or <see langword="null"/> when no step has one.</summary>
    public int? StepMinutes => Steps.Any(step => step.Minutes is not null) ? Steps.Sum(step => step.Minutes ?? 0) : null;

    /// <summary>
    /// The ingredients of the recipe, once each in the order of the list, for the coverage check. The
    /// name is the one the list shows for the ingredient's first line, in <paramref name="language"/>
    /// ("nl" or "en"). A line without an ingredient or a name is left out.
    /// </summary>
    public List<(CoverageIngredient Ingredient, string Name)> CoverageEntries(string language)
    {
        var entries = new List<(CoverageIngredient, string)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in Lines)
        {
            if (Entry(line, language) is { } entry && seen.Add(entry.Ingredient.Key))
            {
                entries.Add(entry);
            }
        }

        return entries;
    }

    /// <summary>
    /// Returns the ingredient of a line for the coverage check, with the name the list shows for it, or
    /// <see langword="null"/> for a line without an ingredient or a name.
    /// </summary>
    private static (CoverageIngredient Ingredient, string Name)? Entry(LineDraft line, string language)
    {
        var typed = line.NewName.Trim();
        if (line.Ingredient is null && typed.Length == 0)
            return null;

        var ingredient = line.Ingredient is { } known ? CoverageIngredient.Of(known) : CoverageIngredient.New(typed);
        return (ingredient, line.Ingredient is { } catalogue ? IngredientText.Name(catalogue, line.Amount, line.Unit, language) : typed);
    }

    /// <summary>The ingredients of each line of the recipe, in order, <see langword="null"/> for a line without one.</summary>
    private List<CoverageIngredient?> LineIngredients(string language) => [.. Lines.Select(line => Entry(line, language)?.Ingredient)];

    /// <summary>
    /// The ingredients of a variation (the recipe's with its changes applied) that no step of the
    /// variation names, once each, in the order of the list. A replaced ingredient shows under the new name.
    /// </summary>
    public List<string> MissingNames(VariationDraft variation, string language)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in Lines)
        {
            if (Entry(line, language) is { } entry)
            {
                names.TryAdd(entry.Ingredient.Key, entry.Name);
            }
        }

        foreach (var change in variation.Changes)
        {
            if (change.To is { } to && Entry(to, language) is { } entry)
            {
                names[entry.Ingredient.Key] = entry.Name;
            }
        }

        var baseLines = LineIngredients(language);
        var ingredients = VariationCoverage.Ingredients(baseLines, ToCoverageChanges(variation, language));
        var missing = VariationCoverage.Missing(ingredients, baseLines, VariationCoverage.StepTexts(ToRecipeSteps(), ToVariationSteps(variation))).ToHashSet(StringComparer.Ordinal);
        return [.. ingredients.Where(ingredient => missing.Contains(ingredient.Key)).Select(ingredient => names.GetValueOrDefault(ingredient.Key, ingredient.Names[0]))];
    }

    /// <summary>The changes of a variation for the coverage check.</summary>
    private List<CoverageChange> ToCoverageChanges(VariationDraft variation, string language) =>
        [.. variation.Changes.Select(change => new CoverageChange(
            change.Kind,
            change.From is null ? null : Lines.IndexOf(change.From),
            change.To is null ? null : Entry(change.To, language)?.Ingredient))];

    /// <summary>
    /// The coverage check of every variation, for a publish: each variation with its changes and its steps.
    /// </summary>
    public IReadOnlyList<RuleError> CheckVariationCoverage(string language) =>
        RecipeRules.CheckVariationCoverage(
            LineIngredients(language),
            ToRecipeSteps(),
            [.. Variations.Select(variation => (ToCoverageChanges(variation, language), ToVariationSteps(variation)))]);

    /// <summary>The recipe's own steps, as the save holds them.</summary>
    public List<RecipeStep> ToRecipeSteps() => [.. Steps.Select(step => new RecipeStep(step.Text, step.Minutes, step.IsPrep))];

    /// <summary>The steps of a variation, with the positions in the recipe's steps.</summary>
    public List<RecipeVariationStep> ToVariationSteps(VariationDraft variation) =>
        [.. variation.Steps.Select(step => new RecipeVariationStep(
            step.Step.Text,
            step.Step.Minutes,
            step.Step.IsPrep,
            step.Replaces is null ? null : Steps.IndexOf(step.Replaces),
            step.Replaces is null ? (step.After is null ? -1 : Steps.IndexOf(step.After)) : null))];

    /// <summary>
    /// The base steps as <paramref name="variation"/> reads them (names swapped or cut), in the recipe's order:
    /// <see langword="null"/> for a step with nothing left of it.
    /// </summary>
    public List<AppliedStep?> ReadBaseSteps(VariationDraft variation, string language)
    {
        var rewriter = RecipeVariations.Rewriter([.. Lines.Select(Preview)], PreviewChanges(variation), language);
        return [.. Steps.Select(step => rewriter.Rewrite(new RecipeStep(step.Text, step.Minutes, step.IsPrep)))];
    }

    /// <summary>
    /// The ingredients <paramref name="variation"/> ends up with (the recipe's lines with its changes applied), for the
    /// diet and allergen check. An ingredient typed new has no diet or allergens.
    /// </summary>
    public List<IngredientName> ResultIngredients(VariationDraft variation) =>
        [.. RecipeVariations.ResultLines([.. Lines.Select(Preview)], PreviewChanges(variation)).Select(line => line.Ingredient)];

    private List<RecipeVariationChange> PreviewChanges(VariationDraft variation) =>
        [.. variation.Changes.Select(change => new RecipeVariationChange(change.Kind, change.From is null ? null : Lines.IndexOf(change.From), change.To is null ? null : Preview(change.To)))];

    // A line as the page shows it. An ingredient typed new has no id yet: one from its name keeps two of them apart.
    internal static RecipeIngredientLine Preview(LineDraft line)
    {
        var ingredient = line.Ingredient;
        if (ingredient is null)
        {
            var typed = line.NewName.Trim();
            var id = -1 - (int)((uint)StringComparer.Ordinal.GetHashCode(RSipe.Lib.Text.TextNormalizer.Normalize(typed)) >> 2);
            ingredient = new IngredientName(id, typed, null, typed, null);
        }

        return new RecipeIngredientLine(line.Amount, line.Unit, ingredient, line.Section, null, line.DontScale);
    }

    /// <summary>
    /// A line a variation adds names its section: the lines of section <paramref name="from"/> take the
    /// section <paramref name="to"/> when the section gets another name or is removed.
    /// </summary>
    public void MoveAddedLines(string? from, string? to)
    {
        foreach (var change in Variations.SelectMany(variation => variation.Changes))
        {
            if (change.Kind == VariationChangeKind.Add && change.To is { } line && line.Section == from)
            {
                line.Section = to;
            }
        }
    }

    /// <summary>The names of the variations with a change of <paramref name="line"/>.</summary>
    public List<string> VariationsChanging(LineDraft line) =>
        [.. Variations.Where(variation => variation.Changes.Any(change => change.From == line)).Select(variation => variation.Name)];

    /// <summary>Removes a line, with the changes of the variations that point at it.</summary>
    public void RemoveLine(LineDraft line)
    {
        Lines.Remove(line);
        foreach (var variation in Variations)
        {
            variation.Changes.RemoveAll(change => change.From == line);
        }
    }

    /// <summary>
    /// Removes a step. A variation step that replaces it or comes after it goes after the step before
    /// it, and keeps its own text.
    /// </summary>
    public void RemoveStep(StepDraft step)
    {
        var index = Steps.IndexOf(step);
        if (index < 0)
            return;

        var before = index > 0 ? Steps[index - 1] : null;
        Steps.RemoveAt(index);
        foreach (var variation in Variations)
        {
            for (var position = 0; position < variation.Steps.Count; position++)
            {
                var own = variation.Steps[position];
                if (own.Replaces == step)
                {
                    variation.Steps[position] = new VariationStepDraft(own.Step, null, before);
                }
                else if (own.After == step)
                {
                    own.After = before;
                }
            }
        }
    }

    /// <summary>The ingredients of the recipe that no step names, once each, in the order of the list.</summary>
    public List<string> MissingNames(string language)
    {
        var entries = CoverageEntries(language);
        var missing = IngredientCoverage.Missing(entries.Select(entry => entry.Ingredient), Steps.Select(step => step.Text)).ToHashSet(StringComparer.Ordinal);
        return [.. entries.Where(entry => missing.Contains(entry.Ingredient.Key)).Select(entry => entry.Name)];
    }

    /// <summary>The missing names of each tab of page 3: the recipe first (tab 0), then each variation in order.</summary>
    public List<List<string>> MissingByTab(string language) =>
        [MissingNames(language), .. Variations.Select(variation => MissingNames(variation, language))];

    /// <summary>Puts the prep steps before the cook steps, each in their own order, as the prep-first layout lists them.</summary>
    public void OrderPrepFirst()
    {
        var ordered = Steps.Where(step => step.IsPrep).Concat(Steps.Where(step => !step.IsPrep)).ToList();
        Steps.Clear();
        Steps.AddRange(ordered);
    }
}
