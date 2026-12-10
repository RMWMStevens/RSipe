namespace RSipe.Lib.Food;

/// <summary>What one stored food rule says.</summary>
/// <remarks>The database stores it as a number, so a value keeps its number for good: add new ones at the end.</remarks>
public enum FoodRuleKind
{
    /// <summary>Avoid one catalogue ingredient.</summary>
    AvoidIngredient = 1,

    /// <summary>Don't like one catalogue ingredient.</summary>
    DislikeIngredient = 2,

    /// <summary>Avoid one of the 14 allergens.</summary>
    AvoidAllergen = 3,
}
