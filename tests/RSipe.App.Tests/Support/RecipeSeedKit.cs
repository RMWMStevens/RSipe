using RSipe.DAL.Entities;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.App.Tests.Support;

/// <summary>Puts a plain recipe straight into the database, for tests about who sees which recipe.</summary>
internal static class RecipeSeedKit
{
    private static readonly DateTime Created = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    /// <summary>Adds a Dinner recipe of <paramref name="author"/>, published 5 minutes after it was created or, for a draft, not at all. Returns its id.</summary>
    public static Task<int> AddPlainRecipeAsync(this AppFactory app, int author, string name, bool published = true) =>
        app.WithDatabaseAsync(async database =>
        {
            var recipe = new Recipe
            {
                AuthorId = author,
                Name = name,
                NameNormalized = TextNormalizer.Normalize(name),
                Types = RecipeTypes.Dinner,
                YieldAmount = 4,
                CreatedAt = Created,
                UpdatedAt = Created,
                PublishedAt = published ? Created.AddMinutes(5) : null,
                Version = 1,
            };
            database.Recipes.Add(recipe);
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);
            return recipe.Id;
        });
}
