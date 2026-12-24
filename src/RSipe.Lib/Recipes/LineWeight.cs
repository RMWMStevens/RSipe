namespace RSipe.Lib.Recipes;

/// <summary>
/// Works out how many grams an ingredient line weighs, for the nutrition block. Docs: docs/features/nutrition.md.
/// </summary>
public static class LineWeight
{
    /// <summary>The millilitres in a tablespoon.</summary>
    public const decimal TablespoonMl = 15m;

    /// <summary>The millilitres in a teaspoon.</summary>
    public const decimal TeaspoonMl = 5m;

    /// <summary>The grams of a pinch, for every ingredient.</summary>
    public const decimal PinchGrams = 0.5m;

    /// <summary>The millilitres of a US cup, the cup that <see cref="IngredientNutrition.GramsPerCup"/> counts in.</summary>
    public const decimal CupMl = 236.6m;

    /// <summary>
    /// Returns the grams of the line as written, or <see langword="null"/> when they are not known: the line has no amount (or
    /// zero), the ingredient has no nutrition data, or it is counted in pieces (or has no unit) and has no grams per piece.
    /// Grams and kilograms are as they are; millilitres, litres, tablespoons and teaspoons go through the density (the grams
    /// per cup over <see cref="CupMl"/>, else 1 g/ml); a pinch is <see cref="PinchGrams"/>.
    /// </summary>
    public static decimal? Grams(RecipeIngredientLine line)
    {
        if (line.Amount is not { } amount || amount <= 0 || line.Ingredient.Nutrition is not { } nutrition)
            return null;

        return line.Unit switch
        {
            Unit.Gram => amount,
            Unit.Kilogram => amount * 1000m,
            Unit.Millilitre => amount * Density(nutrition),
            Unit.Litre => amount * 1000m * Density(nutrition),
            Unit.Tablespoon => amount * TablespoonMl * Density(nutrition),
            Unit.Teaspoon => amount * TeaspoonMl * Density(nutrition),
            Unit.Pinch => amount * PinchGrams,
            Unit.Piece or Unit.None => nutrition.GramsPerPiece is { } piece ? amount * piece : null,
            _ => null,
        };
    }

    private static decimal Density(IngredientNutrition nutrition) =>
        nutrition.GramsPerCup is { } cup ? cup / CupMl : 1m;

    /// <summary>
    /// Returns the grams of <paramref name="amount"/> in <paramref name="unit"/>, or <see langword="null"/> when they
    /// are not known: the amount is zero or less, the ingredient has no nutrition data, or it is counted in pieces
    /// (or has no unit) and has no grams per piece. The At home list compares amounts through this overload
    /// (docs/features/at-home.md).
    /// </summary>
    public static decimal? Grams(Unit unit, decimal amount, IngredientNutrition? nutrition)
    {
        if (amount <= 0 || nutrition is null)
            return null;

        return unit switch
        {
            Unit.Gram => amount,
            Unit.Kilogram => amount * 1000m,
            Unit.Millilitre => amount * Density(nutrition),
            Unit.Litre => amount * 1000m * Density(nutrition),
            Unit.Tablespoon => amount * TablespoonMl * Density(nutrition),
            Unit.Teaspoon => amount * TeaspoonMl * Density(nutrition),
            Unit.Pinch => amount * PinchGrams,
            Unit.Piece or Unit.None => nutrition.GramsPerPiece is { } piece ? amount * piece : null,
            _ => null,
        };
    }
}
