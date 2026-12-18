namespace RSipe.Lib.Recipes;

/// <summary>
/// The energy, protein, carbohydrate and fat of one portion of a recipe, and the ingredients that could not be counted.
/// The block on the recipe page, in cooking mode, in print and on the shared page shows this, worked out here once so all
/// four agree. Docs: docs/features/nutrition.md.
/// </summary>
/// <remarks>A class, not a record: nothing compares or prints it, and a record's generated members add to the client's download.</remarks>
public sealed class RecipeNutrition
{
    /// <summary>Energy per portion, in kcal.</summary>
    public required decimal Kcal { get; init; }

    /// <summary>Protein per portion, in g.</summary>
    public required decimal Protein { get; init; }

    /// <summary>Carbohydrate per portion, in g.</summary>
    public required decimal Carbohydrate { get; init; }

    /// <summary>Fat per portion, in g.</summary>
    public required decimal Fat { get; init; }

    /// <summary>The number of lines that went into the sums; with none, the four values mean nothing.</summary>
    public required int Counted { get; init; }

    /// <summary>The ingredients of the lines that could not be weighed, each once, in order of first use.</summary>
    public required IReadOnlyList<IngredientName> NotCounted { get; init; }

    /// <summary>What a portion is: a person, a piece or a tin.</summary>
    public required YieldUnit Portion { get; init; }

    /// <summary>True when the recipe has no ingredient lines: there is nothing to show.</summary>
    public bool IsEmpty => Counted == 0 && NotCounted.Count == 0;

    /// <summary>
    /// Returns the nutrition of one portion of a recipe with these lines (as the author wrote them, not scaled: the servings
    /// the reader picks do not change a portion). The lines' sums are divided by the yield: per person for people, per piece
    /// for pieces and per tin for tins. A line whose grams are not known (<see cref="LineWeight.Grams"/>) adds nothing, and
    /// its ingredient is named in <see cref="NotCounted"/>.
    /// </summary>
    public static RecipeNutrition Of(IEnumerable<RecipeIngredientLine> lines, int yieldAmount, YieldUnit yieldUnit)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(yieldAmount, 1);

        decimal kcal = 0, protein = 0, carbohydrate = 0, fat = 0;
        var counted = 0;
        var notCounted = new List<IngredientName>();
        foreach (var line in lines)
        {
            if (LineWeight.Grams(line) is { } grams && line.Ingredient.Nutrition is { } values)
            {
                var factor = grams / 100m;
                kcal += values.Kcal * factor;
                protein += values.Protein * factor;
                carbohydrate += values.Carbohydrate * factor;
                fat += values.Fat * factor;
                counted++;
            }
            else if (notCounted.All(known => known.Id != line.Ingredient.Id))
            {
                notCounted.Add(line.Ingredient);
            }
        }

        return new RecipeNutrition
        {
            Kcal = kcal / yieldAmount,
            Protein = protein / yieldAmount,
            Carbohydrate = carbohydrate / yieldAmount,
            Fat = fat / yieldAmount,
            Counted = counted,
            NotCounted = notCounted,
            Portion = yieldUnit,
        };
    }
}
