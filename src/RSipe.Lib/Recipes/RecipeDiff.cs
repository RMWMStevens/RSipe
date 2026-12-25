namespace RSipe.Lib.Recipes;

/// <summary>
/// What differs between an old state of a recipe and the current one. Each list has one flag per ingredient line, step or
/// variation of the old state, in its order: true when the current recipe has none that is equal to it. Each count is the
/// larger of the old ones without a match and the current ones without one, so one edited line counts once.
/// </summary>
public sealed record RecipeDiff(
    RecipeDiffFields Fields,
    int Ingredients,
    int Steps,
    int Variations,
    IReadOnlyList<bool> IngredientDiffers,
    IReadOnlyList<bool> StepDiffers,
    IReadOnlyList<bool> VariationDiffers)
{
    // Between the parts of a variation's key. Cleaning takes control characters out of every text of a save.
    private const char Separator = '\u001f';

    /// <summary>Returns what of <paramref name="then"/> differs from <paramref name="now"/>.</summary>
    public static RecipeDiff Of(RecipeSave then, RecipeSave now)
    {
        var lines = Match(then.Ingredients, now.Ingredients);
        var steps = Match(then.Steps, now.Steps);
        var variations = Match(Keys(then), Keys(now));

        var fields = RecipeDiffFields.None;
        Differs(then.Name != now.Name, RecipeDiffFields.Name);
        Differs(then.Description != now.Description, RecipeDiffFields.Description);
        Differs(then.Types != now.Types, RecipeDiffFields.Types);
        Differs(then.Seasons != now.Seasons, RecipeDiffFields.Seasons);
        // A version from before style, spice or language existed has none, and a restore of it keeps the current one.
        Differs(then.Style is not null && then.Style != now.Style, RecipeDiffFields.Style);
        Differs(then.Spice is not null && then.Spice != now.Spice, RecipeDiffFields.Spice);
        Differs(then.YieldAmount != now.YieldAmount || then.YieldUnit != now.YieldUnit, RecipeDiffFields.Yield);
        Differs(then.ReadyInMinutes != now.ReadyInMinutes, RecipeDiffFields.ReadyIn);
        Differs(then.StepLayout != now.StepLayout, RecipeDiffFields.Layout);
        Differs(then.Language is not null && then.Language != now.Language, RecipeDiffFields.Language);
        Differs(
            (then.SourceKind, then.SourceName, then.SourceBrand, then.SourceLink, then.SourceBarcode)
                != (now.SourceKind, now.SourceName, now.SourceBrand, now.SourceLink, now.SourceBarcode),
            RecipeDiffFields.Source);
        Differs(lines.Count == 0 && !then.Ingredients.SequenceEqual(now.Ingredients), RecipeDiffFields.IngredientOrder);
        Differs(steps.Count == 0 && !then.Steps.SequenceEqual(now.Steps), RecipeDiffFields.StepOrder);

        return new RecipeDiff(fields, lines.Count, steps.Count, variations.Count, lines.Flags, steps.Flags, variations.Flags);

        void Differs(bool differs, RecipeDiffFields field)
        {
            if (differs)
            {
                fields |= field;
            }
        }
    }

    private static (bool[] Flags, int Count) Match<T>(IReadOnlyList<T> then, IReadOnlyList<T> now)
        where T : notnull
    {
        var left = now.ToList();
        var flags = then.Select(item => !left.Remove(item)).ToArray();
        return (flags, Math.Max(flags.Count(flag => flag), left.Count));
    }

    // A variation points at the recipe's lines and steps by position, so its key holds what it points at instead: a new
    // line higher up must not make every variation differ.
    private static List<string> Keys(RecipeSave save) =>
        [.. (save.Variations ?? []).Select(variation => string.Join(Separator,
        [
            variation.Name,
            variation.Code.ToString(),
            .. variation.Changes.Select(change => $"{change.Kind}{Separator}{At(save.Ingredients, change.FromLine)}{Separator}{change.To}"),
            .. variation.Steps.Select(step => $"{step.Text}{Separator}{step.DurationMinutes}{Separator}{step.IsPrep}{Separator}{At(save.Steps, step.ReplacesStep)}{Separator}{At(save.Steps, step.AfterStep)}"),
        ]))];

    private static string At<T>(IReadOnlyList<T> items, int? position) =>
        position is { } at && at >= 0 && at < items.Count ? items[at]!.ToString()! : position?.ToString() ?? "";
}
