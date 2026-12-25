using System.Globalization;
using RSipe.Lib.Offers;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Shopping;

/// <summary>
/// The text of a shopping list line: "3 onions + 100 g", "500 g chicken breast", or the name alone for
/// an ingredient with no amount. The screen's rows, the breakdown and the export all use it.
/// </summary>
/// <remarks>
/// The name follows the first amount, and a count comes first, so "1 onion + 100 g" reads as the plan
/// wrote it. The name is plural when the first amount asks for it (<see cref="IngredientText.Name"/>).
/// Grams show as kilograms from 1000 g, and millilitres as litres from 1000 ml (the amount text rounds to 2 decimals).
/// The packs to buy follow in brackets at the end of the line: "300 g butter (2 × 250 g)", "7 eggs (2 × 6)".
/// </remarks>
public static class ShoppingLineText
{
    private const string Joiner = " + ";

    /// <param name="ingredient">The ingredient.</param>
    /// <param name="amounts">Its amounts, as <see cref="ShoppingSum"/> gives them.</param>
    /// <param name="language">"nl" or "en": the language of the name.</param>
    /// <param name="amountText">The text of an amount and its unit, such as "4½ el"; the number alone for a count ("3").</param>
    /// <param name="packs">The packs to buy, as <see cref="ShoppingSum"/> gives them; the breakdown per recipe passes none.</param>
    public static string Of(
        IngredientName ingredient,
        IReadOnlyList<ShoppingAmount> amounts,
        string language,
        Func<decimal, Unit, string> amountText,
        ShoppingPacks? packs = null)
    {
        if (amounts.Count == 0)
            return IngredientText.Name(ingredient, null, Unit.None, language);

        var shown = amounts.Select(Shown).ToList();
        var texts = shown.Select(amount => amountText(amount.Value, amount.Unit)).ToList();
        var name = IngredientText.Name(ingredient, shown[0].Value, shown[0].Unit, language);
        texts[0] += " " + name;
        var line = string.Join(Joiner, texts);
        if (packs is null)
            return line;

        var size = Shown(new ShoppingAmount(packs.Size.Amount, packs.Size.Unit));
        return $"{line} ({packs.Count.ToString(CultureInfo.InvariantCulture)} × {amountText(size.Value, size.Unit)})";
    }

    /// <summary>Stands between a line and its store, on the screen and in the export.</summary>
    public const string StoreSeparator = " · ";

    /// <summary>
    /// The export: one line per item in the order given, with no headings, no bullets and no notes. A line with a store
    /// (<paramref name="storeOf"/>) ends in " · {store}".
    /// </summary>
    public static string Export(
        IEnumerable<ShoppingLine> lines, string language, Func<decimal, Unit, string> amountText, Func<ShoppingLine, string?>? storeOf = null) =>
        string.Join('\n', lines.Select(line =>
        {
            var text = Of(line.Ingredient, line.Amounts, language, amountText, line.Packs);
            return storeOf?.Invoke(line) is { } store ? text + StoreSeparator + store : text;
        }));

    /// <summary>
    /// The export grouped by store: per store a line with its name, then its items in the order given; the items without a
    /// store last, under <paramref name="anyStore"/>. Stores come in the order of <see cref="StoreChainList.All"/>, as on the
    /// offers page.
    /// </summary>
    public static string ExportByStore(
        IEnumerable<ShoppingLine> lines, string language, Func<decimal, Unit, string> amountText, Func<ShoppingLine, string?> storeOf, string anyStore) =>
        string.Join('\n', lines
            .GroupBy(storeOf)
            .OrderBy(group => Place(group.Key))
            .SelectMany(group => group
                .Select(line => Of(line.Ingredient, line.Amounts, language, amountText, line.Packs))
                .Prepend(group.Key ?? anyStore)));

    // A chain the list does not know goes after the others, and no store last.
    private static int Place(string? store)
    {
        if (store is null)
            return int.MaxValue;

        var index = Array.FindIndex(StoreChainList.All, chain => chain.Name == store);
        return index < 0 ? StoreChainList.All.Length : index;
    }

    /// <summary>The value of <paramref name="amount"/> as its text shows it, in its own unit: 1004 g shows as "1 kg", so 1000.</summary>
    internal static decimal Rounded(ShoppingAmount amount)
    {
        var shown = Shown(amount);
        var rounded = Math.Round(shown.Value, 2, MidpointRounding.AwayFromZero);
        return shown.Unit == amount.Unit ? rounded : rounded * 1000m;
    }

    // 1500 g is 1.5 kg. The amount text rounds the number to 2 decimals.
    private static ShoppingAmount Shown(ShoppingAmount amount) => amount switch
    {
        { Unit: Unit.Gram, Value: >= 1000m } => new ShoppingAmount(amount.Value / 1000m, Unit.Kilogram),
        { Unit: Unit.Millilitre, Value: >= 1000m } => new ShoppingAmount(amount.Value / 1000m, Unit.Litre),
        _ => amount,
    };
}
