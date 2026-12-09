using Microsoft.EntityFrameworkCore;
using RSipe.App.Recipes;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Recipes;

namespace RSipe.App.Sharing;

/// <summary>
/// The share link actions behind the share panel, and the lookup behind the public page. Any member
/// who can see a published recipe makes, changes, renews and stops its one link. A recipe the caller
/// can't see (someone else's draft) counts as not found, as in <see cref="RecipeOrchestrator"/>.
/// </summary>
public sealed class ShareOrchestrator(RSipeDbContext database, TimeProvider clock)
{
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
            // Another member made the link at the same moment: the unique index let only that one in.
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
    /// The recipe a code opens, for the public page: nobody is the caller, and the author's name is
    /// kept only when the link's switch is on and the author has not left. Returns
    /// <see langword="null"/> for an unknown or stopped code.
    /// </summary>
    public async Task<RecipeDetails?> FindSharedAsync(string code, CancellationToken cancellationToken)
    {
        var link = await database.ShareLinks.AsNoTracking()
            .Include(l => l.Recipe).ThenInclude(r => r.Author)
            .Include(l => l.Recipe).ThenInclude(r => r.Ingredients).ThenInclude(line => line.Ingredient)
            .Include(l => l.Recipe).ThenInclude(r => r.Steps)
            .AsSplitQuery()
            .FirstOrDefaultAsync(l => l.Code == code && l.Recipe.PublishedAt != null, cancellationToken);
        if (link is null)
            return null;

        var details = RecipeOrchestrator.ToDetails(link.Recipe, me: 0);
        return link.ShowAuthor ? details : details with { AuthorName = null };
    }

    // Returns null when the caller can't see the recipe, else whether it is published.
    private async Task<bool?> ReadStateAsync(int recipeId, int me, CancellationToken cancellationToken) =>
        await database.Recipes.AsNoTracking()
            .Where(r => r.Id == recipeId && (r.PublishedAt != null || r.AuthorId == me))
            .Select(r => (bool?)(r.PublishedAt != null))
            .FirstOrDefaultAsync(cancellationToken);
}
