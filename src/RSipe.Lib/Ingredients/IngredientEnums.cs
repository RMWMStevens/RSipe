namespace RSipe.Lib.Ingredients;

// The database stores these as numbers, so a value keeps its number for good: add new ones at the end.

/// <summary>
/// The strictest diet an ingredient fits. A recipe is as strict as its least strict ingredient.
/// </summary>
public enum DietLevel
{
    Vegan = 1,
    Vegetarian = 2,
    Fish = 3,
    Meat = 4,
}

/// <summary>
/// The 14 allergens of Regulation (EU) No 1169/2011, Annex II. <see cref="None"/> means the
/// ingredient has none of them; an unknown set is stored as empty, not as <see cref="None"/>.
/// </summary>
[Flags]
public enum Allergens
{
    None = 0,
    Gluten = 1,
    Crustaceans = 2,
    Eggs = 4,
    Fish = 8,
    Peanuts = 16,
    Soybeans = 32,
    Milk = 64,
    Nuts = 128,
    Celery = 256,
    Mustard = 512,
    Sesame = 1024,
    Sulphites = 2048,
    Lupin = 4096,
    Molluscs = 8192,
}

/// <summary>The supermarket sections, in their default order. Each user can reorder them later.</summary>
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
