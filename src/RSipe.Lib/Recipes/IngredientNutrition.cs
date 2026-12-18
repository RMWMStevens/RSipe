namespace RSipe.Lib.Recipes;

/// <summary>
/// What a recipe needs to work out the nutrition of an ingredient: its NEVO values per 100 g, as NEVO states them, and
/// RSipe's own data that turns an amount into grams. Docs: docs/features/nutrition.md.
/// </summary>
/// <param name="Kcal">Energy in kcal per 100 g.</param>
/// <param name="Protein">Protein in g per 100 g.</param>
/// <param name="Carbohydrate">Available carbohydrate in g per 100 g.</param>
/// <param name="Fat">Fat in g per 100 g.</param>
/// <param name="GramsPerPiece">The grams of one piece, or <c>null</c> when it is not known: a count unit can't be weighed then.</param>
/// <param name="GramsPerCup">The grams in one US cup, or <c>null</c> for a liquid or an unknown ingredient: a spoon or a litre of it weighs as water then.</param>
public sealed record IngredientNutrition(
    decimal Kcal,
    decimal Protein,
    decimal Carbohydrate,
    decimal Fat,
    decimal? GramsPerPiece = null,
    int? GramsPerCup = null);
