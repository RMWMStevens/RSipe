using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

/// <summary>
/// Makes synthetic saves whose body is an exact number of bytes, for the size rule's checks. The text is plain ASCII
/// ('a', one byte each), so a length in characters is a length in bytes. Also compiled into the app's tests.
/// </summary>
public static class SizedRecipes
{
    /// <summary>
    /// A save that keeps to every field rule and whose body is exactly <paramref name="bytes"/>: variations with steps of the longest
    /// length, then the description, the name and a note take the rest. Works from about 1,000 to 1,000,000 bytes.
    /// With <paramref name="ingredientId"/> the line names that catalogue ingredient, as a stored recipe does when it is read back.
    /// </summary>
    public static RecipeSave Recipe(long bytes, int? ingredientId = null)
    {
        var count = FullSteps(bytes, steps => RecipeRules.BodyBytes(Build(steps, 0, ingredientId)));
        var recipe = Build(count, (int)(bytes - RecipeRules.BodyBytes(Build(count, 0, ingredientId))), ingredientId);
        if (RecipeRules.BodyBytes(recipe) != bytes || RecipeRules.CheckSave(recipe).Any(error => error.Rule != RecipeRule.TooBig))
        {
            throw new InvalidOperationException($"No valid recipe of {bytes} bytes.");
        }

        return recipe;
    }

    /// <summary>
    /// A contributed variation whose body is exactly <paramref name="bytes"/>. Over about 100,000 bytes it has more steps than a
    /// variation may have, so it breaks the step rules too: it is for checking the size rule only.
    /// </summary>
    public static ContributedVariationSave Contributed(long bytes)
    {
        var count = FullSteps(bytes, steps => RecipeRules.BodyBytes(BuildContributed(steps, 0)));
        var save = BuildContributed(count, (int)(bytes - RecipeRules.BodyBytes(BuildContributed(count, 0))));
        return RecipeRules.BodyBytes(save) == bytes ? save : throw new InvalidOperationException($"No contributed variation of {bytes} bytes.");
    }

    // The most steps of the longest length that keep the body at or under `bytes`.
    private static int FullSteps(long bytes, Func<int, long> bodyOf)
    {
        var empty = bodyOf(0);
        var count = (int)Math.Max(0, (bytes - empty) / (bodyOf(1) - empty + 1));
        while (count > 0 && bodyOf(count) > bytes)
        {
            count--;
        }
        while (bodyOf(count + 1) <= bytes)
        {
            count++;
        }

        return count;
    }

    // `count` steps of the longest length, spread over variations. `extra` more bytes go into the description
    // (up to its limit), then the name, then the ingredient's note.
    private static RecipeSave Build(int count, int extra, int? ingredientId)
    {
        var description = Math.Min(extra, RecipeRules.DescriptionMax);
        var name = Math.Min(extra - description, RecipeRules.NameMax - 1);
        var note = extra - description - name;
        var variations = new List<RecipeVariationSave>();
        // The recipe has one step, so a variation may add 49.
        const int PerVariation = RecipeRules.StepsMax - 1;
        for (var first = 0; first < count; first += PerVariation)
        {
            var steps = Enumerable.Range(first, Math.Min(PerVariation, count - first)).Select(_ => Filler()).ToList();
            variations.Add(new RecipeVariationSave($"Variation {variations.Count + 1}", [], steps));
        }

        return new RecipeSave(
            "a" + new string('a', name),
            new string('a', description),
            RecipeTypes.Dinner,
            4,
            YieldUnit.People,
            40,
            StepLayout.OneList,
            SourceKind.Own,
            null,
            null,
            null,
            1,
            [ingredientId is { } id
                ? new RecipeIngredientSave(1m, Unit.Piece, id, null, null, null, new string('a', note), false)
                : new RecipeIngredientSave(1m, Unit.Piece, null, "onion", "en", null, new string('a', note), false)],
            [new RecipeStep("Chop the onion.", 5, false)],
            variations);
    }

    private static ContributedVariationSave BuildContributed(int count, int nameLength) =>
        new(1, "a" + new string('a', nameLength), [], [.. Enumerable.Range(0, count).Select(_ => Filler())]);

    private static RecipeVariationStep Filler() => new(new string('a', RecipeRules.StepTextMax), null, false, null, -1);
}
