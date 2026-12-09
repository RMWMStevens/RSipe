namespace RSipe.Lib.Recipes;

/// <summary>A rule a recipe breaks. The server sends its name; the client shows its own text for it.</summary>
public enum RecipeRule
{
    Required,
    TooLong,
    OutOfRange,
    NotANumber,
    ControlCharacters,
    UnknownValue,
    TooMany,
    LinkNotWeb,
    NeedsType,
    NeedsIngredient,
    NeedsStep,
    NeedsIngredientsInSteps,
}
