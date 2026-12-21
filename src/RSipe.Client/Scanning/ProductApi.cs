using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using RSipe.Client.Services;
using RSipe.Lib;
using RSipe.Lib.Photos;
using RSipe.Lib.Products;

namespace RSipe.Client.Scanning;

/// <summary>
/// Calls the product API: the box and its shared cooking time, and the box photo of a recipe. The browser never calls
/// Open Food Facts: the server does. Scoped like the HttpClient it uses.
/// </summary>
public sealed class ProductApi(HttpClient http, ILogger<ProductApi> logger, RecipeMemory memory, ApiStatus status)
{
    /// <summary>
    /// Asks for the box with this barcode (the stored form, digits only). Ok holds the details, which can say the box is unknown
    /// or that its details are not available; Invalid is a barcode the server does not accept; TooMany a limit; SignedOut a 401.
    /// </summary>
    public Task<ApiResult<ProductDetails>> GetAsync(string barcode) =>
        ApiCall.SendAsync(
            () => http.GetAsync(ProductPaths.Product(barcode)),
            RSipeJsonContext.Default.ProductDetails,
            _ => Task.FromResult(new ApiResult<ProductDetails>(ApiOutcome.Invalid, default, [])),
            logger, status);

    /// <summary>Sets or changes the box's shared cooking time. <paramref name="name"/> is kept for a box that Open Food Facts does not know.</summary>
    public Task<ApiResult<bool>> SetTimeAsync(string barcode, int minutes, string? name) =>
        ApiCall.SendAsync<bool>(
            () => http.PutAsync(ProductPaths.CookingTime(barcode), JsonContent.Create(new ProductTimeSave(minutes, name), RSipeJsonContext.Default.ProductTimeSave)),
            typeInfo: null,
            _ => Task.FromResult(new ApiResult<bool>(ApiOutcome.Invalid, default, [])),
            logger, status);

    /// <summary>
    /// Asks the server to take the box photo of this saved recipe from Open Food Facts. NotFound: the box has no photo there, or
    /// the details are not available. Done also drops the recipe from memory, as every call that changes a recipe does.
    /// </summary>
    public async Task<ApiResult<PhotoInfo>> BoxPhotoAsync(int recipeId)
    {
        try
        {
            return await ApiCall.SendAsync(
                () => http.PostAsync(PhotoPaths.BoxFromProduct(recipeId), content: null),
                RSipeJsonContext.Default.PhotoInfo,
                _ => Task.FromResult(new ApiResult<PhotoInfo>(ApiOutcome.Invalid, default, [])),
                logger, status);
        }
        finally
        {
            memory.Drop(recipeId);
        }
    }
}
