namespace RSipe.Lib.Recipes;

/// <summary>Picks the name an ingredient shows in the app's language.</summary>
public static class IngredientText
{
    /// <summary>
    /// Returns the ingredient's name in <paramref name="language"/> ("nl" or "en"), else in the other
    /// language. When the catalogue has a plural, a counted ingredient (pieces, or an amount without a
    /// unit) shows it for an amount other than 1, and a weighed or measured one always shows it:
    /// "1 onion", "1½ onions", "500 g potatoes". Spoons and pinches keep the singular: "2 tbsp onion".
    /// </summary>
    public static string Name(IngredientName ingredient, decimal? amount, Unit unit, string language)
    {
        ArgumentNullException.ThrowIfNull(ingredient);

        var dutch = (Name: ingredient.NameNl, Plural: ingredient.PluralNl);
        var english = (Name: ingredient.NameEn, Plural: ingredient.PluralEn);
        var (first, second) = language == "nl" ? (dutch, english) : (english, dutch);
        var chosen = string.IsNullOrEmpty(first.Name) ? second : first;

        if (!string.IsNullOrEmpty(chosen.Plural) && amount is { } value && UsesPlural(value, unit))
            return chosen.Plural;

        return chosen.Name ?? "";
    }

    private static bool UsesPlural(decimal amount, Unit unit) => unit switch
    {
        Unit.Piece or Unit.None => amount != 1,
        Unit.Gram or Unit.Kilogram or Unit.Millilitre or Unit.Litre => true,
        _ => false,
    };
}
