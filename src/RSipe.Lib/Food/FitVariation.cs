using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Food;

/// <summary>
/// Finds the variation a recipe opens in for a member's food rules. The recipe page, the shopping list and the recipe
/// list's mark all use it.
/// </summary>
public static class FitVariation
{
    /// <summary>
    /// Returns the number of the variation to open (as <see cref="RecipeVariations.Apply"/> counts them),
    /// or <see cref="RecipeVariations.Original"/>. A variation opens only when the original has a line to leave out. It
    /// fits when its code matches the rules (Vegan for a vegan diet; Vegetarian or Vegan for a vegetarian diet; Gluten
    /// free for an avoided gluten; Dairy free for an avoided milk) and shows fewer lines to leave out than the original.
    /// The author's variations come first, then the member's own contributed ones, then the other contributed ones; each
    /// group keeps the recipe's order (the author's order, best rated first). A contributed variation that needs an
    /// update never opens on its own.
    /// </summary>
    public static int Pick(FoodRules rules, RecipeDetails recipe) =>
        Opened(rules, recipe.Ingredients,
        [
            .. recipe.Variations.Select((variation, index) => new FitCandidate(index + 1, variation.Code, variation.Changes)),
            .. recipe.ContributedVariations.Select(contributed => new FitCandidate(
                contributed.Number, contributed.Variation.Code, contributed.Variation.Changes, contributed.IsMine, contributed.NeedsUpdate)),
        ])?.Candidate.Number ?? RecipeVariations.Original;

    /// <summary>
    /// Returns the number <see cref="Pick(FoodRules, RecipeDetails)"/> gives for a recipe with these lines and
    /// <paramref name="candidates"/> (the author's in order, the contributed ones best rated first), and whether that
    /// variation still has a line to leave out that no swap fixes. <paramref name="hasSwap"/> says whether an ingredient
    /// has a swap the rules allow (<see cref="Swaps.SwapPick.For"/>). For the original it returns
    /// <see cref="RecipeVariations.Original"/> and <see langword="false"/>: the caller judges the recipe as written.
    /// </summary>
    public static (int Number, bool LineLeft) Check(
        FoodRules rules, IReadOnlyList<RecipeIngredientLine> lines, IEnumerable<FitCandidate> candidates, Func<IngredientName, bool> hasSwap) =>
        Opened(rules, lines, candidates) is { } opened
            ? (opened.Candidate.Number, opened.Lines.Any(line => Avoids(rules, line) && !hasSwap(line.Ingredient)))
            : (RecipeVariations.Original, false);

    /// <summary>
    /// Judges a recipe with these lines against the rules of the Diet and Without allergens filters: the version the
    /// recipe page shows for them is the variation that opens (<see cref="Check"/>), else the recipe as written, with
    /// swaps on top. Returns <see langword="null"/> when that version still has a line to leave out that no swap fits, or
    /// a line whose labels are not known; else what it takes: a variation, swaps or nothing.
    /// </summary>
    public static RecipeFilterFit? CheckFilter(
        FoodRules rules, IReadOnlyList<RecipeIngredientLine> lines, IEnumerable<FitCandidate> candidates, Func<IngredientName, bool> hasSwap)
    {
        var opened = Opened(rules, lines, candidates);
        var swapped = false;
        foreach (var line in opened?.Lines ?? lines)
        {
            var status = FoodRuleCheck.Of(rules, line.Ingredient).Status;
            if (status == FoodRuleStatus.Check || (status == FoodRuleStatus.Avoid && !hasSwap(line.Ingredient)))
                return null;

            swapped |= status == FoodRuleStatus.Avoid;
        }

        return opened is not null ? RecipeFilterFit.Variation : swapped ? RecipeFilterFit.Swaps : RecipeFilterFit.None;
    }

    /// <summary>
    /// Returns the codes of the variations that can open for these rules. None means that no variation opens: no rules,
    /// or only ones no code promises anything about (an avoided ingredient, eggs, a fish or meat diet).
    /// </summary>
    public static IReadOnlySet<VariationCode> CodesFor(FoodRules rules)
    {
        // A code fits a vegan or vegetarian diet when its promise is as strict as the diet; a code fits an avoided
        // allergen when it promises to be without it. A fish or meat diet picks no code.
        var strictDiet = rules.Diet is DietLevel.Vegan or DietLevel.Vegetarian ? rules.Diet : null;
        var codes = new HashSet<VariationCode>();
        foreach (var code in Enum.GetValues<VariationCode>())
        {
            var (maxDiet, without) = VariationCodeCheck.Guard(code);
            if (maxDiet is { } highest && strictDiet is { } diet && highest <= diet)
            {
                codes.Add(code);
            }
            if (without != Allergens.None && rules.AvoidAllergens.HasFlag(without))
            {
                codes.Add(code);
            }
        }

        return codes;
    }

    // The candidate that opens, with the lines it shows.
    private static (FitCandidate Candidate, IReadOnlyList<RecipeIngredientLine> Lines)? Opened(
        FoodRules rules, IReadOnlyList<RecipeIngredientLine> lines, IEnumerable<FitCandidate> candidates)
    {
        var original = lines.Count(line => Avoids(rules, line));
        if (original == 0)
            return null;

        var codes = CodesFor(rules);
        // A stable sort: each group keeps the order it came in. The author's numbers are positive, a contributed one's negative.
        foreach (var candidate in candidates.OrderBy(candidate => candidate.Number > 0 ? 0 : candidate.IsMine ? 1 : 2))
        {
            if (candidate.NeedsUpdate || !codes.Contains(candidate.Code))
                continue;

            var shown = RecipeVariations.ResultLines(lines, candidate.Changes);
            if (shown.Count(line => Avoids(rules, line)) < original)
                return (candidate, shown);
        }

        return null;
    }

    private static bool Avoids(FoodRules rules, RecipeIngredientLine line) => FoodRuleCheck.Of(rules, line.Ingredient).Status == FoodRuleStatus.Avoid;
}
