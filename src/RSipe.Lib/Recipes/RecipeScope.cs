namespace RSipe.Lib.Recipes;

/// <summary>Which recipes a <see cref="RecipeQuery"/> starts from, before its search text and filters.</summary>
public enum RecipeScope
{
    /// <summary>Every recipe the caller may see: published ones and their own drafts. What an app from before the start screen changed asks for.</summary>
    All,

    /// <summary>The start screen: the caller's own recipes, drafts included, and the recipes they pinned.</summary>
    Home,

    /// <summary>The Find page: the published recipes of other members.</summary>
    Others,
}
