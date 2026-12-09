namespace RSipe.Lib.Recipes;

/// <summary>
/// A piece of a step text, and the ingredient lines whose amounts show right after it. Without
/// <paramref name="Lines"/> nothing follows the text.
/// </summary>
public sealed record StepPiece(string Text, IReadOnlyList<RecipeIngredientLine> Lines);

/// <summary>
/// The amounts a recipe shows inside its steps: where a step first names an ingredient, the amount of
/// that ingredient follows ("snijd de ui (1½)"). Later mentions, in the same step or a later one, show
/// the text as written. An ingredient on several lines shows the amount of each line. A line without an
/// amount adds nothing, and an ingredient with no amount at all shows no brackets.
/// </summary>
/// <remarks>
/// The step texts are not changed: joining the texts of a step's pieces gives the step text back. The
/// pieces hold the lines, not the numbers, so a change of servings only scales them again. Names are
/// found by <see cref="IngredientMatcher"/>, the same as the coverage check.
/// </remarks>
public sealed class StepAmounts
{
    private readonly IReadOnlyList<IReadOnlyList<StepPiece>> _steps;

    private StepAmounts(IReadOnlyList<IReadOnlyList<StepPiece>> steps, bool any)
    {
        _steps = steps;
        Any = any;
    }

    /// <summary>True when at least one step shows an amount.</summary>
    public bool Any { get; }

    /// <summary>The pieces of the step with this number, from 1, in the order the recipe page numbers the steps.</summary>
    public IReadOnlyList<StepPiece> this[int number] => _steps[number - 1];

    /// <summary>Builds the pieces for steps in their numbered order, and the ingredient lines of the recipe in its list order.</summary>
    public static StepAmounts Of(IReadOnlyList<string> stepTexts, IReadOnlyList<RecipeIngredientLine> lines)
    {
        var linesOf = new Dictionary<string, List<RecipeIngredientLine>>(StringComparer.Ordinal);
        var ingredients = new List<CoverageIngredient>();
        foreach (var line in lines)
        {
            var ingredient = CoverageIngredient.Of(line.Ingredient);
            if (!linesOf.TryGetValue(ingredient.Key, out var known))
            {
                linesOf[ingredient.Key] = known = [];
                ingredients.Add(ingredient);
            }

            if (line.Amount is not null)
                known.Add(line);
        }

        var matcher = IngredientMatcher.Of(ingredients);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var any = false;
        var steps = new List<IReadOnlyList<StepPiece>>();
        foreach (var text in stepTexts)
        {
            var pieces = new List<StepPiece>();
            var position = 0;
            foreach (var mention in matcher.Find(text))
            {
                // Only the first mention in the recipe shows an amount, also for an ingredient that has none.
                if (!seen.Add(mention.Key) || linesOf[mention.Key] is not { Count: > 0 } amounts)
                    continue;

                any = true;
                if (mention.End == position && pieces.Count > 0)
                {
                    // Two ingredients that share a name: both amounts follow it.
                    var last = pieces[^1];
                    pieces[^1] = last with { Lines = [.. last.Lines, .. amounts] };
                    continue;
                }

                pieces.Add(new StepPiece(text[position..mention.End], amounts));
                position = mention.End;
            }

            pieces.Add(new StepPiece(text[position..], []));
            steps.Add(pieces);
        }

        return new StepAmounts(steps, any);
    }
}
