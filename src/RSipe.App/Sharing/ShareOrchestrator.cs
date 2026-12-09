using Microsoft.EntityFrameworkCore;
using RSipe.App.Login;
using RSipe.App.Recipes;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Recipes;

namespace RSipe.App.Sharing;

/// <summary>
/// The share link actions behind the share panel, and the lookup behind the public page. Any member
/// who can see a published recipe makes, changes, renews and stops its one link. A recipe the caller
/// can't see (someone else's draft) counts as not found, as in <see cref="RecipeOrchestrator"/>.
/// The public page's limits per client are kept here too.
/// </summary>
public sealed class ShareOrchestrator(RSipeDbContext database, TimeProvider clock, RequestLimits limits)
{
    /// <summary>The most shared pages one client key gets in an hour.</summary>
    public const int PagesPerHour = 120;

    /// <summary>The most unknown or stopped codes one client key may try in an hour.</summary>
    public const int MissesPerHour = 20;

    private static readonly TimeSpan Window = TimeSpan.FromHours(1);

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

        // One make at a time in this process, so two members at the same moment don't make EF log a failed save.
        await MakeLock.WaitAsync(cancellationToken);
        try
        {
            return await MakeUnlockedAsync(recipeId, me, showAuthor, cancellationToken);
        }
        finally
        {
            MakeLock.Release();
        }
    }

    private async Task<ShareResult> MakeUnlockedAsync(int recipeId, int me, bool showAuthor, CancellationToken cancellationToken)
    {
        var existing = await database.ShareLinks.AsNoTracking().FirstOrDefaultAsync(l => l.RecipeId == recipeId, cancellationToken);
        if (existing is not null)
            return new ShareResult(ShareOutcome.Ok, existing);

        var link = new ShareLink
        {
            RecipeId = recipeId,
            Code = ShareCode.New(),
            ShowAuthor = showAuthor,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
            CreatedById = me,
        };
        database.ShareLinks.Add(link);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            return new ShareResult(ShareOutcome.Created, link);
        }
        catch (DbUpdateException)
        {
            // Another process made the link at the same moment: the unique index let only that one in.
            database.Entry(link).State = EntityState.Detached;
            var first = await database.ShareLinks.AsNoTracking().FirstOrDefaultAsync(l => l.RecipeId == recipeId, cancellationToken);
            if (first is null)
                throw;
            return new ShareResult(ShareOutcome.Ok, first);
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

        link.Code = ShareCode.New();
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
        var missKey = $"share-miss:{clientKey}";
        var wait = limits.TryCount($"share:{clientKey}", PagesPerHour, Window) ?? limits.WaitFor(missKey, MissesPerHour, Window);
        if (wait is not null)
            return ShareOpenResult.TooMany(wait.Value);

        var recipe = ShareCode.HasShape(code) ? await FindSharedAsync(code, cancellationToken) : null;
        if (recipe is not null)
            return ShareOpenResult.Found(recipe);

        return limits.TryCount(missKey, MissesPerHour, Window) is { } missWait
            ? ShareOpenResult.TooMany(missWait)
            : ShareOpenResult.Gone;
    }

    // The recipe a code opens: nobody is the caller, and the author's name is kept only when the
    // link's switch is on and the author has not left. Null for an unknown or stopped code.
    private async Task<RecipeDetails?> FindSharedAsync(string code, CancellationToken cancellationToken)
    {
        var link = await database.ShareLinks.AsNoTracking().FirstOrDefaultAsync(l => l.Code == code, cancellationToken);
        if (link is null)
            return null;

        var recipe = await RecipeOrchestrator.WithDetails(RecipeOrchestrator.Visible(database.Recipes.AsNoTracking(), me: 0))
            .FirstOrDefaultAsync(r => r.Id == link.RecipeId, cancellationToken);
        if (recipe is null)
            return null;

        var details = RecipeOrchestrator.ToDetails(recipe, me: 0);
        return link.ShowAuthor ? details : details with { AuthorName = null };
    }

    // Returns null when the caller can't see the recipe, else whether it is published.
    private async Task<bool?> ReadStateAsync(int recipeId, int me, CancellationToken cancellationToken) =>
        await RecipeOrchestrator.Visible(database.Recipes.AsNoTracking(), me)
            .Where(r => r.Id == recipeId)
            .Select(r => (bool?)(r.PublishedAt != null))
            .FirstOrDefaultAsync(cancellationToken);
}
