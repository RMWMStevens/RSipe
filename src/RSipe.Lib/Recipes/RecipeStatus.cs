namespace RSipe.Lib.Recipes;

/// <summary>The "Status" filter of a <see cref="RecipeQuery"/>. A draft is only ever its author's, so <see cref="Draft"/> gives the caller's own drafts.</summary>
public enum RecipeStatus
{
    /// <summary>Published recipes and drafts. No filter.</summary>
    Any,

    Published,

    Draft,
}
