using RSipe.Lib.Import;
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

    /// <summary>
    /// True for an imported line the author must look at, until they save it in the line form: it could not be read
    /// whole, it was read with a US unit that has a UK size, or the AI picked its ingredient.
    /// </summary>
    public bool ToCheck { get; set; }

    /// <summary>
    /// For an imported line read with a US pint, quart, gallon or fluid ounce: the UK value, shown under the mark
    /// until the author saves the line. Never saved in the recipe.
    /// </summary>
    public UkValue? Uk { get; set; }

    /// <summary>The recipe's own words when the AI picked the ingredient, shown until the line is saved. Never saved in the recipe.</summary>
    public string? SourceText { get; set; }

    /// <summary>The amount as a number, or <see langword="null"/> when empty or not a number.</summary>
    public decimal? Amount => RSipe.Lib.Recipes.AmountText.TryParse(AmountText, out var amount) ? amount : null;

    /// <summary>The ingredient to show: the catalogue one, or one made from the typed name.</summary>
    public IngredientName Name => Ingredient ?? new IngredientName(0, NewName, null, NewName, null);

    public LineDraft Copy() => (LineDraft)MemberwiseClone();

    /// <summary>Takes the fields of <paramref name="other"/>, so a change that points at this line keeps pointing at it.</summary>
    public void CopyFrom(LineDraft other)
    {
        AmountText = other.AmountText;
        Unit = other.Unit;
        Ingredient = other.Ingredient;
        NewName = other.NewName;
        Section = other.Section;
        Note = other.Note;
        DontScale = other.DontScale;
        ToCheck = other.ToCheck;
        Uk = other.Uk;
        SourceText = other.SourceText;
    }

    /// <summary>The author's check of an imported line: the mark and its hints go.</summary>
    public void MarkChecked()
    {
        ToCheck = false;
        Uk = null;
        SourceText = null;
    }
}
