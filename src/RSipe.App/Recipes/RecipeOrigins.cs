using Microsoft.EntityFrameworkCore;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Recipes;

namespace RSipe.App.Recipes;

/// <summary>The original of a copy: written when the copy is created, read with the recipe (<see cref="RecipeOrigin"/>).</summary>
internal static class RecipeOrigins
{
    /// <summary>
    /// Adds the original of the new recipe <paramref name="copy"/>, when <paramref name="originalId"/> is a published recipe of
    /// another member. Any other id is dropped, so the recipe is saved all the same. The caller saves the changes.
    /// </summary>
    public static async Task AddAsync(RSipeDbContext database, Recipe copy, int? originalId, CancellationToken cancellationToken)
    {
        if (originalId is not { } id)
            return;

        var original = await database.Recipes.AsNoTracking()
            .Where(r => r.Id == id && r.PublishedAt != null && r.AuthorId != copy.AuthorId)
            .Select(r => new { r.Name, r.Language, r.AuthorId })
            .FirstOrDefaultAsync(cancellationToken);
        if (original is null)
            return;

        database.RecipeOrigins.Add(new RecipeOrigin
        {
            Recipe = copy,
            OriginalId = id,
            Name = original.Name,
            Language = original.Language,
            AuthorId = original.AuthorId,
        });
    }

    /// <summary>Stores the name of a recipe that is about to be deleted in the rows of its copies, for their line.</summary>
    public static Task KeepNameAsync(RSipeDbContext database, Recipe original, CancellationToken cancellationToken) =>
        database.RecipeOrigins
            .Where(origin => origin.OriginalId == original.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(o => o.Name, original.Name).SetProperty(o => o.Language, original.Language), cancellationToken);

    /// <summary>Returns the "Based on" line of the recipe <paramref name="recipeId"/>, or <see langword="null"/> when it is no copy.</summary>
    public static async Task<RecipeBasedOn?> ReadAsync(RSipeDbContext database, int recipeId, CancellationToken cancellationToken)
    {
        var line = await (
            from origin in database.RecipeOrigins.AsNoTracking()
            where origin.RecipeId == recipeId
            from original in database.Recipes.Where(r => r.Id == origin.OriginalId).DefaultIfEmpty()
            from author in database.Users.Where(u => u.Id == origin.AuthorId).DefaultIfEmpty()
            select new
            {
                origin.OriginalId,
                origin.Name,
                origin.Language,
                CurrentName = original!.Name,
                CurrentLanguage = original!.Language,
                Author = author!.DisplayName,
            }).FirstOrDefaultAsync(cancellationToken);
        if (line is null)
            return null;

        // A recipe's name is never null, so no name is a deleted original. A member who left has an empty name.
        var deleted = line.CurrentName is null;
        return new RecipeBasedOn(
            deleted ? null : line.OriginalId,
            line.CurrentName ?? line.Name,
            string.IsNullOrEmpty(line.Author) ? null : line.Author,
            deleted ? line.Language : line.CurrentLanguage);
    }
}
