namespace RSipe.Client.Components;

/// <summary>The shapes <see cref="Loading"/> draws.</summary>
public enum LoadingShape
{
    /// <summary>A title and a few lines: a page that has no known layout.</summary>
    Page,

    /// <summary>The row of the Variation picker, Start and Cooked, the left column and the steps: the rest of the recipe page under its tiles.</summary>
    Recipe,

    /// <summary>Recipe cards: the start screen and the Find page.</summary>
    Cards,

    /// <summary>Three lines: a section of a page.</summary>
    Lines,
}
