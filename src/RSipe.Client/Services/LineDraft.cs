using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>An ingredient line as the editor holds it: the amount as typed, and the ingredient picked or typed.</summary>
public sealed class LineDraft
{
    public string AmountText { get; set; } = "";

    public Unit Unit { get; set; } = Unit.Gram;

    /// <summary>The catalogue ingredient, or <see langword="null"/> for a new one named by <see cref="NewName"/>.</summary>
    public IngredientName? Ingredient { get; set; }

    public string NewName { get; set; } = "";

    public string? Section { get; set; }

    public string Note { get; set; } = "";

    public bool DontScale { get; set; }

    /// <summary>True for an imported line that could not be read whole, until the author saves it in the line form.</summary>
    public bool ToCheck { get; set; }

    public LineDraft Copy() => (LineDraft)MemberwiseClone();
}
