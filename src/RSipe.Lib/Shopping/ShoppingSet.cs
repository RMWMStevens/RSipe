namespace RSipe.Lib.Shopping;

/// <summary>What <see cref="ShoppingList.Set(ShoppingPick)"/> did.</summary>
public enum ShoppingSet
{
    /// <summary>The recipe was not on the list: it is now.</summary>
    Added,

    /// <summary>The recipe was on the list with other servings, variation or swaps state: the new ones replace them.</summary>
    Changed,

    /// <summary>The recipe was on the list like this already.</summary>
    Same,

    /// <summary>The list holds <see cref="ShoppingList.Max"/> recipes: nothing changed.</summary>
    Full,
}
