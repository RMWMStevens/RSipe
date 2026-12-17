namespace RSipe.Lib.Recipes;

/// <summary>Whose recipes the start screen shows. The member's pick is kept on the device.</summary>
public enum RecipeOwner
{
    /// <summary>Every recipe of the start screen. The default.</summary>
    All,

    /// <summary>The recipes the member wrote, drafts too.</summary>
    Mine,

    /// <summary>The rest of the start screen: the recipes of other members that the member pinned or added, and the published ones of their groupmates.</summary>
    Others,
}
