using Microsoft.EntityFrameworkCore;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.App.Tests.Support;

/// <summary>The steps the food rules tests share: labels on seed ingredients, recipes in the database, and the rules calls.</summary>
public static class FoodKit
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Sets the labels of a seed ingredient (by Dutch name), so a test does not depend on the seed's labels.</summary>
    public static Task LabelAsync(this AppFactory app, string nameNl, DietLevel? diet, Allergens? allergens) =>
        app.WithDatabaseAsync(async database =>
        {
            var ingredient = await database.Ingredients.SingleAsync(row => row.NameNl == nameNl, Token);
            ingredient.Diet = diet;
            ingredient.Allergens = allergens;
            await database.SaveChangesAsync(Token);
            return 0;
        });

    /// <summary>Deletes every catalogue swap, for a test of the food rules that does not want a swap to fit a recipe's lines.</summary>
    public static Task ClearSwapsAsync(this AppFactory app) =>
        app.WithDatabaseAsync(async database =>
        {
            await database.IngredientSwaps.ExecuteDeleteAsync(Token);
            return 0;
        });

    public static Task<int> IngredientIdAsync(this AppFactory app, string nameNl) =>
        app.WithDatabaseAsync(async database => (await database.Ingredients.SingleAsync(row => row.NameNl == nameNl, Token)).Id);

    /// <summary>Adds a published recipe of <paramref name="author"/> with these seed ingredients, as written (no variation).</summary>
    public static Task<int> AddRecipeAsync(this AppFactory app, int author, string name, params string[] ingredients) =>
        app.WithDatabaseAsync(async database =>
        {
            var now = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
            var recipe = new Recipe
            {
                AuthorId = author,
                Name = name,
                NameNormalized = TextNormalizer.Normalize(name),
                Types = RecipeTypes.Dinner,
                YieldAmount = 4,
                CreatedAt = now,
                UpdatedAt = now,
                PublishedAt = now,
                Version = 1,
            };
            var position = 0;
            foreach (var nameNl in ingredients)
            {
                var ingredient = await database.Ingredients.SingleAsync(row => row.NameNl == nameNl, Token);
                recipe.Ingredients.Add(new RecipeIngredient { IngredientId = ingredient.Id, Position = position++ });
            }

            database.Recipes.Add(recipe);
            await database.SaveChangesAsync(Token);
            return recipe.Id;
        });

    public static Task<int> UserIdAsync(this AppFactory app, string name) =>
        app.WithDatabaseAsync(async database => (await database.Users.SingleAsync(row => row.DisplayName == name, Token)).Id);

    public static Task<HttpResponseMessage> PutRulesAsync(this HttpClient client, FoodRulesSave save) =>
        client.PutAsync(FoodRulePaths.FoodRules, JsonContent.Create(save, RSipeJsonContext.Default.FoodRulesSave), Token);

    public static async Task<FoodRules> GetRulesAsync(this HttpClient client) =>
        (await client.GetFromJsonAsync(FoodRulePaths.FoodRules, RSipeJsonContext.Default.FoodRules, Token))!;

    /// <summary>Saves the rules, and expects them to be accepted.</summary>
    public static async Task SetRulesAsync(this HttpClient client, DietLevel? diet = null, Allergens allergens = Allergens.None, int[]? avoid = null, int[]? dislike = null)
    {
        var response = await client.PutRulesAsync(new FoodRulesSave(diet, allergens, avoid ?? [], dislike ?? []));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public static async Task<RecipeSummary[]> ListAsync(this HttpClient client, string query = "") =>
        (await client.GetFromJsonAsync(RecipePaths.Recipes + query, RSipeJsonContext.Default.RecipeSummaryArray, Token))!;
}
