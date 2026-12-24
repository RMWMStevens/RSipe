using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Offers;

/// <summary>
/// Whether a recipe line counts as a main ingredient for the offers: not a staple, not a section of herbs and
/// sauces, baking, snacks, spreads, drinks or "other", not a line in tablespoons, teaspoons or pinches or without
/// an amount, and not a line known to weigh under 50 g. A piece whose weight is unknown counts as heavy.
/// </summary>
public static class MainIngredient
{
    private const decimal GramsMin = 50;

    private static readonly SupermarketSection[] NotMain =
    [
        SupermarketSection.SoupsSaucesHerbsOil,
        SupermarketSection.Baking,
        SupermarketSection.Snacks,
        SupermarketSection.BreakfastSpreads,
        SupermarketSection.Drinks,
        SupermarketSection.Other,
    ];

    public static bool IsMain(OfferIngredient ingredient, decimal? amount, Unit unit)
    {
        if (amount is null or <= 0)
        {
            return false;
        }

        if (unit is Unit.None or Unit.Tablespoon or Unit.Teaspoon or Unit.Pinch)
        {
            return false;
        }

        if (ingredient.IsStaple || ingredient.Section is not { } section || NotMain.Contains(section))
        {
            return false;
        }

        var grams = unit switch
        {
            Unit.Gram => amount.Value,
            Unit.Kilogram => amount.Value * 1000,
            Unit.Millilitre => amount.Value,
            Unit.Litre => amount.Value * 1000,
            Unit.Piece => amount.Value * (ingredient.GramsPerPiece ?? 1000),
            _ => 0,
        };
        return grams >= GramsMin;
    }
}
