namespace RSipe.Lib.Recipes;

/// <summary>What a member sends to save their rating of a recipe.</summary>
/// <param name="WouldMakeAgain">The stars of the row that is the recipe's one number, 1 to 5. Needed; the other rows may stay empty.</param>
/// <param name="ContributedVariationId">The picked contributed variation, by its id, or <see langword="null"/> for the original or an author's variation.</param>
/// <param name="AuthorVariationName">The picked variation of the author, by its name, or <see langword="null"/> for the original or a contributed one. A name, not an id: the author's save makes the variations anew.</param>
public sealed record RecipeRatingSave(
    int? WouldMakeAgain,
    int? Taste = null,
    int? TimeRight = null,
    int? Ease = null,
    int? ContributedVariationId = null,
    string? AuthorVariationName = null);
