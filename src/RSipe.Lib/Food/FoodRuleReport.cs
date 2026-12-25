using RSipe.Lib.Recipes;

namespace RSipe.Lib.Food;

/// <summary>
/// What a member's food rules say about the lines of a recipe as one variation shows them, and about its
/// steps: which lines to leave out, which to check, which are disliked, and where a step names an avoided
/// ingredient. The recipe page and cooking mode both show it. Made once per variation and per change of rules.
/// </summary>
public sealed class FoodRuleReport
{
    /// <summary>The report of no rules, or of no lines: nothing is marked.</summary>
    public static FoodRuleReport None { get; } = new([], []);

    private readonly IngredientMentions? _mentions;
    private readonly Dictionary<string, IngredientName> _avoided = new(StringComparer.Ordinal);

    private FoodRuleReport(IReadOnlyList<AppliedLine> lines, IReadOnlyList<LineCheck> checks, IReadOnlyList<string>? invited = null, IReadOnlyList<string>? notSharing = null)
    {
        Lines = [.. lines];
        Checks = checks;
        Invited = invited ?? [];
        NotSharing = notSharing ?? [];
        foreach (var (line, check) in lines.Zip(checks))
        {
            if (check.Status == FoodRuleStatus.Avoid)
            {
                _avoided.TryAdd(CoverageIngredient.Of(line.Line.Ingredient).Key, line.Line.Ingredient);
            }
        }

        // Every shown ingredient takes part, so "coconut milk" wins over "milk" and is not struck for it.
        if (_avoided.Count > 0)
        {
            _mentions = IngredientMentions.Of(lines.Select(line => CoverageIngredient.Of(line.Line.Ingredient)));
        }
    }

    /// <summary>The people eating who have not accepted the invite to the group yet: their rules are not checked.</summary>
    public IReadOnlyList<string> Invited { get; }

    /// <summary>The people eating who do not share their rules: their rules are not checked.</summary>
    public IReadOnlyList<string> NotSharing { get; }

    /// <summary>True when a person eating is not checked: the page says so, also when no line is avoided.</summary>
    public bool HasGaps => Invited.Count > 0 || NotSharing.Count > 0;

    /// <summary>The ingredient lines the check was made for.</summary>
    public IReadOnlyList<AppliedLine> Lines { get; }

    /// <summary>The check of each line, in the order of <see cref="Lines"/>.</summary>
    public IReadOnlyList<LineCheck> Checks { get; }

    /// <summary>What the spice limits say about the recipe; <see langword="null"/> for nothing. It marks no line.</summary>
    public SpiceWarning? Spice { get; private init; }

    /// <summary>True when no line is an Avoid, a Check or a Dislike: the lines show nothing new.</summary>
    public bool IsEmpty => Checks.All(check => check.Status == FoodRuleStatus.Fits);

    /// <summary>The number of lines to leave out.</summary>
    public int AvoidCount => Checks.Count(check => check.Status == FoodRuleStatus.Avoid);

    public bool HasAvoid => AvoidCount > 0;

    /// <summary>Returns the lines with this status, with the check of each, in the order of the list.</summary>
    public IEnumerable<(AppliedLine Line, LineCheck Check)> With(FoodRuleStatus status) =>
        Lines.Zip(Checks).Where(pair => pair.Second.Status == status);

    /// <summary>The check of line number <paramref name="position"/> of <see cref="Lines"/>.</summary>
    public LineCheck Check(int position) => position >= 0 && position < Checks.Count ? Checks[position] : LineCheck.Fits;

    /// <summary>
    /// Returns where <paramref name="text"/> (the text of a step as shown) names an ingredient to leave out, in
    /// the order they stand. The same words as the amounts in steps use (<see cref="IngredientMentions"/>).
    /// </summary>
    public IReadOnlyList<StepStrike> StrikesIn(string text) =>
        _mentions is null
            ? []
            : [.. _mentions.Find(text)
                .Where(mention => _avoided.ContainsKey(mention.Key))
                .Select(mention => new StepStrike(mention.Start, mention.Length, _avoided[mention.Key]))];

    /// <summary>Returns the report for <paramref name="rules"/> and the lines of one variation, with what <paramref name="spice"/> says about them.</summary>
    public static FoodRuleReport Of(FoodRules rules, IReadOnlyList<AppliedLine> lines, SpiceWarning? spice = null) =>
        rules.HasRules || spice is not null
            ? new FoodRuleReport(lines, [.. lines.Select(line => FoodRuleCheck.Of(rules, line.Line.Ingredient))]) { Spice = spice }
            : None;

    /// <summary>
    /// Returns the report for the member's own rules, the part of the others eating and any guests, and the lines of one
    /// variation. A line only the others avoid says whose rule it is (<see cref="LineCheck.Others"/>), and the report names the people who are not checked.
    /// <paramref name="level"/> is the recipe's spice level and <paramref name="code"/> the variation shown, for <see cref="Spice"/>.
    /// </summary>
    public static FoodRuleReport Of(CheckedFoodRules rules, IReadOnlyList<AppliedLine> lines, RecipeSpice level = RecipeSpice.None, VariationCode? code = null)
    {
        var spice = SpiceWarning.Of(rules, level, code, lines.Select(line => line.Line.Ingredient));
        var group = rules.Group;
        if (group is null && rules.Guests is null)
            return Of(rules.Mine, lines, spice);

        var merged = rules.Merged;
        return merged.HasRules || spice is not null || group is { } && (group.Invited.Count > 0 || group.NotSharing.Count > 0 || group.People.Any(person => person.DislikeIngredients.Count > 0))
            ? new FoodRuleReport(
                lines,
                [.. lines.Select(line => FoodRuleCheck.Of(rules.Mine, merged, group, line.Line.Ingredient, rules.Guests, rules.GuestsOfMeal))],
                group?.Invited,
                group?.NotSharing)
            { Spice = spice }
            : None;
    }
}
