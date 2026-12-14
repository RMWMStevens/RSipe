using RSipe.Lib.Ingredients;

namespace RSipe.Lib.Recipes;

/// <summary>
/// The line icons of the diets and allergens, as SVG path data for a 24 by 24 box drawn with a 2 unit
/// round stroke, no fill. They live here once: the app draws them in a component and the shared page
/// writes them as text, so both show the same picture. Docs: docs/features/diet-and-allergen-icons.md.
/// </summary>
public static class LabelIcons
{
    private const string Leaf = "M5 19C5 10 10 5 20 4c0 10-5 15-14 15zM5 19l8-8";
    private const string Fish = "M2 12c3-4 7-6 11-4 2 1 3 2 4 4-1 2-2 3-4 4-4 2-8 0-11-4zM17 12l5-4v8zM7 11h.01";

    /// <summary>The path data of a diet's icon: a leaf for vegan and vegetarian, a fish, a drumstick.</summary>
    public static string Diet(DietLevel diet) => diet switch
    {
        DietLevel.Vegan or DietLevel.Vegetarian => Leaf,
        DietLevel.Fish => Fish,
        DietLevel.Meat => "M4 11c0-4 3-7 8-7 5 0 8 2 8 6 0 5-4 10-9 10-4 0-7-4-7-9zM14 11a2 2 0 1 1-4 0 2 2 0 0 1 4 0z",
        _ => throw new ArgumentOutOfRangeException(nameof(diet), diet, "A diet without an icon."),
    };

    /// <summary>The path data of one allergen's icon. <paramref name="allergen"/> is a single flag.</summary>
    public static string Allergen(Allergens allergen) => allergen switch
    {
        Allergens.Gluten => "M12 21V9M12 9c-2-1-3-3-3-5 2 0 3 2 3 5zM12 9c2-1 3-3 3-5-2 0-3 2-3 5zM12 15c-2-1-3-3-3-5M12 15c2-1 3-3 3-5",
        Allergens.Crustaceans => "M6 15a6 4 0 0 1 12 0v1a6 3 0 0 1-12 0zM6 13L3 9V4l3 3M18 13l3-4V4l-3 3M7 19l-2 2M12 19.5V22M17 19l2 2",
        Allergens.Eggs => "M12 3c-4 0-7 6-7 11a7 7 0 0 0 14 0c0-5-3-11-7-11z",
        Allergens.Fish => Fish,
        Allergens.Peanuts => "M7 8a4 4 0 0 0 0 8c2 0 3-1 5-1s3 1 5 1a4 4 0 0 0 0-8c-2 0-3 1-5 1S9 8 7 8zM7.5 12h.01M16.5 12h.01",
        Allergens.Soybeans => "M4 20C3 10 10 3 20 4c1 10-6 17-16 16zM9 15h.01M12 12h.01M15 9h.01",
        Allergens.Milk => "M7 3h10l1 5H6zM6 8v12a1 1 0 0 0 1 1h10a1 1 0 0 0 1-1V8M10 13h4",
        Allergens.Nuts => "M12 3v3M6 10a6 3 0 0 1 12 0zM7 10c0 6 2 11 5 11s5-5 5-11",
        Allergens.Celery => "M12 21V10M12 21C8 18 7 12 8 7M12 21c4-3 5-9 4-14M8 7c-1-1-1-3 1-3 1 0 2 1 2 3M16 7c1-1 1-3-1-3-1 0-2 1-2 3M12 10c-1-2-1-4 0-6 1 2 1 4 0 6",
        Allergens.Mustard => "M11 2h2v3h-2zM9 5h6l2 5v10a2 2 0 0 1-2 2H9a2 2 0 0 1-2-2V10zM9 13h6",
        Allergens.Sesame => "M8 3c3 1 4 4 2 7-3-1-4-4-2-7zM16 8c3 1 4 4 2 7-3-1-4-4-2-7zM6 14c3 1 4 4 2 7-3-1-4-4-2-7z",
        Allergens.Sulphites => "M7 3h10c0 5-1 8-5 9-4-1-5-4-5-9zM12 12v9M8 21h8M7.5 7h9",
        Allergens.Lupin => "M12 21V8M12 3a2 2 0 0 1 0 5M9 12c-2 0-3-1-3-3 2 0 3 1 3 3zM15 12c2 0 3-1 3-3-2 0-3 1-3 3zM9 17c-2 0-3-1-3-3 2 0 3 1 3 3zM15 17c2 0 3-1 3-3-2 0-3 1-3 3z",
        Allergens.Molluscs => "M12 21L3 11a10 8 0 0 1 18 0zM12 21V6M12 21L7 8M12 21l5-13",
        _ => throw new ArgumentOutOfRangeException(nameof(allergen), allergen, "An allergen without an icon: one flag only."),
    };
}
