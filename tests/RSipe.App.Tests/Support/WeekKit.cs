using System.Net.Http.Json;
using RSipe.Lib;
using RSipe.Lib.Groups;
using RSipe.Lib.Recipes;
using RSipe.Lib.Week;

namespace RSipe.App.Tests.Support;

/// <summary>The week plan calls and the sample meals that the week plan API tests share.</summary>
internal static class WeekKit
{
    // The test clock stands at 8 December 2026.
    public static readonly DateOnly Today = new(2026, 12, 8);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>A meal of one day for 4 people, cooked today. A null group is the caller's "Only me" plan.</summary>
    public static WeekMealRequest Request(int? group, int recipe, DateOnly? day = null, int days = 1, int people = 4, decimal servings = 4, params int[] frozen) =>
        new(group, recipe, day ?? Today, days, people, servings, frozen);

    public static Task<HttpResponseMessage> PostAsync(HttpClient client, WeekMealRequest request) =>
        client.PostAsJsonAsync(WeekPaths.Meals, request, RSipeJsonContext.Default.WeekMealRequest, Token);

    public static Task<HttpResponseMessage> PutAsync(HttpClient client, int id, WeekMealRequest request) =>
        client.PutAsJsonAsync(WeekPaths.Meal(id), request, RSipeJsonContext.Default.WeekMealRequest, Token);

    /// <summary>Puts a meal on a plan, and expects it to work.</summary>
    public static async Task<WeekMeal> AddAsync(HttpClient client, WeekMealRequest request)
    {
        var response = await PostAsync(client, request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.WeekMeal, Token))!;
    }

    /// <summary>The meals of a plan that cover a day from <paramref name="from"/> to <paramref name="to"/> (7 days from today by default).</summary>
    public static async Task<WeekMeal[]> ListAsync(HttpClient client, int? group, DateOnly? from = null, DateOnly? to = null) =>
        (await client.GetFromJsonAsync(WeekPaths.Range(group, from ?? Today, to ?? (from ?? Today).AddDays(6)), RSipeJsonContext.Default.WeekMealArray, Token))!;

    public static async Task<int> CreateGroupAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync(GroupPaths.Groups, new GroupRequest(name), RSipeJsonContext.Default.GroupRequest, Token);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.GroupSummary, Token))!.Id;
    }

    /// <summary>Creates and publishes the satay recipe of <see cref="RecipeApiKit"/>.</summary>
    public static async Task<RecipeDetails> PublishedRecipeAsync(HttpClient author)
    {
        var recipe = await RecipeApiKit.CreateAsync(author, RecipeApiKit.Satay());
        Assert.Equal(HttpStatusCode.OK, (await RecipeApiKit.PublishAsync(author, recipe.Id)).StatusCode);
        return recipe;
    }
}
