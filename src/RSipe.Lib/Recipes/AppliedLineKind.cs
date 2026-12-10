namespace RSipe.Lib.Recipes;

/// <summary>How an ingredient line of a variation came to be.</summary>
public enum AppliedLineKind
{
    /// <summary>A line of the recipe, as the author wrote it.</summary>
    Base,

    /// <summary>A line that takes the place of a base line: <see cref="AppliedLine.InsteadOf"/> is the ingredient it replaces.</summary>
    Replaced,

    /// <summary>A line the variation adds.</summary>
    Added,
}
