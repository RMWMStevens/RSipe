namespace RSipe.Lib.Ingredients;

/// <summary>The supermarket sections, in their default order. Each user can reorder them later.</summary>
/// <remarks>The database stores it as a number, so a value keeps its number for good: add new ones at the end.</remarks>
public enum SupermarketSection
{
    VegetablesFruit = 1,
    MeatFishVegetarian = 2,
    CheeseColdCuts = 3,
    DairyEggs = 4,
    BreadBakery = 5,
    BreakfastSpreads = 6,
    PastaRiceWorld = 7,
    SoupsSaucesHerbsOil = 8,
    TinsJars = 9,
    Baking = 10,
    Frozen = 11,
    Drinks = 12,
    Snacks = 13,
    Other = 14,
}
