using System.Net.Http.Headers;
using RSipe.Lib;
using RSipe.Lib.Photos;
using RSipe.Lib.Recipes;
using RSipe.Lib.Tests.Photos;

namespace RSipe.App.Tests.Support;

/// <summary>The steps the photo tests share: a synthetic upload, and the photo calls.</summary>
public static class PhotoKit
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static byte[] Large(int width = 1600, int height = 1200) => JpegKit.Make(width, height, scanBytes: 3000);

    public static byte[] Small(int width = 320, int height = 240) => JpegKit.Make(width, height, scanBytes: 500);

    /// <summary>An upload body: the large and the small version.</summary>
    public static byte[] Body() => PhotoBundle.Pack(Large(), Small());

    public static Task<HttpResponseMessage> PutPhotoAsync(
        this HttpClient client, int recipeId, PhotoKind kind, byte[]? body = null, string contentType = PhotoLimits.BundleType) =>
        client.PutAsync(PhotoPaths.Upload(recipeId, kind), Content(body ?? Body(), contentType), Token);

    public static Task<HttpResponseMessage> PutPhotoAsync(this HttpClient client, string path, byte[]? body = null) =>
        client.PutAsync(path, Content(body ?? Body(), PhotoLimits.BundleType), Token);

    public static Task<HttpResponseMessage> RemovePhotoAsync(this HttpClient client, int recipeId, PhotoKind kind) =>
        client.DeleteAsync(new Uri(PhotoPaths.Upload(recipeId, kind), UriKind.Relative), Token);

    public static Task<HttpResponseMessage> GetPhotoAsync(this HttpClient client, int recipeId, string name, bool small = false) =>
        client.GetAsync(new Uri(PhotoPaths.Image(recipeId, name, small), UriKind.Relative), Token);

    /// <summary>Adds a photo, which must be accepted, and returns it.</summary>
    public static async Task<PhotoInfo> AddPhotoAsync(this HttpClient client, int recipeId, PhotoKind kind = PhotoKind.Dish, byte[]? body = null)
    {
        var response = await client.PutPhotoAsync(recipeId, kind, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.PhotoInfo, Token))!;
    }

    public static async Task<RecipeDetails> GetRecipeAsync(this HttpClient client, int recipeId) =>
        (await client.GetFromJsonAsync(RecipePaths.Recipe(recipeId), RSipeJsonContext.Default.RecipeDetails, Token))!;

    /// <summary>The satay recipe as a product recipe, which can have a box photo.</summary>
    public static RecipeSave Product() =>
        ShareKit.Satay() with { SourceKind = SourceKind.Product, SourceBrand = "Knorr", SourceName = "Satay mix", SourceLink = null };

    private static ByteArrayContent Content(byte[] body, string contentType)
    {
        var content = new ByteArrayContent(body);
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return content;
    }
}
