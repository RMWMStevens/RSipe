namespace RSipe.Lib.Shopping;

/// <summary>What <see cref="ShoppingList.Set"/> did.</summary>
public enum ShoppingSet
{
    /// <summary>The recipe was not on the list: it is now.</summary>
    Added,

    /// <summary>The recipe was on the list at other servings: they are the new ones.</summary>
    Changed,

    /// <summary>The recipe was on the list at these servings already.</summary>
    Same,

    /// <summary>The list holds <see cref="ShoppingList.Max"/> recipes: nothing changed.</summary>
    Full,
}
