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

    /// <summary>A name that another variation of the recipe has, or a line that the variation already changes, or a base step that two of its steps replace.</summary>
    NotUnique,

    /// <summary>A variation to publish with no change and no step.</summary>
    NeedsChange,

    /// <summary>A link in a text that may not hold one.</summary>
    LinkInText,

    /// <summary>An email address in a text.</summary>
    EmailInText,

    /// <summary>A phone number in a text.</summary>
    PhoneInText,

    /// <summary>A recipe (or a contributed variation) whose save body is over <see cref="RecipeRules.BodyMax"/> bytes.</summary>
    TooBig,

    /// <summary>A gap (<see cref="Text.Gaps.HasGap"/>): three or more dots in a row, or the ellipsis character. A draft may keep it; publishing may not, and no new ingredient name may hold one.</summary>
    HasGap,
}
