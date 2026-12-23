namespace RSipe.App.Recipes;

/// <summary>How a recipe action ended. The endpoints turn it into a status code.</summary>
public enum RecipeOutcome
{
    Ok,
    Created,
    /// <summary>No such recipe, or someone else's draft.</summary>
    NotFound,
    /// <summary>The caller is not the author.</summary>
    NotAuthor,
    /// <summary>
    /// The caller may not do this to a contributed variation: the recipe's author adds none, only its creator or the
    /// admin saves one, and only they and the recipe's author remove one.
    /// </summary>
    NotAllowed,
    /// <summary>The save is based on an older version, or another save came first.</summary>
    Stale,
    /// <summary>The recipe breaks rules; the result lists them.</summary>
    Invalid,
    /// <summary>The caller added too many in the last 24 hours; the result says how long to wait.</summary>
    TooMany,
}
