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
    /// <param name="amountText">The text of an amount and its unit, such as "4½ el" (empty for a count the name carries).</param>
    public static string Of(
        IngredientName ingredient,
        IReadOnlyList<ShoppingAmount> amounts,
        string language,
        Func<decimal, Unit, string> amountText)
    {
        if (amounts.Count == 0)
            return IngredientText.Name(ingredient, null, Unit.None, language);

        var shown = amounts.Select(Shown).ToList();
        var texts = shown.Select(amount => amountText(amount.Value, amount.Unit)).ToList();
        var name = IngredientText.Name(ingredient, shown[0].Value, shown[0].Unit, language);
        texts[0] += " " + name;
        return string.Join(Joiner, texts);
    }

    /// <summary>The export: one line per item in the order given, with no headings, no bullets and no notes.</summary>
    public static string Export(IEnumerable<ShoppingLine> lines, string language, Func<decimal, Unit, string> amountText) =>
        string.Join('\n', lines.Select(line => Of(line.Ingredient, line.Amounts, language, amountText)));

    // 1500 g is 1.5 kg.
    private static ShoppingAmount Shown(ShoppingAmount amount) => amount switch
    {
        { Unit: Unit.Gram, Value: >= 1000m } => new ShoppingAmount(Math.Round(amount.Value / 1000m, 2, MidpointRounding.AwayFromZero), Unit.Kilogram),
        { Unit: Unit.Millilitre, Value: >= 1000m } => new ShoppingAmount(Math.Round(amount.Value / 1000m, 2, MidpointRounding.AwayFromZero), Unit.Litre),
        _ => amount,
    };
}
