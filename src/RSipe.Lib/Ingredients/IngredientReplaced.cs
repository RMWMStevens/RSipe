namespace RSipe.Lib.Ingredients;

/// <summary>
/// The note a member sees once on a recipe: the admin swapped <see cref="Was"/> for <see cref="Now"/> in it.
/// <see cref="VariationId"/> is the number of the member's contributed variation when the note is about that variation
/// (as <c>ContributedVariation.Id</c> reads it), else empty.
/// </summary>
public sealed record IngredientReplaced(string Was, string Now, int? VariationId);
