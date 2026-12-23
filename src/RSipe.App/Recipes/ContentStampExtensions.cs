using Microsoft.EntityFrameworkCore;
using RSipe.DAL;

namespace RSipe.App.Recipes;

public static class ContentStampExtensions
{
    /// <summary>
    /// Raises the recipe's <c>ContentStamp</c> by one: a photo or a contributed variation changed, or a member saved a translation correction, which leaves its
    /// <c>Version</c> alone. One SQL update, so two changes at once both count. Call it in the transaction of the change.
    /// </summary>
    public static Task<int> RaiseContentStampAsync(this RSipeDbContext database, int recipeId, CancellationToken cancellationToken) =>
        database.Recipes.Where(r => r.Id == recipeId)
            .ExecuteUpdateAsync(set => set.SetProperty(r => r.ContentStamp, r => r.ContentStamp + 1), cancellationToken);
}
