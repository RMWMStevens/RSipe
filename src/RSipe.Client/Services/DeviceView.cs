using System.Globalization;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// What the device keeps of a recipe, as the pages show a recipe: <c>Of</c> for one that only this device has,
/// <c>Over</c> for a waiting edit laid over the server's recipe. What only the device has is the member's draft, except
/// another member's recipe (<see cref="DeviceRecipe.Other"/>): that one stays theirs, and published.
/// </summary>
public static class DeviceView
{
    /// <summary>The cards of the recipes that only this device has: new ones, and saves for a recipe that is gone from the server.</summary>
    public static List<RecipeSummary> OnlyHere(IEnumerable<DeviceRecipe> unsent) =>
        [.. unsent.Where(recipe => recipe.Id < 0 || recipe.Problem == DeviceProblem.Gone).OrderByDescending(recipe => recipe.QueuedAt).Select(Summary)];

    internal static RecipeDetails Of(DeviceRecipe kept, string? authorName)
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
            IsDraft: kept.Other is null,
            IsMine: kept.Other is null,
            kept.Other is { } other ? other.Name : authorName,
            kept.Version,
            [.. draft.Lines.Select(Line)],
            draft.ToRecipeSteps(),
            [.. draft.Variations.Select(variation => Variation(draft, variation))],
            [],
            Language: draft.Language,
            SourceBarcode: NullWhenEmpty(draft.SourceBarcode),
            Seasons: draft.Seasons ?? RecipeSeasons.None,
            Style: draft.Style ?? RecipeStyle.None,
            Spice: draft.Spice ?? RecipeSpice.None,
            BasedOn: draft.BasedOn);
    }

    /// <summary>The <see cref="RecipeDetails.ContentStamp"/> of a recipe with a save on the device laid over it, which no server answer has.</summary>
    internal const int Waiting = -1;

    /// <summary>
    /// The server's recipe with the save that waits on the device laid over it, so the member reads and cooks what they typed.
    /// Photos, the pin and what other members added stay the server's. Never kept: it is made again at each read.
    /// A contributed variation points at lines and steps by position, so it is left out while the edit changes those: the
    /// server fits it again when the save lands.
    /// </summary>
    internal static RecipeDetails Over(RecipeDetails recipe, DeviceRecipe kept)
    {
        var edit = Of(kept, recipe.AuthorName);
        // What the shop needs to know about an ingredient comes with the server's lines, not with the typed form.
        var known = recipe.Ingredients.GroupBy(line => line.Ingredient.Id).ToDictionary(group => group.Key, group => group.First());
        return recipe with
        {
            Name = edit.Name,
            Description = edit.Description,
            Types = edit.Types,
            // A form of an app without the field keeps the server's, as its save does.
            Seasons = kept.Form.Seasons ?? recipe.Seasons,
            Style = kept.Form.Style ?? recipe.Style,
            Spice = kept.Form.Spice ?? recipe.Spice,
            YieldAmount = edit.YieldAmount,
            YieldUnit = edit.YieldUnit,
            ReadyInMinutes = edit.ReadyInMinutes,
            StepLayout = edit.StepLayout,
            SourceKind = edit.SourceKind,
            SourceName = edit.SourceName,
            SourceBrand = edit.SourceBrand,
            SourceLink = edit.SourceLink,
            SourceBarcode = edit.SourceBarcode,
            Language = edit.Language,
            Ingredients = [.. edit.Ingredients.Select(line => known.TryGetValue(line.Ingredient.Id, out var seen)
                ? line with { ShopSection = seen.ShopSection, IsStaple = seen.IsStaple, Pack = seen.Pack, DaysFresh = seen.DaysFresh }
                : line)],
            Steps = edit.Steps,
            Variations = edit.Variations,
            ContributedVariations = SamePositions(recipe, edit) ? recipe.ContributedVariations : [],
            Translated = null,
            ContentStamp = Waiting,
        };
    }

    // What a contributed variation keeps a copy of: each line's ingredient, amount and unit, and each step's text.
    private static bool SamePositions(RecipeDetails server, RecipeDetails edit) =>
        server.Ingredients.Select(line => (line.Ingredient.Id, line.Amount, line.Unit))
            .SequenceEqual(edit.Ingredients.Select(line => (line.Ingredient.Id, line.Amount, line.Unit)))
        && server.Steps.Select(step => step.Text.Trim()).SequenceEqual(edit.Steps.Select(step => step.Text.Trim()));

    private static RecipeSummary Summary(DeviceRecipe kept)
    {
        var recipe = Of(kept, null);
        return new RecipeSummary(recipe.Id, recipe.Name, recipe.Types, recipe.ReadyInMinutes, recipe.AuthorName, recipe.IsDraft, recipe.IsMine,
            Language: recipe.Language, Seasons: recipe.Seasons, Style: recipe.Style, Spice: recipe.Spice, SourceKind: recipe.SourceKind);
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
