using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.Lib.Swaps;

/// <summary>The limits of a swap and its checks that need no database.</summary>
public static class SwapRules
{
    public const decimal FactorMin = 0.01m;

    public const decimal FactorMax = 100m;

    /// <summary>The most characters of a tip, in each language.</summary>
    public const int TipMax = 200;

    /// <summary>Returns the first rule <paramref name="save"/> breaks, or <see langword="null"/> when it keeps to them all.</summary>
    public static SwapProblem? Check(SwapSave save) =>
        save.FromIngredientId == save.ToIngredientId ? SwapProblem.SameIngredient : Check(new SwapChange(save.Factor, save.Unit, save.TipNl, save.TipEn));

    /// <summary>Returns the first rule <paramref name="change"/> breaks, or <see langword="null"/> when it keeps to them all.</summary>
    public static SwapProblem? Check(SwapChange change)
    {
        if (change.Factor is < FactorMin or > FactorMax)
            return SwapProblem.Factor;
        if (change.Unit is { } unit && !Enum.IsDefined(unit))
            return SwapProblem.Unit;

        if (Tip(change.TipNl).Length > TipMax || Tip(change.TipEn).Length > TipMax)
            return SwapProblem.TipTooLong;

        return FindContactInTips(change) is null ? null : SwapProblem.ContactInTip;
    }

    /// <summary>
    /// Returns the error for the first tip with a link, an email address or a phone number, on the field <c>tipNl</c> or
    /// <c>tipEn</c>, else <see langword="null"/>.
    /// </summary>
    public static RuleError? FindContactInTips(SwapChange change) =>
        RecipeRules.ContactError("tipNl", Tip(change.TipNl)) ?? RecipeRules.ContactError("tipEn", Tip(change.TipEn));

    /// <summary>Returns the tip as it is stored: without invisible characters, trimmed, or <see langword="null"/> when empty.</summary>
    public static string? Stored(string? tip) => Tip(tip) is { Length: > 0 } text ? text : null;

    private static string Tip(string? tip) => InvisibleText.Remove(tip)?.Trim() ?? "";
}
