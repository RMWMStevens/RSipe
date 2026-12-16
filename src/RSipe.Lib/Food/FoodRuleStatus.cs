namespace RSipe.Lib.Food;

/// <summary>What the food rules say about one ingredient line.</summary>
public enum FoodRuleStatus
{
    /// <summary>The rules say nothing about it.</summary>
    Fits,

    /// <summary>The ingredient breaks an avoid rule or the diet: leave it out.</summary>
    Avoid,

    /// <summary>The catalogue has no labels to check an allergen rule or the diet against.</summary>
    Check,

    /// <summary>The member, or another person eating, does not like it. A quiet note, no warning.</summary>
    Dislike,
}
