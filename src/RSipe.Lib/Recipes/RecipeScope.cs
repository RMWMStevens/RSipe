namespace RSipe.Lib.Recipes;

/// <summary>Which recipes a <see cref="RecipeQuery"/> starts from, before its search text and filters.</summary>
public enum RecipeScope
{
    /// <summary>Every recipe the caller may see: published ones and their own drafts. What an app from before the start screen changed asks for.</summary>
    All,

    /// <summary>The start screen: the caller's own recipes (drafts included), the ones they pinned or added and the published ones of members who share a group with them.</summary>
    Home,

    /// <summary>The Find page: the published recipes of members who share no group with the caller.</summary>
    Others,
}
