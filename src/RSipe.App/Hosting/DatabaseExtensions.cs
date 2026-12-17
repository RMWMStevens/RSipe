using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RSipe.DAL;

namespace RSipe.App.Hosting;

public static class DatabaseExtensions
{
    private const int SqliteConstraintError = 19;

    /// <summary>
    /// Saves the changes and lets a unique-index or foreign-key clash (SQLITE_CONSTRAINT, 19) pass: another call
    /// stored the same row first, or the row the change points to is gone. Any other failure, such as a locked
    /// database, is an error.
    /// </summary>
    public static async Task SaveIgnoringConstraintAsync(this RSipeDbContext database, CancellationToken cancellationToken)
    {
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsConstraintError(exception))
        {
        }
    }

    /// <summary>Returns true when the save failed on a unique-index or foreign-key clash (SQLITE_CONSTRAINT, 19), not on another failure.</summary>
    internal static bool IsConstraintError(DbUpdateException exception) =>
        exception.InnerException is SqliteException { SqliteErrorCode: SqliteConstraintError };
}
