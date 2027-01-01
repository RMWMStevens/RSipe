using Microsoft.EntityFrameworkCore;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.App.Tests.Support;

/// <summary>The admin ingredient calls and the synthetic data the admin ingredient tests share.</summary>
internal static class IngredientAdminKit
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static IngredientAdminSave Save(
        string? nameNl = null, string? nameEn = "Lovage", string? pluralNl = null, string? pluralEn = null,
        DietLevel? diet = DietLevel.Vegan, Allergens? allergens = Allergens.None, int? nevoCode = null, decimal? gramsPerPiece = null) =>
        new(nameNl, pluralNl, nameEn, pluralEn, diet, allergens, nevoCode, gramsPerPiece);

    public static async Task<NevoFoodInfo[]> SearchNevoAsync(this HttpClient client, string query) =>
        (await client.GetFromJsonAsync(IngredientAdminPaths.NevoSearch(query), RSipeJsonContext.Default.NevoFoodInfoArray, TestContext.Current.CancellationToken))!;

    public static Task<HttpResponseMessage> AddAsync(this HttpClient client, IngredientAdminSave save) =>
        client.PostAsync(IngredientAdminPaths.Ingredients, JsonContent.Create(save, RSipeJsonContext.Default.IngredientAdminSave), Token);

    public static Task<HttpResponseMessage> ChangeAsync(this HttpClient client, int id, IngredientAdminSave save) =>
        client.PutAsync(IngredientAdminPaths.Ingredient(id), JsonContent.Create(save, RSipeJsonContext.Default.IngredientAdminSave), Token);

    public static Task<HttpResponseMessage> RemoveAsync(this HttpClient client, int id, params int[] replaceWith) =>
        client.DeleteAsync(new Uri(IngredientAdminPaths.Remove(id, replaceWith), UriKind.Relative), Token);

    public static async Task<AdminIngredient[]> AdminListAsync(this HttpClient client) =>
        (await client.GetFromJsonAsync(IngredientAdminPaths.Ingredients, RSipeJsonContext.Default.AdminIngredientArray, Token))!;

    public static async Task<IngredientUsage> UsageAsync(this HttpClient client, int id) =>
        (await client.GetFromJsonAsync(IngredientAdminPaths.Usage(id), RSipeJsonContext.Default.IngredientUsage, Token))!;

    public static async Task<AdminIngredient> ReadAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.AdminIngredient, Token))!;

    /// <summary>Adds an ingredient row straight to the database, as a member's typed one (unchecked) unless <paramref name="verified"/>.</summary>
    public static Task<int> AddIngredientAsync(
        this AppFactory app, string? nameNl, string? nameEn, string? pluralEn = null, bool verified = false, string? machineLanguage = null) =>
        app.WithDatabaseAsync(async database =>
        {
            var row = new Ingredient
            {
                NameNl = nameNl,
                NameEn = nameEn,
                PluralEn = pluralEn,
                NameNlNormalized = nameNl is null ? null : TextNormalizer.Normalize(nameNl),
                NameEnNormalized = nameEn is null ? null : TextNormalizer.Normalize(nameEn),
                LabelsVerified = verified,
                Diet = verified ? DietLevel.Vegan : null,
                Allergens = verified ? Allergens.None : null,
                MachineNameLanguage = machineLanguage,
            };
            database.Ingredients.Add(row);
            await database.SaveChangesAsync(Token);
            return row.Id;
        });

    /// <summary>Adds a recipe of <paramref name="author"/> with one line of <paramref name="ingredient"/> and these steps.</summary>
    public static Task<int> AddRecipeUsingAsync(
        this AppFactory app, int author, string name, int ingredient, string[] steps, bool published = true, string? language = null) =>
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
                PublishedAt = published ? now : null,
                Version = 3,
                ContentStamp = 5,
                Language = language,
                TranslatedVersion = 3,
            };
            recipe.Ingredients.Add(new RecipeIngredient { IngredientId = ingredient, Position = 0, Amount = 400, Unit = Unit.Gram });
            recipe.Steps.AddRange(steps.Select((text, position) => new Step { Position = position, Text = text }));
            database.Recipes.Add(recipe);
            await database.SaveChangesAsync(Token);
            return recipe.Id;
        });

    /// <summary>Adds an author's variation to the recipe: it adds a line of <paramref name="ingredient"/> and has one step.</summary>
    public static Task AddVariationUsingAsync(this AppFactory app, int recipe, int ingredient, string step) =>
        app.WithDatabaseAsync(async database =>
        {
            var variation = new Variation { RecipeId = recipe, Name = "Extra", Code = VariationCode.Other, Position = 0 };
            variation.Changes.Add(new VariationChange { Kind = VariationChangeKind.Add, IngredientId = ingredient, Amount = 100, Unit = Unit.Gram });
            variation.Steps.Add(new VariationStep { Position = 0, Text = step, AfterStep = 0 });
            database.Set<Variation>().Add(variation);
            await database.SaveChangesAsync(Token);
            return 0;
        });

    /// <summary>
    /// Adds a contributed variation of <paramref name="creator"/> to the recipe: it replaces line 0 (an ingredient of
    /// <paramref name="was"/>) with <paramref name="ingredient"/>, and replaces step 0 (<paramref name="wasStep"/>) with <paramref name="step"/>.
    /// Returns its id.
    /// </summary>
    public static Task<int> AddContributionAsync(this AppFactory app, int recipe, int creator, int was, int ingredient, string wasStep, string step) =>
        app.WithDatabaseAsync(async database =>
        {
            var now = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);
            var contribution = new Contribution { RecipeId = recipe, CreatorId = creator, CreatedAt = now, UpdatedAt = now, Name = "Mine", Code = VariationCode.Other };
            contribution.Changes.Add(new ContributionChange
            {
                Kind = VariationChangeKind.Replace,
                FromLine = 0,
                WasIngredientId = was,
                WasAmount = 400,
                WasUnit = Unit.Gram,
                IngredientId = ingredient,
                Amount = 300,
                Unit = Unit.Gram,
            });
            contribution.Steps.Add(new ContributionStep { Position = 0, Text = step, ReplacesStep = 0, WasText = wasStep });
            database.Contributions.Add(contribution);
            await database.SaveChangesAsync(Token);
            return contribution.Id;
        });
}
