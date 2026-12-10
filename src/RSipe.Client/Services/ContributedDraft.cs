using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// The contributed variation a member is writing, over the recipe's own lines and steps. The recipe's lines and
/// steps stay in the order the server holds them, because the variation points at them by position. The variation
/// is the only one in <see cref="Draft"/>, so the editor's components show it and name its errors
/// <c>variations[0]</c>, as they do for the author's.
/// </summary>
public sealed class ContributedDraft
{
    private ContributedDraft(RecipeDraft draft, VariationDraft variation, int recipeId, int version, int? variationId, IReadOnlyList<string> takenNames)
    {
        Draft = draft;
        Variation = variation;
        RecipeId = recipeId;
        Version = version;
        VariationId = variationId;
        TakenNames = takenNames;
    }

    public RecipeDraft Draft { get; }

    public VariationDraft Variation { get; }

    public int RecipeId { get; }

    /// <summary>The recipe version the draft was made on: the save names it.</summary>
    public int Version { get; }

    /// <summary>The id of the variation being changed, or <see langword="null"/> for a new one.</summary>
    public int? VariationId { get; }

    /// <summary>The names of the recipe's other variations, which this one's name must differ from.</summary>
    public IReadOnlyList<string> TakenNames { get; }

    /// <summary>Starts a draft over <paramref name="recipe"/>: a new variation, or <paramref name="existing"/> to change.</summary>
    public static ContributedDraft Of(RecipeDetails recipe, ContributedVariation? existing)
    {
        var draft = new RecipeDraft { Layout = recipe.StepLayout };
        draft.Lines.AddRange(recipe.Ingredients.Select(RecipeEditor.LineOf));
        draft.Steps.AddRange(recipe.Steps.Select(step => RecipeEditor.StepOf(step.Text, step.DurationMinutes, step.IsPrep)));
        var variation = existing is null ? new VariationDraft { Code = VariationCode.Other } : RecipeEditor.VariationOf(existing.Variation, draft);
        draft.Variations.Add(variation);

        var taken = recipe.Variations.Select(own => own.Name)
            .Concat(recipe.ContributedVariations.Where(other => other.Id != existing?.Id).Select(other => other.Variation.Name));
        return new ContributedDraft(draft, variation, recipe.Id, recipe.Version, existing?.Id, [.. taken]);
    }

    /// <summary>
    /// Returns the draft as a save, and the numbers that could not be read. The language names a new
    /// ingredient's language ("nl" or "en").
    /// </summary>
    public (ContributedVariationSave Save, IReadOnlyList<RuleError> Errors) ToSave(string language)
    {
        var errors = new List<RuleError>();

        RecipeIngredientSave ToLine(LineDraft line, string field)
        {
            decimal? amount = null;
            if (line.AmountText.Trim().Length > 0)
            {
                if (AmountText.TryParse(line.AmountText, out var parsed))
                    amount = parsed;
                else
                    errors.Add(new RuleError($"{field}.amount", RecipeRule.NotANumber));
            }

            return new RecipeIngredientSave(
                amount,
                line.Unit,
                line.Ingredient?.Id,
                line.Ingredient is null ? line.NewName.Trim() : null,
                line.Ingredient is null ? language : null,
                line.Section,
                line.Note,
                line.DontScale);
        }

        var changes = new List<RecipeVariationChangeSave>(Variation.Changes.Count);
        for (var position = 0; position < Variation.Changes.Count; position++)
        {
            var change = Variation.Changes[position];
            changes.Add(new RecipeVariationChangeSave(
                change.Kind,
                change.From is null ? null : Draft.Lines.IndexOf(change.From),
                change.To is null ? null : ToLine(change.To, $"variations[0].changes[{position}].to")));
        }

        for (var position = 0; position < Variation.Steps.Count; position++)
        {
            var step = Variation.Steps[position].Step;
            if (step.MinutesText.Trim().Length > 0 && step.Minutes is null)
                errors.Add(new RuleError($"variations[0].steps[{position}].durationMinutes", RecipeRule.NotANumber));
        }

        var save = new ContributedVariationSave(Version, Variation.Name, changes, Draft.ToVariationSteps(Variation), Variation.Code);
        return (save, errors);
    }

    /// <summary>
    /// The errors that stop a save: the numbers that could not be read, then the rules and the check that the
    /// variation's steps name its ingredients. A number that could not be read shows only "type a number".
    /// </summary>
    public IReadOnlyList<RuleError> Check(string language, out ContributedVariationSave save)
    {
        var (made, unreadable) = ToSave(language);
        save = made;
        var rules = RecipeRules.CheckContributed(made, Draft.Lines.Count, Draft.Steps.Count, TakenNames);
        var coverage = Draft.CheckVariationCoverage(language);
        return [.. unreadable, .. rules.Concat(coverage).Where(rule => unreadable.All(error => error.Field != rule.Field))];
    }
}
