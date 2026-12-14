using Microsoft.EntityFrameworkCore.Diagnostics;

namespace RSipe.App.Tests.Support;

/// <summary>
/// Runs an action right before a database context saves, to play the other call that stores its row
/// first, or to make the save fail. Add it with <see cref="AppFactory.NewContext"/>.
/// </summary>
public sealed class BeforeSave(Action action) : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        action();
        return ValueTask.FromResult(result);
    }
}
