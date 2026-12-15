namespace RSipe.Lib.Products;

/// <summary>The addresses of Open Food Facts that a page links to for the credit its licenses ask for. A link only: no page sends anything to them.</summary>
public static class OpenFoodFactsLinks
{
    /// <summary>The site's home page.</summary>
    public const string Home = "https://world.openfoodfacts.org";

    /// <summary>The page of a product there. <paramref name="barcode"/> is in the stored form (digits only).</summary>
    public static string Product(string barcode) => $"{Home}/product/{barcode}";
}
