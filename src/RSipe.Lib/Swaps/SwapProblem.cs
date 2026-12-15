namespace RSipe.Lib.Swaps;

/// <summary>The first rule a save of a swap breaks.</summary>
public enum SwapProblem
{
    /// <summary>The swap replaces an ingredient with itself.</summary>
    SameIngredient,

    /// <summary>The factor is outside <see cref="SwapRules.FactorMin"/> to <see cref="SwapRules.FactorMax"/>.</summary>
    Factor,

    /// <summary>The unit is not one the recipes know.</summary>
    Unit,

    /// <summary>A tip is longer than <see cref="SwapRules.TipMax"/> characters.</summary>
    TipTooLong,

    /// <summary>The pair has a swap already.</summary>
    Duplicate,

    /// <summary>An ingredient is not in the catalogue, or has no checked labels.</summary>
    UnknownIngredient,

    /// <summary>A tip holds a link, an email address or a phone number.</summary>
    ContactInTip,
}
