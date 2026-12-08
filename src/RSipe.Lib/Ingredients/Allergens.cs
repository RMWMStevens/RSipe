namespace RSipe.Lib.Ingredients;

/// <summary>
/// The 14 allergens of Regulation (EU) No 1169/2011, Annex II. <see cref="None"/> means the
/// ingredient has none of them; an unknown set is stored as empty, not as <see cref="None"/>.
/// </summary>
/// <remarks>The database stores the flags as one number, so a value keeps its bit for good.</remarks>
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
