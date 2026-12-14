using Microsoft.EntityFrameworkCore;
using RSipe.App.Hosting;
using RSipe.App.Recipes;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Photos;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.App.Photos;

/// <summary>
/// The photo actions behind the API: who may add, replace, remove and read a recipe's photo, the
/// checks of an upload, and the files and the row. A draft is seen only by its author, a published
/// recipe by every member; only the author changes a photo. A photo change leaves the recipe's
/// version alone, so the editor's next save is not stale, and raises its content stamp instead,
/// so a device knows its offline copy is old.
/// </summary>
public sealed class PhotoOrchestrator(RSipeDbContext database, PhotoFiles files, TimeProvider clock, RequestLimits limits)
{
    /// <summary>The most photo uploads one member makes in an hour.</summary>
    public const int UploadsPerHour = 30;

    private static readonly TimeSpan Window = TimeSpan.FromHours(1);

    // One process writes the database, so a lock in memory makes look-then-add safe: without it, two first uploads of
    // one kind both add the row, and the second hits the unique index.
    private static readonly SemaphoreSlim PutLock = new(1, 1);

    /// <summary>
    /// Stores the photo of <paramref name="kind"/> for the recipe, replacing the one it has. The files
    /// come first and the row after, so a row never names a file that is not there. The old files stay
    /// for the sweep.
    /// </summary>
    public async Task<PhotoResult> PutAsync(int recipeId, PhotoKind kind, ReadOnlyMemory<byte> body, int me, CancellationToken cancellationToken)
    {
        var state = await RecipeStateAsync(recipeId, me, cancellationToken);
        if (state.Refused is { } refused)
            return PhotoResult.Of(refused);

        if (limits.TryCount($"photo:{me}", UploadsPerHour, Window) is { } wait)
            return new PhotoResult(PhotoOutcome.TooMany, Wait: wait);

        if (PhotoBundle.TryRead(body, out var upload) is { } broken)
            return new PhotoResult(PhotoOutcome.Invalid, Rule: broken);
        if (kind == PhotoKind.Box && state.Source != SourceKind.Product)
            return new PhotoResult(PhotoOutcome.Invalid, Rule: PhotoRule.NeedsProduct);

        var name = RandomName.New();
        await files.WriteAsync(name, upload!.Large, upload.Small, cancellationToken);
        try
        {
            return await StoreRowAsync(recipeId, kind, name, upload, cancellationToken);
        }
        catch
        {
            files.Delete(name);
            throw;
        }
    }

    /// <summary>Removes the recipe's photo of <paramref name="kind"/>. A recipe without one is fine: it ends the same.</summary>
    public async Task<PhotoOutcome> RemoveAsync(int recipeId, PhotoKind kind, int me, CancellationToken cancellationToken)
    {
        var state = await RecipeStateAsync(recipeId, me, cancellationToken);
        if (state.Refused is { } refused)
            return refused;

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        if (await database.RecipePhotos.Where(p => p.RecipeId == recipeId && p.Kind == kind).ExecuteDeleteAsync(cancellationToken) > 0)
            await database.RaiseContentStampAsync(recipeId, cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return PhotoOutcome.Ok;
    }

    // The row and the recipe's stamp are saved together, so a device never sees the new stamp with the old photo.
    private async Task<PhotoResult> StoreRowAsync(int recipeId, PhotoKind kind, string name, PhotoUpload upload, CancellationToken cancellationToken)
    {
        await PutLock.WaitAsync(cancellationToken);
        try
        {
            await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
            var row = await database.RecipePhotos.FirstOrDefaultAsync(p => p.RecipeId == recipeId && p.Kind == kind, cancellationToken);
            if (row is null)
            {
                row = new RecipePhoto { RecipeId = recipeId, Kind = kind };
                database.RecipePhotos.Add(row);
            }

            row.FileName = name;
            row.Width = upload.Width;
            row.Height = upload.Height;
            row.Bytes = upload.Large.Length;
            row.SmallWidth = upload.SmallWidth;
            row.SmallHeight = upload.SmallHeight;
            row.SmallBytes = upload.Small.Length;
            row.CreatedAt = clock.GetUtcNow().UtcDateTime;
            await database.SaveChangesAsync(cancellationToken);
            await database.RaiseContentStampAsync(recipeId, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new PhotoResult(PhotoOutcome.Ok, new PhotoInfo(name, row.Width, row.Height, row.SmallWidth, row.SmallHeight));
        }
        finally
        {
            PutLock.Release();
        }
    }

    /// <summary>
    /// Opens a version of the photo named <paramref name="name"/> for a member. The caller must be
    /// able to see the recipe; a name that is not the recipe's current photo is not found.
    /// </summary>
    public async Task<FileStream?> OpenAsync(int recipeId, string name, bool small, int me, CancellationToken cancellationToken)
    {
        var found = await RecipeOrchestrator.Visible(database.Recipes.AsNoTracking(), me)
            .Where(r => r.Id == recipeId && r.Photos.Any(p => p.FileName == name))
            .AnyAsync(cancellationToken);
        return found ? files.OpenRead(name, small) : null;
    }

    // The recipe's author and source, or why the caller may not change its photo.
    private async Task<(PhotoOutcome? Refused, SourceKind Source)> RecipeStateAsync(int recipeId, int me, CancellationToken cancellationToken)
    {
        var recipe = await RecipeOrchestrator.Visible(database.Recipes.AsNoTracking(), me)
            .Where(r => r.Id == recipeId)
            .Select(r => new { r.AuthorId, r.SourceKind })
            .FirstOrDefaultAsync(cancellationToken);
        if (recipe is null)
            return (PhotoOutcome.NotFound, default);

        return recipe.AuthorId == me ? (null, recipe.SourceKind) : (PhotoOutcome.NotAuthor, default);
    }
}
