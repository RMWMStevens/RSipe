namespace RSipe.Lib.Ingredients;

/// <summary>
/// The note a member sees once on a recipe: the admin swapped <see cref="Was"/> for <see cref="Now"/> in it.
/// <see cref="VariationId"/> is the id of the member's contributed variation (<c>ContributedVariation.Id</c>, the id in the
/// address of its edit page) when the note is about that variation, else empty.
/// </summary>
public sealed record IngredientReplaced(string Was, string Now, int? VariationId);
