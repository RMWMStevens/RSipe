using System.Globalization;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>A recipe that only this device has, as the pages show a recipe: the form as typed, always a draft of the member.</summary>
internal static class DeviceView
{
    public static RecipeDetails Of(DeviceRecipe kept, string? authorName)
    {
        var draft = kept.Form.ToDraft();
        var yieldAmount = int.TryParse(draft.YieldText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var typed) && typed > 0 ? typed : 1;
        var readyIn = int.TryParse(draft.ReadyInText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var minutes) ? minutes : draft.StepMinutes;
        return new RecipeDetails(
            kept.Id,
            draft.Name,
            NullWhenEmpty(draft.Description),
            draft.Types,
            yieldAmount,
            draft.YieldUnit,
            readyIn,
            draft.Layout,
            draft.Source,
            NullWhenEmpty(draft.SourceName),
            NullWhenEmpty(draft.SourceBrand),
            NullWhenEmpty(draft.SourceLink),
            IsDraft: true,
            IsMine: true,
            authorName,
            kept.Version,
            [.. draft.Lines.Select(Line)],
            draft.ToRecipeSteps(),
            [.. draft.Variations.Select(variation => Variation(draft, variation))],
            [],
            Language: draft.Language,
            SourceBarcode: NullWhenEmpty(draft.SourceBarcode));
    }

    public static RecipeSummary Summary(DeviceRecipe kept)
    {
        var recipe = Of(kept, null);
        return new RecipeSummary(recipe.Id, recipe.Name, recipe.Types, recipe.ReadyInMinutes, null, IsDraft: true, IsMine: true, Language: recipe.Language);
    }

    private static RecipeVariation Variation(RecipeDraft draft, VariationDraft variation) => new(
        variation.Name,
        [.. variation.Changes.Select(change => new RecipeVariationChange(
            change.Kind,
            change.From is null ? null : draft.Lines.IndexOf(change.From),
            change.To is null ? null : Line(change.To)))],
        draft.ToVariationSteps(variation),
        variation.Code);

    private static RecipeIngredientLine Line(LineDraft line) => RecipeDraft.Preview(line) with { Note = NullWhenEmpty(line.Note) };

    private static string? NullWhenEmpty(string text) => text.Trim() is { Length: > 0 } trimmed ? trimmed : null;
}
