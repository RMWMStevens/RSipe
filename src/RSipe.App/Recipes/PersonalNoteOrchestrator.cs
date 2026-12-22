using Microsoft.EntityFrameworkCore;
using RSipe.App.Groups;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.App.Recipes;

/// <summary>
/// The personal notes on recipes (docs/features/personal-notes.md). A member reads their own note and those a member of one
/// of their groups shares. Every read of a note goes through here, so who reads a note is decided in one place: the share
/// page and the save answers of a recipe read none.
/// </summary>
public sealed class PersonalNoteOrchestrator(RSipeDbContext database, TimeProvider clock)
{
    /// <summary>The notes <paramref name="me"/> reads on the recipe: their own first, then by the writer's name.</summary>
    internal static async Task<PersonalNote[]> ReadAsync(RSipeDbContext database, int recipeId, int me, CancellationToken cancellationToken)
    {
        var rows = await (
            from note in Readable(database, me)
            where note.RecipeId == recipeId
            join user in database.Users on note.UserId equals user.Id
            select new { note.UserId, user.DisplayName, note.Text, note.ForGroups, note.UpdatedAt }).ToListAsync(cancellationToken);
        var others = rows.Where(row => row.UserId != me).OrderByName(row => row.DisplayName, row => row.UserId);
        return
        [
            .. rows.Where(row => row.UserId == me).Concat(others)
                .Select(row => new PersonalNote(row.UserId == me ? null : row.DisplayName, row.Text, row.ForGroups, row.UpdatedAt)),
        ];
    }

    /// <summary>The <see cref="PersonalNoteRules.Stamp(IEnumerable{DateTime})"/> of each recipe with a note <paramref name="me"/> reads.</summary>
    internal static async Task<Dictionary<int, long>> StampsAsync(RSipeDbContext database, int me, CancellationToken cancellationToken)
    {
        var notes = await Readable(database, me).Select(note => new { note.RecipeId, note.UpdatedAt }).ToListAsync(cancellationToken);
        return notes.GroupBy(note => note.RecipeId).ToDictionary(group => group.Key, group => PersonalNoteRules.Stamp(group.Select(note => note.UpdatedAt)));
    }

    /// <summary>
    /// Saves the caller's note on a published recipe they may see, in place of the one they had. It changes neither the
    /// recipe's version nor its content stamp. Of two saves at the same time the last one stays. Ok gives the notes the caller
    /// reads on the recipe now.
    /// </summary>
    public async Task<(RecipeOutcome Outcome, IReadOnlyList<RuleError> Errors, PersonalNote[] Notes)> SaveAsync(int id, PersonalNoteSave save, int me, CancellationToken cancellationToken)
    {
        save = PersonalNoteRules.Clean(save);
        // BEGIN IMMEDIATE, so of two sends the second waits and finds the first one's row.
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        if (!await RecipeVisibility.Visible(database.Recipes, me).AnyAsync(recipe => recipe.Id == id && recipe.PublishedAt != null, cancellationToken))
            return (RecipeOutcome.NotFound, [], []);

        var errors = PersonalNoteRules.Check(save);
        if (errors.Count > 0)
            return (RecipeOutcome.Invalid, errors, []);

        var note = await database.RecipeNotes.FirstOrDefaultAsync(row => row.RecipeId == id && row.UserId == me, cancellationToken);
        if (note is null)
        {
            note = new RecipeNote { RecipeId = id, UserId = me };
            database.RecipeNotes.Add(note);
        }

        (note.Text, note.ForGroups, note.UpdatedAt) = (save.Text!, save.ForGroups, clock.GetUtcNow().UtcDateTime);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (RecipeOutcome.Ok, [], await ReadAsync(database, id, me, cancellationToken));
    }

    /// <summary>
    /// Deletes the caller's note on the recipe and gives the notes the caller still reads there. It deletes only the caller's
    /// own row and gives the same answer when there is none.
    /// </summary>
    public async Task<PersonalNote[]> DeleteAsync(int id, int me, CancellationToken cancellationToken)
    {
        await database.RecipeNotes.Where(note => note.RecipeId == id && note.UserId == me).ExecuteDeleteAsync(cancellationToken);
        return await ReadAsync(database, id, me, cancellationToken);
    }

    private static IQueryable<RecipeNote> Readable(RSipeDbContext database, int me)
    {
        var groupmates = GroupmateIds.Of(database, me);
        return database.RecipeNotes.AsNoTracking().Where(note => note.UserId == me || (note.ForGroups && groupmates.Contains(note.UserId)));
    }
}
