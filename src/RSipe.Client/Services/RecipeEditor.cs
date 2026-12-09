using System.Globalization;
using RSipe.Lib.Import;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// Holds the recipe the editor works on, so its three pages share what was typed: Back and Next
/// keep it, and only Cancel, the end of the editor or the end of a session drops it. One per app.
/// </summary>
public sealed class RecipeEditor
{
    /// <summary>The recipe being edited, or <see langword="null"/> when the editor is closed.</summary>
    public RecipeDraft? Draft { get; private set; }

    /// <summary>The recipe's id, or <see langword="null"/> for a new recipe that was not saved yet.</summary>
    public int? Id { get; private set; }

    /// <summary>The version the next save is based on.</summary>
    public int Version { get; private set; }

    public bool IsPublished { get; private set; }

    /// <summary>True when the editor holds the recipe <paramref name="id"/>, or a new one for <see langword="null"/>.</summary>
    public bool Holds(int? id) => Draft is not null && Id == id;

    public void StartNew()
    {
        Draft = new RecipeDraft();
        Id = null;
        Version = 0;
        IsPublished = false;
    }

    /// <summary>Starts a new recipe that holds what an import found, dropping anything typed before.</summary>
    public void StartImported(ImportDraft imported)
    {
        StartNew();
        ImportDraftMapper.Fill(Draft!, imported);
    }

    /// <summary>Starts editing <paramref name="recipe"/>, dropping anything typed before.</summary>
    public void Load(RecipeDetails recipe)
    {
        var draft = new RecipeDraft
        {
            Name = recipe.Name,
            Description = recipe.Description ?? "",
            Types = recipe.Types,
            YieldText = recipe.YieldAmount.ToString(CultureInfo.InvariantCulture),
            YieldUnit = recipe.YieldUnit,
            Layout = recipe.StepLayout,
            Source = recipe.SourceKind,
            SourceName = recipe.SourceName ?? "",
            SourceBrand = recipe.SourceBrand ?? "",
            SourceLink = recipe.SourceLink ?? "",
        };
        draft.Lines.AddRange(recipe.Ingredients.Select(line => new LineDraft
        {
            AmountText = line.Amount is { } amount ? AmountText.Format(amount, line.Unit, CultureInfo.CurrentCulture) : "",
            Unit = line.Unit,
            Ingredient = line.Ingredient,
            Section = line.Section,
            Note = line.Note ?? "",
            DontScale = line.DontScale,
        }));
        draft.Steps.AddRange(recipe.Steps.Select(step => new StepDraft
        {
            Text = step.Text,
            MinutesText = step.DurationMinutes?.ToString(CultureInfo.InvariantCulture) ?? "",
            IsPrep = step.IsPrep,
        }));
        // The editor keeps prep steps first in the prep-first layout; a recipe saved in the other
        // layout may hold them anywhere.
        if (draft.Layout == StepLayout.PrepFirst)
            draft.OrderPrepFirst();
        // "Ready in" follows the steps unless the author typed another number.
        if (recipe.ReadyInMinutes != draft.StepMinutes)
            draft.ReadyInText = recipe.ReadyInMinutes?.ToString(CultureInfo.InvariantCulture) ?? "";

        Draft = draft;
        Id = recipe.Id;
        Version = recipe.Version;
        IsPublished = !recipe.IsDraft;
    }

    /// <summary>Keeps what was typed, and takes the id and version of the saved recipe.</summary>
    public void Saved(RecipeDetails recipe)
    {
        Id = recipe.Id;
        Version = recipe.Version;
        IsPublished = !recipe.IsDraft;
    }

    public void Close()
    {
        Draft = null;
        Id = null;
    }

    /// <summary>
    /// Returns the draft as a save, and the numbers that could not be read. The language names a new
    /// ingredient's language ("nl" or "en").
    /// </summary>
    public (RecipeSave Save, IReadOnlyList<RuleError> Errors) ToSave(string language)
    {
        var draft = Draft ?? throw new InvalidOperationException("The editor holds no recipe.");
        var errors = new List<RuleError>();

        if (!int.TryParse(draft.YieldText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var yieldAmount))
            errors.Add(new RuleError("yieldAmount", RecipeRule.NotANumber));

        int? readyIn = draft.StepMinutes;
        if (draft.ReadyInText.Trim().Length > 0)
        {
            if (int.TryParse(draft.ReadyInText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var typed))
                readyIn = typed;
            else
                errors.Add(new RuleError("readyInMinutes", RecipeRule.NotANumber));
        }

        var lines = new List<RecipeIngredientSave>(draft.Lines.Count);
        for (var index = 0; index < draft.Lines.Count; index++)
        {
            var line = draft.Lines[index];
            decimal? amount = null;
            if (line.AmountText.Trim().Length > 0)
            {
                if (AmountText.TryParse(line.AmountText, out var parsed))
                    amount = parsed;
                else
                    errors.Add(new RuleError($"ingredients[{index}].amount", RecipeRule.NotANumber));
            }

            lines.Add(new RecipeIngredientSave(
                amount,
                line.Unit,
                line.Ingredient?.Id,
                line.Ingredient is null ? line.NewName.Trim() : null,
                line.Ingredient is null ? language : null,
                line.Section,
                line.Note,
                line.DontScale));
        }

        var steps = new List<RecipeStep>(draft.Steps.Count);
        for (var index = 0; index < draft.Steps.Count; index++)
        {
            var step = draft.Steps[index];
            if (step.MinutesText.Trim().Length > 0 && step.Minutes is null)
                errors.Add(new RuleError($"steps[{index}].durationMinutes", RecipeRule.NotANumber));
            steps.Add(new RecipeStep(step.Text, step.Minutes, step.IsPrep));
        }

        var save = new RecipeSave(
            draft.Name,
            draft.Description,
            draft.Types,
            yieldAmount,
            draft.YieldUnit,
            readyIn,
            draft.Layout,
            draft.Source,
            draft.SourceName,
            draft.SourceBrand,
            draft.SourceLink,
            Version,
            lines,
            steps);
        return (save, errors);
    }
}
