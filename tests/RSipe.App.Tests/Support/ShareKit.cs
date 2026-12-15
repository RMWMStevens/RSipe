using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using RSipe.Lib.Sharing;

namespace RSipe.App.Tests.Support;

/// <summary>The steps the share link tests share: a recipe to share, the share calls, and the code in a link.</summary>
public static class ShareKit
{
    public const string Cook = "Test cook";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>
    /// The satay recipe: one section, a website source with a link, both step layouts' groups, and all four
    /// ingredients named in a step, as publishing needs. The ingredients are in the seed list.
    /// </summary>
    public static RecipeSave Satay(string name = "Chicken satay with rice", SourceKind source = SourceKind.Website, string? description = "Sweet and spicy chicken with a quick peanut sauce.", string? language = null) => new(
        name,
        description,
        RecipeTypes.Dinner | RecipeTypes.Lunch,
        4,
        YieldUnit.People,
        40,
        StepLayout.PrepFirst,
        source,
        source == SourceKind.Own ? null : "Satay Corner",
        null,
        source == SourceKind.Own ? null : "https://example.com/satay",
        0,
        [
            new RecipeIngredientSave(600m, Unit.Gram, null, "chicken thigh", "en", null, "in cubes", false),
            new RecipeIngredientSave(3m, Unit.Tablespoon, null, "Ketjap manis", "nl", null, null, false),
            new RecipeIngredientSave(1m, Unit.Piece, null, "onion", "en", "For the sauce", "finely chopped", false),
            new RecipeIngredientSave(null, Unit.None, null, "salt", "en", "For the sauce", "to taste", false),
        ],
        [
            new RecipeStep("Mix the chicken thigh with the ketjap manis.", 15, true),
            new RecipeStep("Cook the rice with the onion and the salt.", 12, false),
        ],
        Language: language);

    /// <summary>Creates a recipe as <paramref name="client"/> and publishes it.</summary>
    public static async Task<RecipeDetails> CreatePublishedAsync(HttpClient client, RecipeSave? save = null)
    {
        var recipe = await CreateDraftAsync(client, save);
        var published = await client.PostAsync(RecipePaths.Publish(recipe.Id), content: null, Token);
        Assert.Equal(HttpStatusCode.OK, published.StatusCode);
        return (await published.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
    }

    public static async Task<RecipeDetails> CreateDraftAsync(HttpClient client, RecipeSave? save = null)
    {
        var response = await client.PostAsync(RecipePaths.Recipes, JsonContent.Create(save ?? Satay(), RSipeJsonContext.Default.RecipeSave), Token);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
    }

    public static Task<HttpResponseMessage> GetShareAsync(this HttpClient client, int recipeId) =>
        client.GetAsync(new Uri(SharePaths.Share(recipeId), UriKind.Relative), Token);

    public static Task<HttpResponseMessage> MakeShareAsync(this HttpClient client, int recipeId, bool showAuthor = true) =>
        client.PostAsync(SharePaths.Share(recipeId), JsonContent.Create(new ShareLinkRequest(showAuthor), RSipeJsonContext.Default.ShareLinkRequest), Token);

    public static Task<HttpResponseMessage> SetShowAuthorAsync(this HttpClient client, int recipeId, bool showAuthor) =>
        client.PutAsync(SharePaths.Share(recipeId), JsonContent.Create(new ShareLinkRequest(showAuthor), RSipeJsonContext.Default.ShareLinkRequest), Token);

    public static Task<HttpResponseMessage> RenewShareAsync(this HttpClient client, int recipeId) =>
        client.PostAsync(SharePaths.Renew(recipeId), content: null, Token);

    public static Task<HttpResponseMessage> StopShareAsync(this HttpClient client, int recipeId) =>
        client.DeleteAsync(new Uri(SharePaths.Share(recipeId), UriKind.Relative), Token);

    /// <summary>Makes the recipe's link and returns it.</summary>
    public static async Task<ShareLinkInfo> MakeLinkAsync(this HttpClient client, int recipeId, bool showAuthor = true)
    {
        var response = await client.MakeShareAsync(recipeId, showAuthor);
        Assert.True(response.IsSuccessStatusCode, $"Make answered {(int)response.StatusCode}");
        return await ReadLinkAsync(response);
    }

    public static async Task<ShareLinkInfo> ReadLinkAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.ShareLinkInfo, Token))!;

    /// <summary>Returns the code at the end of a share link.</summary>
    public static string CodeOf(ShareLinkInfo link) => link.Url[(link.Url.LastIndexOf('/') + 1)..];

    /// <summary>The path of a share link, for a client with its own base address.</summary>
    public static string PathOf(ShareLinkInfo link) => new Uri(link.Url).AbsolutePath;

    /// <summary>Returns a client without cookies or sign-in that asks for pages in <paramref name="language"/>.</summary>
    public static HttpClient Visitor(this AppFactory factory, string? language = null)
    {
        var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { HandleCookies = false });
        if (language is not null)
        {
            client.DefaultRequestHeaders.AcceptLanguage.Add(new StringWithQualityHeaderValue(language));
        }
        return client;
    }

    /// <summary>Returns the content of a meta tag with this <c>property</c> or <c>name</c>, HTML-decoded, or null.</summary>
    public static string? Meta(string html, string key)
    {
        var match = MetaTag(key).Match(html);
        return match.Success ? System.Net.WebUtility.HtmlDecode(match.Groups["content"].Value) : null;
    }

    private static Regex MetaTag(string key) =>
        new($@"<meta (?:property|name)=""{Regex.Escape(key)}"" content=""(?<content>[^""]*)"">", RegexOptions.CultureInvariant);
}
