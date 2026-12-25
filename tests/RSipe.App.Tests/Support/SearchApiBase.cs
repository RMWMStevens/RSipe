using Microsoft.EntityFrameworkCore;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.App.Tests.Support;

/// <summary>
/// The app, the three members (Mia, Bas and Cleo) and the calls of the recipe search tests. Mia is the caller.
/// Each test class starts from it, so every test gets a fresh app.
/// </summary>
public abstract class SearchApiBase : IAsyncLifetime
{
    protected static readonly DateTime Start = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    protected readonly AppFactory _app = new();
    protected HttpClient _mia = null!;
    protected int _miaId;
    protected int _basId;
    protected int _cleoId;

    private int _minute;

    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _miaId = await AddUserAsync("Mia");
        _basId = await AddUserAsync("Bas");
        _cleoId = await AddUserAsync("Cleo");
        _mia = _app.CreateClientFor("Mia");
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    protected Task<int> AddUserAsync(string name, bool left = false) =>
        _app.WithDatabaseAsync(async database =>
        {
            var user = new User { DisplayName = left ? "" : name, LeftAt = left ? Start : null };
            database.Users.Add(user);
            await database.SaveChangesAsync(Token);
            return user.Id;
        });

    // Adds a recipe straight to the database, each one a minute newer than the one before. The
    // ingredients are seed catalogue names in Dutch.
    protected Task<int> AddRecipeAsync(int author, string name, RecipeTypes types = RecipeTypes.Dinner, int? readyIn = null, bool published = true, params string[] ingredients) =>
        AddSeasonRecipeAsync(author, name, RecipeSeasons.None, types, readyIn, published, ingredients);

    protected Task<int> AddSeasonRecipeAsync(int author, string name, RecipeSeasons seasons, RecipeTypes types = RecipeTypes.Dinner, int? readyIn = null, bool published = true, params string[] ingredients) =>
        _app.WithDatabaseAsync(async database =>
        {
            var created = Start.AddMinutes(++_minute);
            var recipe = new Recipe
            {
                AuthorId = author,
                Name = name,
                NameNormalized = TextNormalizer.Normalize(name),
                Types = types,
                Seasons = seasons,
                YieldAmount = 4,
                ReadyInMinutes = readyIn,
                CreatedAt = created,
                UpdatedAt = created,
                PublishedAt = published ? created : null,
                Version = 1,
            };
            var position = 0;
            foreach (var nameNl in ingredients)
            {
                var ingredient = await database.Ingredients.SingleAsync(i => i.NameNl == nameNl, Token);
                recipe.Ingredients.Add(new RecipeIngredient { IngredientId = ingredient.Id, Position = position++ });
            }

            database.Recipes.Add(recipe);
            await database.SaveChangesAsync(Token);
            return recipe.Id;
        });

    protected Task<int> IngredientIdAsync(string nameNl) =>
        _app.WithDatabaseAsync(async database => (await database.Ingredients.SingleAsync(i => i.NameNl == nameNl, Token)).Id);

    // Adds a recipe with one new, unchecked ingredient: a catalogue row that stays hidden from the other
    // members until a published recipe uses it.
    protected Task<int> AddRecipeWithNewIngredientAsync(int author, string name, string ingredientNl, bool published = true) =>
        _app.WithDatabaseAsync(async database =>
        {
            var created = Start.AddMinutes(++_minute);
            var ingredient = new Ingredient { NameNl = ingredientNl, NameNlNormalized = TextNormalizer.Normalize(ingredientNl), LabelsVerified = false };
            database.Ingredients.Add(ingredient);
            await database.SaveChangesAsync(Token);
            var recipe = new Recipe
            {
                AuthorId = author,
                Name = name,
                NameNormalized = TextNormalizer.Normalize(name),
                Types = RecipeTypes.Dinner,
                YieldAmount = 4,
                CreatedAt = created,
                UpdatedAt = created,
                PublishedAt = published ? created : null,
                Version = 1,
            };
            recipe.Ingredients.Add(new RecipeIngredient { IngredientId = ingredient.Id, Position = 0 });
            database.Recipes.Add(recipe);
            await database.SaveChangesAsync(Token);
            return recipe.Id;
        });

    protected async Task<RecipeSummary[]> SearchAsync(string query, HttpClient? client = null) =>
        (await (client ?? _mia).GetFromJsonAsync(RecipePaths.Recipes + query, RSipeJsonContext.Default.RecipeSummaryArray, Token))!;

    protected async Task<string[]> NamesAsync(string query, HttpClient? client = null) =>
        (await SearchAsync(query, client)).Select(recipe => recipe.Name).ToArray();

    protected Task PinAsync(int user, int recipe) =>
        _app.WithDatabaseAsync(async database =>
        {
            database.RecipePins.Add(new RecipePin { RecipeId = recipe, UserId = user, PinnedAt = Start.AddMinutes(++_minute) });
            await database.SaveChangesAsync(Token);
            return 0;
        });
}
