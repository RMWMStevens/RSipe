namespace RSipe.Lib.Products;

/// <summary>The paths of the product API, for the server and the client.</summary>
public static class ProductPaths
{
    public const string Products = "/api/v1/products";

    /// <summary>The product with this barcode, its shared cooking time and its recipes (GET).</summary>
    public static string Product(string barcode) => $"{Products}/{barcode}";

    /// <summary>The shared cooking time of the product: set or change it (PUT).</summary>
    public static string CookingTime(string barcode) => $"{Products}/{barcode}/cooking-time";
}
