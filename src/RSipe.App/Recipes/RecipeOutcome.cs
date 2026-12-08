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
    /// <summary>The save is based on an older version, or another save came first.</summary>
    Stale,
    /// <summary>The recipe breaks rules; the result lists them.</summary>
    Invalid,
}
