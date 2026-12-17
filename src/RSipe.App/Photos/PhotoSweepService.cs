using Microsoft.EntityFrameworkCore;
using RSipe.App.Hosting;
using RSipe.DAL;

namespace RSipe.App.Photos;

/// <summary>
/// Runs <see cref="PhotoFiles.Sweep"/> once a day, the first time a few minutes after the start, so
/// the start does no disk work. A failed sweep is logged; the next day's sweep still runs.
/// </summary>
public sealed class PhotoSweepService(IServiceScopeFactory scopes, PhotoFiles files, TimeProvider clock, ILogger<PhotoSweepService> logger) : DailySweepService
{
    /// <summary>Sweeps once. A failure is logged, not thrown.</summary>
    public override async Task SweepOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<RSipeDbContext>();
            var referenced = await database.RecipePhotos.AsNoTracking().Select(p => p.FileName).ToHashSetAsync(StringComparer.Ordinal, cancellationToken);
            if (referenced.Count == 0 && files.HoldsPhotos())
            {
                logger.LogWarning("Photo sweep skipped: no photo row exists while the photo folder holds photos");
                return;
            }

            var deleted = files.Sweep(referenced, clock.GetUtcNow());
            if (deleted > 0)
            {
                logger.LogInformation("Photo sweep deleted {Photos} photos nobody names for 30 days", deleted);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Photo sweep failed");
        }
    }
}
