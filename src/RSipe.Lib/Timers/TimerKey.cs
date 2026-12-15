namespace RSipe.Lib.Timers;

/// <summary>
/// What a timer belongs to. A step timer: a recipe, the variation it is read in and the step's number on the recipe
/// page. <paramref name="Variation"/> is the variation's number (<c>RecipeVariations.Original</c>, 0, for the
/// recipe as written; negative for a variation another member added). A product timer: <paramref name="Barcode"/>
/// is the box's stored barcode, and the other three are 0, 1 and 0 (<see cref="Product"/>).
/// </summary>
public readonly record struct TimerKey(int RecipeId, int Step, int Variation, string? Barcode = null)
{
    /// <summary>The key of the cooking time timer of the box with this barcode.</summary>
    public static TimerKey Product(string barcode) => new(0, 1, 0, barcode);

    /// <summary>True for the timer of a box, false for the timer of a recipe step.</summary>
    public bool IsProduct => Barcode is not null;
}
