using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RSipe.DAL;
using RSipe.DAL.Entities;

namespace RSipe.App.Recipes;

/// <summary>
/// What a member does with a recipe besides reading and writing it: opening its page (a view) and pinning it.
/// Both need a recipe the caller may see, and each row belongs to the caller alone. See docs/features/pins-and-views.md.
/// </summary>
public sealed class RecipeActivityOrchestrator(RSipeDbContext database, TimeProvider clock)
{
    /// <summary>
    /// Counts the caller's opening of the recipe page: one view per member, recipe and day (UTC). A second opening
    /// that day only moves the time of the last opening.
    /// </summary>
    public async Task<RecipeOutcome> CountViewAsync(int id, int me, CancellationToken cancellationToken)
    {
        if (!await CanSeeAsync(id, me, cancellationToken))
            return RecipeOutcome.NotFound;

        var now = clock.GetUtcNow().UtcDateTime;
        var day = DateOnly.FromDateTime(now);
        var updated = await database.RecipeViews
            .Where(view => view.RecipeId == id && view.UserId == me && view.Day == day)
            .ExecuteUpdateAsync(set => set.SetProperty(view => view.LastOpenedAt, now), cancellationToken);
        if (updated > 0)
            return RecipeOutcome.Ok;

        database.RecipeViews.Add(new RecipeView { RecipeId = id, UserId = me, Day = day, LastOpenedAt = now });
        await TrySaveAsync(cancellationToken);
        return RecipeOutcome.Ok;
    }

    /// <summary>Pins the recipe for the caller. A recipe that is pinned already stays as it is, with its time.</summary>
    public async Task<RecipeOutcome> PinAsync(int id, int me, CancellationToken cancellationToken)
    {
        if (!await CanSeeAsync(id, me, cancellationToken))
            return RecipeOutcome.NotFound;

        if (await database.RecipePins.AnyAsync(pin => pin.RecipeId == id && pin.UserId == me, cancellationToken))
            return RecipeOutcome.Ok;

        database.RecipePins.Add(new RecipePin { RecipeId = id, UserId = me, PinnedAt = clock.GetUtcNow().UtcDateTime });
        await TrySaveAsync(cancellationToken);
        return RecipeOutcome.Ok;
    }

    /// <summary>
    /// Removes the caller's pin. It deletes only the caller's own row and gives the same answer when there is none,
    /// so a pin on a recipe the caller cannot see can still be removed.
    /// </summary>
    public async Task UnpinAsync(int id, int me, CancellationToken cancellationToken) =>
        await database.RecipePins.Where(pin => pin.RecipeId == id && pin.UserId == me).ExecuteDeleteAsync(cancellationToken);

    private Task<bool> CanSeeAsync(int id, int me, CancellationToken cancellationToken) =>
        RecipeOrchestrator.Visible(database.Recipes, me).AnyAsync(recipe => recipe.Id == id, cancellationToken);

    // Two calls of the same member at the same moment: the unique index lets one row in, and that row is the
    // count. The recipe may also be gone between the check and the save; then nothing is stored. Both are a
    // constraint error (SQLITE_CONSTRAINT, 19). Any other failure, such as a locked database, is an error.
    private async Task TrySaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqliteException { SqliteErrorCode: SqliteConstraintError })
        {
        }
    }

    private const int SqliteConstraintError = 19;
}
