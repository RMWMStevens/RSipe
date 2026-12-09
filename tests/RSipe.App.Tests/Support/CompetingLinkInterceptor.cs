using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using RSipe.DAL.Entities;

namespace RSipe.App.Tests.Support;

/// <summary>
/// Saves a share link of its own, on another context, just before the first save of the context that
/// holds this interceptor. It acts as another member who makes the link at the same moment: only the
/// unique index on the recipe then stops the save.
/// </summary>
public sealed class CompetingLinkInterceptor(AppFactory app, int recipeId, int memberId) : SaveChangesInterceptor
{
    public bool Fired { get; private set; }

    /// <summary>The code of the competing link.</summary>
    public string Code { get; } = "competing-code-0000000";

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (!Fired)
        {
            Fired = true;
            await app.WithDatabaseAsync(async database =>
            {
                database.ShareLinks.Add(new ShareLink
                {
                    RecipeId = recipeId,
                    Code = Code,
                    ShowAuthor = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedById = memberId,
                });
                return await database.SaveChangesAsync(cancellationToken);
            });
        }

        return result;
    }
}
