using RSipe.Lib.Recipes;

namespace RSipe.Lib.Import;

/// <summary>The unit words of an ingredient line, in Dutch and English.</summary>
internal static class UnitWords
{
    private static readonly Dictionary<string, UnitWord> Words = Build();

    /// <summary>Looks up a unit word, ignoring case, points ("tsp.", "e.l.") and a final "(s)" ("eetlepel(s)").</summary>
    public static bool TryGet(string word, out UnitWord unit)
    {
        var key = word.Replace(".", "", StringComparison.Ordinal).ToLowerInvariant();
        if (key.EndsWith("(s)", StringComparison.Ordinal))
        {
            key = key[..^3];
        }
        return Words.TryGetValue(key, out unit);
    }

    private static Dictionary<string, UnitWord> Build()
    {
        var words = new Dictionary<string, UnitWord>(StringComparer.Ordinal);
        void Add(string names, Unit unit, decimal factor = 1m, UsUnit us = UsUnit.None)
        {
            foreach (var name in names.Split(' '))
            {
                words[name] = new UnitWord(unit, factor, us);
            }
        }

        Add("g gr gram grams gramme grammen", Unit.Gram);
        Add("kg kilo kilogram kilograms kilogrammen", Unit.Kilogram);
        Add("ml milliliter milliliters millilitre millilitres", Unit.Millilitre);
        Add("cl centiliter centiliters centilitre centilitres", Unit.Millilitre, 10m);
        Add("dl deciliter deciliters decilitre decilitres", Unit.Millilitre, 100m);
        Add("l liter liters litre litres", Unit.Litre);
        Add("pond", Unit.Gram, 500m);
        Add("ons", Unit.Gram, 100m);
        Add("el eetl eetlepel eetlepels tbsp tbs tablespoon tablespoons", Unit.Tablespoon);
        Add("tl theel theelepel theelepels tsp teaspoon teaspoons", Unit.Teaspoon);
        Add("stuk stuks stukje stukjes piece pieces pcs", Unit.Piece);
        Add("snufje snufjes pinch pinches", Unit.Pinch);
        Add("cup cups", Unit.Millilitre, 1m, UsUnit.Cup);
        Add("oz ounce ounces", Unit.Gram, 1m, UsUnit.Ounce);
        Add("lb lbs pound pounds", Unit.Gram, 1m, UsUnit.Pound);
        Add("stick sticks", Unit.Gram, 1m, UsUnit.StickOfButter);
        Add("pt pint pints", Unit.Millilitre, 1m, UsUnit.Pint);
        Add("qt quart quarts", Unit.Millilitre, 1m, UsUnit.Quart);
        Add("gal gallon gallons", Unit.Millilitre, 1m, UsUnit.Gallon);
        return words;
    }
}
