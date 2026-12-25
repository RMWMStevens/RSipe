using RSipe.Lib.Groups;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.AtHome;

/// <summary>What an item on the At home list may hold, for the server and the client.</summary>
public static class AtHomeRules
{
    /// <summary>The most packs one row holds.</summary>
    public const int CountMax = 99;

    /// <summary>The most rows one list holds, ready-to-eat items included.</summary>
    public const int RowsMax = 100;

    /// <summary>The most characters a ready-to-eat item's name holds, as a group's name.</summary>
    public const int NameMax = GroupRules.NameMax;

    /// <summary>The most recipes of one kind, the start screen's and other members', that are suggested.</summary>
    public const int RecipesMax = 10;

    /// <summary>The days, today included, in which the page says an item is planned.</summary>
    public const int PlannedDays = 14;

    /// <summary>The units a pack size may use.</summary>
    public static bool IsPackUnit(Unit unit) => unit is Unit.Gram or Unit.Millilitre or Unit.Piece;

    /// <summary>
    /// Returns the rule an add breaks, or <see langword="null"/>. An add holds an ingredient from the catalogue
    /// or a typed name for a ready-to-eat item (<see cref="GroupRules.CheckName"/>), not both. The count stays
    /// within 1 to <see cref="CountMax"/>. A pack size uses g, ml or pieces, with both halves set or both empty.
    /// A ready-to-eat item has no pack and no freezer tick.
    /// </summary>
    public static RuleError? Problem(AtHomeAddRequest request)
    {
        if (request.Count is < 1 or > CountMax)
        {
            return new("count", request.Count > CountMax ? RecipeRule.TooMany : RecipeRule.OutOfRange);
        }

        if (request.IngredientId is > 0)
        {
            return string.IsNullOrEmpty(GroupRules.Clean(request.Name))
                ? PackProblem(request.PackAmount, request.PackUnit)
                : new("name", RecipeRule.UnknownValue);
        }

        // A ready-to-eat item: a typed name, and nothing an ingredient row has.
        if (GroupRules.CheckName(request.Name) is { } error)
        {
            return error;
        }

        if (request.PackAmount is not null || request.PackUnit is not null)
        {
            return new("packAmount", RecipeRule.UnknownValue);
        }

        return request.InFreezer ? new("inFreezer", RecipeRule.UnknownValue) : null;
    }

    /// <summary>Returns the rule a change of pack size or freezer tick breaks, or <see langword="null"/>.</summary>
    public static RuleError? Problem(AtHomeUpdateRequest request) => PackProblem(request.PackAmount, request.PackUnit);

    /// <summary>Returns the rule a step breaks, or <see langword="null"/>: the step is one pack more or one less.</summary>
    public static RuleError? Problem(AtHomeStepRequest request) =>
        request.Delta is 1 or -1 ? null : new("delta", RecipeRule.OutOfRange);

    private static RuleError? PackProblem(int? amount, Unit? unit)
    {
        if (amount is null && unit is null)
        {
            return null;
        }

        if (amount is null || unit is null)
        {
            return new("packUnit", RecipeRule.Required);
        }

        if (amount <= 0 || amount > RecipeRules.AmountMax)
        {
            return new("packAmount", RecipeRule.OutOfRange);
        }

        return IsPackUnit(unit.Value) ? null : new("packUnit", RecipeRule.UnknownValue);
    }
}
