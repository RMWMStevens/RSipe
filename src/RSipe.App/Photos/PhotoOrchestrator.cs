using Microsoft.EntityFrameworkCore;
using RSipe.App.Hosting;
using RSipe.App.Products;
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
/// recipe by every member; the author changes a photo, and the admin those of a published recipe. A photo change leaves the recipe's
/// version alone, so the editor's next save is not stale, and raises its content stamp instead,
/// so a device knows its offline copy is old.
/// </summary>
public sealed class PhotoOrchestrator(
    RSipeDbContext database, PhotoFiles files, TimeProvider clock, RequestLimits limits, ProductLookups products, FreeSpace freeSpace)
{
    /// <summary>The most photo uploads one member makes in an hour; <see cref="DailyLimits.Photos"/> caps the day.</summary>
    public const int UploadsPerHour = 30;

    /// <summary>With less free space than this on the data disk, no photo is stored: the database needs the room.</summary>
    public const long MinFreeBytes = 5L * 1024 * 1024 * 1024;

    private static readonly TimeSpan Window = TimeSpan.FromHours(1);

    /// <summary>
    /// Stores the photo of <paramref name="kind"/> for the recipe, replacing the one it has. The files
    /// come first and the row after, so a row never names a file that is not there. The old files stay
    /// for the sweep.
    /// </summary>
    public async Task<PhotoResult> PutAsync(int recipeId, PhotoKind kind, ReadOnlyMemory<byte> body, int me, bool admin, CancellationToken cancellationToken)
    {
        var state = await RecipeStateAsync(recipeId, me, admin, cancellationToken);
        if (state.Refused is { } refused)
            return PhotoResult.Of(refused);

        if (RefuseUpload(me) is { } limited)
            return limited;

        if (PhotoBundle.TryRead(body, out var upload) is { } broken)
            return new PhotoResult(PhotoOutcome.Invalid, Rule: broken);
        if (kind == PhotoKind.Box && state.Source != SourceKind.Product)
            return new PhotoResult(PhotoOutcome.Invalid, Rule: PhotoRule.NeedsProduct);

        return await StoreAsync(recipeId, kind, upload!, fromOpenFoodFacts: false, cancellationToken);
    }

    /// <summary>
    /// Takes the box photo of the recipe's product from the product source (Open Food Facts), when the recipe has a barcode and no box
    /// photo yet. The photo is checked as an upload is: both versions lose their metadata first and then pass <see cref="JpegCheck"/>.
    /// A recipe that has a box photo already answers with it and changes nothing.
    /// </summary>
    public async Task<PhotoResult> PutFromProductAsync(int recipeId, int me, bool admin, CancellationToken cancellationToken)
    {
        var state = await RecipeStateAsync(recipeId, me, admin, cancellationToken);
        if (state.Refused is { } refused)
            return PhotoResult.Of(refused);
        if (state.Source != SourceKind.Product)
            return new PhotoResult(PhotoOutcome.Invalid, Rule: PhotoRule.NeedsProduct);

        var recipe = await database.Recipes.AsNoTracking()
            .Where(r => r.Id == recipeId)
            .Select(r => new { r.SourceBarcode, Box = r.Photos.FirstOrDefault(p => p.Kind == PhotoKind.Box) })
            .FirstOrDefaultAsync(cancellationToken);
        if (recipe is null)
            return PhotoResult.Of(PhotoOutcome.NotFound);
        if (recipe.SourceBarcode is null)
            return new PhotoResult(PhotoOutcome.Invalid, Rule: PhotoRule.NoBarcode);
        if (recipe.Box is { } box)
            return new PhotoResult(PhotoOutcome.Ok, new PhotoInfo(box.FileName, box.Width, box.Height, box.SmallWidth, box.SmallHeight, box.FromOpenFoodFacts));

        if (RefuseUpload(me) is { } limited)
            return limited;

        var lookup = await products.LookupAsync(recipe.SourceBarcode, cancellationToken);
        if (lookup.Product is not { HasPhoto: true } product || await products.DownloadPhotoAsync(product, cancellationToken) is not { } photo)
            return PhotoResult.Of(PhotoOutcome.NoProductPhoto);

        if (JpegStrip.TryStrip(photo.Large) is not { } large || JpegStrip.TryStrip(photo.Small) is not { } small)
            return new PhotoResult(PhotoOutcome.Invalid, Rule: PhotoRule.NotJpeg);

        if (PhotoBundle.TryRead(PhotoBundle.Pack(large, small), out var upload) is { } broken)
            return new PhotoResult(PhotoOutcome.Invalid, Rule: broken);

        return await StoreAsync(recipeId, PhotoKind.Box, upload!, fromOpenFoodFacts: true, cancellationToken);
    }

    // Why a photo can't be stored now: a full disk, or the member's limit of the hour or the day. Else counts one upload.
    private PhotoResult? RefuseUpload(int me)
    {
        if (freeSpace() < MinFreeBytes)
            return new PhotoResult(PhotoOutcome.DiskLow, Wait: TimeSpan.FromHours(1));

        return (limits.TryCount($"photo:{me}", UploadsPerHour, Window) ?? limits.TryCountDay("photo", me, DailyLimits.Photos)) is { } wait
            ? new PhotoResult(PhotoOutcome.TooMany, Wait: wait)
            : null;
    }

    // The files first, then the row.
    private async Task<PhotoResult> StoreAsync(int recipeId, PhotoKind kind, PhotoUpload upload, bool fromOpenFoodFacts, CancellationToken cancellationToken)
    {
        var name = RandomName.New();
        await files.WriteAsync(name, upload.Large, upload.Small, cancellationToken);
        try
        {
            return await StoreRowAsync(recipeId, kind, name, upload, fromOpenFoodFacts, cancellationToken);
        }
        catch
        {
            files.Delete(name);
            throw;
        }
    }

    /// <summary>Removes the recipe's photo of <paramref name="kind"/>. A recipe without one is fine: it ends the same.</summary>
    public async Task<PhotoOutcome> RemoveAsync(int recipeId, PhotoKind kind, int me, bool admin, CancellationToken cancellationToken)
    {
        var state = await RecipeStateAsync(recipeId, me, admin, cancellationToken);
        if (state.Refused is { } refused)
            return refused;

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        if (await database.RecipePhotos.Where(p => p.RecipeId == recipeId && p.Kind == kind).ExecuteDeleteAsync(cancellationToken) > 0)
        {
            await database.RaiseContentStampAsync(recipeId, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return PhotoOutcome.Ok;
    }

    // The row and the recipe's stamp are saved together, so a device never sees the new stamp with the old photo. SQLite starts
    // the transaction with BEGIN IMMEDIATE, so a second upload waits until this one ends and then finds the row: look-then-add
    // is safe, and two first uploads of one kind do not both add a row.
    private async Task<PhotoResult> StoreRowAsync(
        int recipeId, PhotoKind kind, string name, PhotoUpload upload, bool fromOpenFoodFacts, CancellationToken cancellationToken)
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
        row.FromOpenFoodFacts = fromOpenFoodFacts;
        await database.SaveChangesAsync(cancellationToken);
        await database.RaiseContentStampAsync(recipeId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new PhotoResult(PhotoOutcome.Ok, new PhotoInfo(name, row.Width, row.Height, row.SmallWidth, row.SmallHeight, fromOpenFoodFacts));
    }

    /// <summary>
    /// Opens a version of the photo named <paramref name="name"/> for a member. The caller must be
    /// able to see the recipe; a name that is not the recipe's current photo is not found.
    /// </summary>
    public async Task<FileStream?> OpenAsync(int recipeId, string name, bool small, int me, CancellationToken cancellationToken)
    {
        var found = await RecipeVisibility.Visible(database.Recipes.AsNoTracking(), me)
            .Where(r => r.Id == recipeId && r.Photos.Any(p => p.FileName == name))
            .AnyAsync(cancellationToken);
        return found ? files.OpenRead(name, small) : null;
    }

    // The recipe's author and source, or why the caller may not change its photo.
    private async Task<(PhotoOutcome? Refused, SourceKind Source)> RecipeStateAsync(int recipeId, int me, bool admin, CancellationToken cancellationToken)
    {
        var recipe = await RecipeVisibility.Visible(database.Recipes.AsNoTracking(), me)
            .Where(r => r.Id == recipeId)
            .Select(r => new { r.AuthorId, r.SourceKind })
            .FirstOrDefaultAsync(cancellationToken);
        if (recipe is null)
            return (PhotoOutcome.NotFound, default);

        // Visible leaves out other members' drafts, so the admin reaches only published recipes of others.
        return recipe.AuthorId == me || admin ? (null, recipe.SourceKind) : (PhotoOutcome.NotAuthor, default);
    }
}
