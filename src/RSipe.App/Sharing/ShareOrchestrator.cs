using Microsoft.EntityFrameworkCore;
using RSipe.App.Hosting;
using RSipe.App.Photos;
using RSipe.App.Recipes;
using RSipe.App.Translations;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Photos;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.App.Sharing;

/// <summary>
/// The share link actions behind the share panel, and the lookup behind the public page. Any member
/// who can see a published recipe makes, changes, renews and stops its one link. A recipe the caller
/// can't see (someone else's draft) counts as not found, as in <see cref="RecipeOrchestrator"/>.
/// The public page's limits per client are kept here too.
/// </summary>
public sealed class ShareOrchestrator(RSipeDbContext database, TimeProvider clock, RequestLimits limits, PhotoFiles photoFiles)
{
    /// <summary>The most shared pages one client key gets in an hour.</summary>
    public const int PagesPerHour = 120;

    /// <summary>The most unknown or stopped codes one client key may try in an hour.</summary>
    public const int MissesPerHour = 20;

    private static readonly TimeSpan Window = TimeSpan.FromHours(1);

    // One process writes the database, so a lock in memory makes look-then-add safe.
    private static readonly SemaphoreSlim MakeLock = new(1, 1);

    /// <summary>The recipe's link, or not found when the recipe is not visible or has no link.</summary>
    public async Task<ShareResult> GetAsync(int recipeId, int me, CancellationToken cancellationToken)
    {
        if (await ReadStateAsync(recipeId, me, cancellationToken) is null)
            return ShareResult.Of(ShareOutcome.NotFound);

        var link = await database.ShareLinks.AsNoTracking().FirstOrDefaultAsync(l => l.RecipeId == recipeId, cancellationToken);
        return link is null ? ShareResult.Of(ShareOutcome.NotFound) : new ShareResult(ShareOutcome.Ok, link);
    }

    /// <summary>
    /// Makes the recipe's link with the author switch as given. When the recipe has a link already,
    /// whoever made it, that one comes back unchanged.
    /// </summary>
    public async Task<ShareResult> MakeAsync(int recipeId, int me, bool showAuthor, CancellationToken cancellationToken)
    {
        var state = await ReadStateAsync(recipeId, me, cancellationToken);
        if (state is null)
            return ShareResult.Of(ShareOutcome.NotFound);
        if (state is false)
            return ShareResult.Of(ShareOutcome.Draft);

        await MakeLock.WaitAsync(cancellationToken);
        try
        {
            var existing = await database.ShareLinks.AsNoTracking().FirstOrDefaultAsync(l => l.RecipeId == recipeId, cancellationToken);
            if (existing is not null)
                return new ShareResult(ShareOutcome.Ok, existing);

            var link = new ShareLink
            {
                RecipeId = recipeId,
                Code = RandomName.New(),
                ShowAuthor = showAuthor,
                CreatedAt = clock.GetUtcNow().UtcDateTime,
                CreatedById = me,
            };
            database.ShareLinks.Add(link);
            await database.SaveChangesAsync(cancellationToken);
            return new ShareResult(ShareOutcome.Created, link);
        }
        finally
        {
            MakeLock.Release();
        }
    }

    /// <summary>Sets the author switch of the recipe's link. The public page follows at once.</summary>
    public async Task<ShareResult> SetShowAuthorAsync(int recipeId, int me, bool showAuthor, CancellationToken cancellationToken)
    {
        if (await ReadStateAsync(recipeId, me, cancellationToken) is null)
            return ShareResult.Of(ShareOutcome.NotFound);

        var link = await database.ShareLinks.FirstOrDefaultAsync(l => l.RecipeId == recipeId, cancellationToken);
        if (link is null)
            return ShareResult.Of(ShareOutcome.NotFound);

        link.ShowAuthor = showAuthor;
        await database.SaveChangesAsync(cancellationToken);
        return new ShareResult(ShareOutcome.Ok, link);
    }

    /// <summary>Gives the recipe's link a new code. The old code stops working at once; the author switch stays.</summary>
    public async Task<ShareResult> RenewAsync(int recipeId, int me, CancellationToken cancellationToken)
    {
        if (await ReadStateAsync(recipeId, me, cancellationToken) is null)
            return ShareResult.Of(ShareOutcome.NotFound);

        var link = await database.ShareLinks.FirstOrDefaultAsync(l => l.RecipeId == recipeId, cancellationToken);
        if (link is null)
            return ShareResult.Of(ShareOutcome.NotFound);

        link.Code = RandomName.New();
        link.CreatedAt = clock.GetUtcNow().UtcDateTime;
        link.CreatedById = me;
        await database.SaveChangesAsync(cancellationToken);
        return new ShareResult(ShareOutcome.Ok, link);
    }

    /// <summary>Deletes the recipe's link. A recipe without a link is fine: it ends the same.</summary>
    public async Task<ShareOutcome> StopAsync(int recipeId, int me, CancellationToken cancellationToken)
    {
        if (await ReadStateAsync(recipeId, me, cancellationToken) is null)
            return ShareOutcome.NotFound;

        await database.ShareLinks.Where(l => l.RecipeId == recipeId).ExecuteDeleteAsync(cancellationToken);
        return ShareOutcome.Ok;
    }

    /// <summary>
    /// Opens a code for the public page. A client over a limit gets <see cref="ShareOpenOutcome.TooMany"/>
    /// before any lookup, so a guesser learns nothing more. An unknown or stopped code counts as a miss.
    /// </summary>
    public async Task<ShareOpenResult> OpenAsync(string code, string clientKey, CancellationToken cancellationToken)
    {
        if (TooManyFor(clientKey) is { } tooMany)
            return tooMany;

        var recipe = RandomName.HasShape(code) ? await FindSharedAsync(code, cancellationToken) : null;
        return recipe is not null ? ShareOpenResult.Found(recipe) : Miss(clientKey);
    }

    /// <summary>
    /// Opens a photo of the recipe a code opens, under the same limits as <see cref="OpenAsync"/>: the
    /// stopped or unknown code, and a name that is not the recipe's current photo, count as a miss.
    /// </summary>
    public async Task<ShareOpenResult> OpenPhotoAsync(string code, string name, bool small, string clientKey, CancellationToken cancellationToken)
    {
        if (TooManyFor(clientKey) is { } tooMany)
            return tooMany;

        if (RandomName.HasShape(code) && RandomName.HasShape(name))
        {
            var found = await database.ShareLinks.AsNoTracking()
                .Where(l => l.Code == code)
                .Join(RecipeVisibility.Visible(database.Recipes.AsNoTracking(), me: 0), l => l.RecipeId, r => r.Id, (_, r) => r)
                .AnyAsync(r => r.Photos.Any(p => p.FileName == name), cancellationToken);
            if (found && photoFiles.OpenRead(name, small) is { } photo)
                return ShareOpenResult.FoundPhoto(photo);
        }

        return Miss(clientKey);
    }

    // A client over a limit gets TooMany before any lookup, so a guesser learns nothing more.
    private ShareOpenResult? TooManyFor(string clientKey)
    {
        var wait = limits.TryCount($"share:{clientKey}", PagesPerHour, Window) ?? limits.WaitFor($"share-miss:{clientKey}", MissesPerHour, Window);
        return wait is null ? null : ShareOpenResult.TooMany(wait.Value);
    }

    private ShareOpenResult Miss(string clientKey) =>
        limits.TryCount($"share-miss:{clientKey}", MissesPerHour, Window) is { } missWait
            ? ShareOpenResult.TooMany(missWait)
            : ShareOpenResult.Gone;

    // The recipe a code opens: nobody is the caller, and the author's name is kept only when the
    // link's switch is on and the author has not left. Null for an unknown or stopped code.
    private async Task<RecipeDetails?> FindSharedAsync(string code, CancellationToken cancellationToken)
    {
        var link = await database.ShareLinks.AsNoTracking().FirstOrDefaultAsync(l => l.Code == code, cancellationToken);
        if (link is null)
            return null;

        var recipe = await RecipeVisibility.WithDetails(RecipeVisibility.Visible(database.Recipes.AsNoTracking(), me: 0))
            .FirstOrDefaultAsync(r => r.Id == link.RecipeId, cancellationToken);
        if (recipe is null)
            return null;

        // The page never names the author of a copy's original, whatever the link's switch says.
        recipe.BasedOn = await RecipeOrigins.ReadAsync(database, recipe.Id, cancellationToken) is { } basedOn ? basedOn with { AuthorName = null } : null;

        // The author goes first: the translated copies are made from these details.
        var details = RecipeMapping.ToDetails(recipe, me: 0);
        if (!link.ShowAuthor)
        {
            details = details with { AuthorName = null };
        }
        return details with { Translated = await StoredTranslations.BuildAsync(database, recipe, details, cancellationToken) };
    }

    // Returns null when the caller can't see the recipe, else whether it is published.
    private async Task<bool?> ReadStateAsync(int recipeId, int me, CancellationToken cancellationToken) =>
        await RecipeVisibility.Visible(database.Recipes.AsNoTracking(), me)
            .Where(r => r.Id == recipeId)
            .Select(r => (bool?)(r.PublishedAt != null))
            .FirstOrDefaultAsync(cancellationToken);
}
