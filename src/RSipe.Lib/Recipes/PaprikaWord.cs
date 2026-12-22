namespace RSipe.Lib.Recipes;

/// <summary>
/// The word "paprika" alone means two ingredients: in Dutch it is the vegetable ("rode paprika"), in English it is the name
/// of the spice ("paprikapoeder"). The recipe's language and the line's unit decide. The import, the editor and the save
/// share this rule.
/// </summary>
public static class PaprikaWord
{
    /// <summary>The catalogue's Dutch name of the vegetable.</summary>
    private const string Vegetable = "rode paprika";

    /// <summary>The catalogue's Dutch name of the spice.</summary>
    private const string Spice = "paprikapoeder";

    /// <summary>
    /// Returns the Dutch catalogue name to look up first for <paramref name="name"/> (normalized), or <paramref name="name"/>
    /// itself for every other word. Dutch: the vegetable, but the spice with a spoon or a pinch. Otherwise: the spice, but the
    /// vegetable for a bare count.
    /// </summary>
    /// <param name="name">The normalized name as typed.</param>
    /// <param name="unit">The line's unit.</param>
    /// <param name="counted">True when the line has an amount and no unit word of its own, such as "can".</param>
    /// <param name="language">The recipe's language.</param>
    public static string Lookup(string name, Unit unit, bool counted, string? language)
    {
        if (name != "paprika")
            return name;

        var vegetable = language == RecipeLanguages.Dutch
            ? unit is not (Unit.Tablespoon or Unit.Teaspoon or Unit.Pinch)
            : counted && unit is Unit.None or Unit.Piece;
        return vegetable ? Vegetable : Spice;
    }
}
