using RSipe.Lib.Recipes;

namespace RSipe.Lib.Swaps;

/// <summary>
/// One swap of the catalogue: <see cref="To"/> can take the place of <see cref="From"/>. A line's new amount is its
/// amount times <see cref="Factor"/>, in <see cref="Unit"/> when it has one (an egg becomes ml of aquafaba), else in the
/// line's own unit. The API lists swaps by the ingredient they replace; for one ingredient the order is the preference
/// order: the first swap that fits wins.
/// </summary>
public sealed record CatalogueSwap(int Id, IngredientName From, IngredientName To, decimal Factor, Unit? Unit, string? TipNl, string? TipEn)
{
    /// <summary>Returns the tip in <paramref name="language"/> (<c>nl</c> or <c>en</c>), else the other language, else <see langword="null"/>.</summary>
    public string? Tip(string language)
    {
        var own = language == "nl" ? TipNl : TipEn;
        var other = language == "nl" ? TipEn : TipNl;
        return !string.IsNullOrWhiteSpace(own) ? own : string.IsNullOrWhiteSpace(other) ? null : other;
    }
}
