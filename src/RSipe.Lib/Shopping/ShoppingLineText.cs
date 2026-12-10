using System.Globalization;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Shopping;

/// <summary>
/// The text of a shopping list line: "3 onions + 100 g", "500 g chicken breast", or the name alone for
/// an ingredient with no amount. The screen's rows, the breakdown and the export all use it.
/// </summary>
/// <remarks>
/// The name follows the first amount, and a count comes first, so "1 onion + 100 g" reads as the plan
/// wrote it. The name is plural when the first amount asks for it (<see cref="IngredientText.Name"/>).
/// Grams show as kilograms from 1000 g, and millilitres as litres from 1000 ml, rounded to 2 decimals.
/// </remarks>
public static class ShoppingLineText
{
    private const string Joiner = " + ";

    /// <param name="ingredient">The ingredient.</param>
    /// <param name="amounts">Its amounts, as <see cref="ShoppingSum"/> gives them.</param>
    /// <param name="language">"nl" or "en": the language of the name.</param>
    /// <param name="culture">The culture of the numbers.</param>
    /// <param name="unitAfter">The word after a number for a unit and an amount: "g", "kg", "el"; empty for a count.</param>
    public static string Of(
        IngredientName ingredient,
        IReadOnlyList<ShoppingAmount> amounts,
        string language,
        CultureInfo culture,
        Func<Unit, decimal, string> unitAfter)
    {
        if (amounts.Count == 0)
            return IngredientText.Name(ingredient, null, Unit.None, language);

        var shown = amounts.Select(Shown).ToList();
        var texts = shown.Select(amount => AmountOf(amount, culture, unitAfter)).ToList();
        var name = IngredientText.Name(ingredient, shown[0].Value, shown[0].Unit, language);
        texts[0] += " " + name;
        return string.Join(Joiner, texts);
    }

    /// <summary>The export: one line per item in the order given, with no headings, no bullets and no notes.</summary>
    public static string Export(
        IEnumerable<ShoppingLine> lines,
        string language,
        CultureInfo culture,
        Func<Unit, decimal, string> unitAfter) =>
        string.Join('\n', lines.Select(line => Of(line.Ingredient, line.Amounts, language, culture, unitAfter)));

    // 1500 g is 1.5 kg.
    private static ShoppingAmount Shown(ShoppingAmount amount) => amount switch
    {
        { Unit: Unit.Gram, Value: >= 1000m } => new ShoppingAmount(Math.Round(amount.Value / 1000m, 2, MidpointRounding.AwayFromZero), Unit.Kilogram),
        { Unit: Unit.Millilitre, Value: >= 1000m } => new ShoppingAmount(Math.Round(amount.Value / 1000m, 2, MidpointRounding.AwayFromZero), Unit.Litre),
        _ => amount,
    };

    private static string AmountOf(ShoppingAmount amount, CultureInfo culture, Func<Unit, decimal, string> unitAfter)
    {
        var number = AmountText.Format(amount.Value, amount.Unit, culture);
        var after = unitAfter(amount.Unit, amount.Value);
        return after.Length == 0 ? number : $"{number} {after}";
    }
}
