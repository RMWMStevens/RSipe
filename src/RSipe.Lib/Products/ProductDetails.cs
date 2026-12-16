namespace RSipe.Lib.Products;

/// <summary>
/// What the product page shows for a barcode. <see cref="Found"/> is true when Open Food Facts knows the box; then
/// <see cref="Name"/>, <see cref="Brand"/> and <see cref="Allergens"/> come from it (RSipe has not checked the allergens).
/// <see cref="DetailsUnavailable"/> is true when Open Food Facts could not be asked: the shared cooking time and the recipes are still there.
/// <see cref="StoredName"/> is the name a member typed with the cooking time, for a box Open Food Facts does not know.
/// <see cref="HasPhoto"/> is true when Open Food Facts has a front photo for the box.
/// </summary>
public sealed record ProductDetails(
    string Barcode,
    bool Found,
    bool DetailsUnavailable,
    string? Name,
    string? Brand,
    IReadOnlyList<string> Allergens,
    bool HasPhoto,
    int? CookingMinutes,
    string? StoredName,
    IReadOnlyList<ProductRecipe> Recipes);

/// <summary>A recipe of the box: a published one, or the caller's own draft.</summary>
public sealed record ProductRecipe(int Id, string Name, bool IsDraft);

/// <summary>The body of a cooking time change: the minutes, and for a box Open Food Facts does not know, the name the member typed.</summary>
public sealed record ProductTimeSave(int Minutes, string? Name);
