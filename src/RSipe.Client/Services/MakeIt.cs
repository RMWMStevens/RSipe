using RSipe.Lib.Recipes;
using RSipe.Lib.Swaps;

namespace RSipe.Client.Services;

/// <summary>
/// The "Make it vegan" request of an address (<c>?make=vegan</c>) and the variation it fills in. The editor and the page that
/// adds a contributed variation both read it, so the two answer the same.
/// </summary>
public static class MakeIt
{
    /// <summary>Returns the code the <c>make</c> value of an address names, or <see langword="null"/> when it names none of the four.</summary>
    public static VariationCode? CodeOf(string? text) =>
        Enum.TryParse<VariationCode>(text, ignoreCase: true, out var code) && MakeVariation.Codes.Contains(code) ? code : null;

    /// <summary>
    /// Returns the variation to start from for the recipe and the code, or <see langword="null"/> when the recipe does not offer the
    /// code (<see cref="MakeVariation.Offered"/>).
    /// </summary>
    public static MakeVariation.Made? Build(RecipeDetails recipe, VariationCode code, string name, SwapStore swaps, string language) =>
        MakeVariation.Offered(recipe, code) ? MakeVariation.Build(recipe, code, name, swaps.Swaps, language) : null;
}
