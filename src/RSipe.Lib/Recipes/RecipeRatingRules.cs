namespace RSipe.Lib.Recipes;

/// <summary>The rules of a rating, for the server and the form.</summary>
public static class RecipeRatingRules
{
    /// <summary>The lowest number of stars.</summary>
    public const int Min = 1;

    /// <summary>The highest number of stars.</summary>
    public const int Max = 5;

    /// <summary>The fields a broken rule names, in camel case, as in the JSON.</summary>
    public const string WouldMakeAgainField = "wouldMakeAgain";

    public const string TasteField = "taste";

    public const string TimeRightField = "timeRight";

    public const string EaseField = "ease";

    public const string ContributedVariationField = "contributedVariationId";

    public const string AuthorVariationField = "authorVariationName";

    /// <summary>Returns the broken rules of a rating. The variation is checked against the recipe by the server, not here.</summary>
    public static IReadOnlyList<RuleError> Check(RecipeRatingSave save)
    {
        var errors = new List<RuleError>();
        if (save.WouldMakeAgain is null)
        {
            errors.Add(new(WouldMakeAgainField, RecipeRule.Required));
        }
        else if (save.WouldMakeAgain is < Min or > Max)
        {
            errors.Add(new(WouldMakeAgainField, RecipeRule.OutOfRange));
        }

        if (save.Taste is { } taste && taste is < Min or > Max)
        {
            errors.Add(new(TasteField, RecipeRule.OutOfRange));
        }

        if (save.TimeRight is { } timeRight && timeRight is < Min or > Max)
        {
            errors.Add(new(TimeRightField, RecipeRule.OutOfRange));
        }

        if (save.Ease is { } ease && ease is < Min or > Max)
        {
            errors.Add(new(EaseField, RecipeRule.OutOfRange));
        }

        if (save.ContributedVariationId is not null && save.AuthorVariationName is not null)
        {
            errors.Add(new(ContributedVariationField, RecipeRule.UnknownValue));
        }

        if (save.AuthorVariationName is { Length: > RecipeRules.VariationNameMax })
        {
            errors.Add(new(AuthorVariationField, RecipeRule.TooLong));
        }

        return errors;
    }

    /// <summary>The average of the values, with one decimal, or <see langword="null"/> for none.</summary>
    public static double? Average(IEnumerable<int> values)
    {
        var list = values as IReadOnlyCollection<int> ?? values.ToList();
        return Average(list.Sum(), list.Count);
    }

    /// <summary>The average of <paramref name="sum"/> over <paramref name="count"/> values, with one decimal, or <see langword="null"/> for none.</summary>
    public static double? Average(int sum, int count) =>
        count == 0 ? null : Math.Round((double)sum / count, 1, MidpointRounding.AwayFromZero);
}
