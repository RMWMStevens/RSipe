using Microsoft.EntityFrameworkCore;
using RSipe.App.AtHome;
using RSipe.App.Groups;
using RSipe.App.Hosting;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Groups;
using RSipe.Lib.Recipes;
using RSipe.Lib.Week;

namespace RSipe.App.Week;

/// <summary>The outcome of an action on a day's entry, with the entry when the action gives one back.</summary>
public sealed record DayEntryResult(WeekOutcome Outcome, DayEntry? Entry = null, string? Problem = null)
{
    public static DayEntryResult NotFound { get; } = new(WeekOutcome.NotFound);

    public static DayEntryResult Full { get; } = new(WeekOutcome.Full);

    public static DayEntryResult Invalid(string problem) => new(WeekOutcome.Invalid, Problem: problem);
}

/// <summary>
/// The ready-to-eat items and notes on a day of a week plan. Who may see and change one is as for a meal of that plan.
/// A ready-to-eat item keeps which At home list it came from: "Eaten" takes it off that list, and an Undo puts it back.
/// Every change that counts runs in one transaction, which SQLite gives to one writer at a time, so two members who tap
/// together count once. A log line names ids only, never an entry's text. See docs/features/day-entries.md.
/// </summary>
public sealed class DayEntryOrchestrator(RSipeDbContext database, TimeProvider clock, DayEntryRemovals removals, ILogger<DayEntryOrchestrator> logger)
{
    /// <summary>
    /// The entries of one plan from <paramref name="from"/> to <paramref name="to"/>, by day and then the order they were
    /// put on it, or <see langword="null"/> when <paramref name="groupId"/> is a group the caller is not in.
    /// </summary>
    public async Task<DayEntry[]?> ListAsync(int me, int? groupId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        if (groupId is { } group && !await GroupOrchestrator.IsMemberAsync(database, group, me, cancellationToken))
            return null;

        var rows = await PlanOf(me, groupId).AsNoTracking().Where(row => row.Day >= from && row.Day <= to)
            .OrderBy(row => row.Day).ThenBy(row => row.Id).ToListAsync(cancellationToken);
        return [.. rows.Select(ToEntry)];
    }

    /// <summary>
    /// The ready-to-eat items of the caller's At home list (the default group's, or their own without one) with the number
    /// not planned yet from today on, on any plan. An item with nothing left is not listed.
    /// </summary>
    public async Task<ReadyItem[]> ReadyAsync(int me, CancellationToken cancellationToken)
    {
        var group = await AtHomeOrchestrator.DefaultListAsync(database, me, cancellationToken);
        var owner = group is null ? me : (int?)null;
        var rows = await ReadyRowsOf(group, owner).AsNoTracking()
            .OrderBy(row => row.CreatedAt).ThenBy(row => row.Id).ToListAsync(cancellationToken);
        var planned = await PlannedAsync(group, owner, null, cancellationToken);
        return [.. rows.GroupBy(row => row.Name!, StringComparer.OrdinalIgnoreCase)
            .Select(named => new ReadyItem(named.First().Id, named.First().Name!, named.Sum(row => row.Count) - planned.GetValueOrDefault(named.Key)))
            .Where(item => item.Left > 0)];
    }

    /// <summary>
    /// Puts a ready-to-eat item of the caller's list, or a note, on a day of the group's plan, or of the caller's own with
    /// no group. A ready-to-eat item takes at most the number that is not planned yet.
    /// </summary>
    public async Task<DayEntryResult> CreateAsync(int me, DayEntryRequest request, CancellationToken cancellationToken)
    {
        if (request.GroupId is { } group && !await GroupOrchestrator.IsMemberAsync(database, group, me, cancellationToken))
            return DayEntryResult.NotFound;

        if (!DayEntryRules.AllowsDay(request.Day, Today()))
            return DayEntryResult.Invalid("day");

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var row = new DayEntryRow
        {
            GroupId = request.GroupId,
            OwnerId = request.GroupId is null ? me : null,
            Day = request.Day,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
        if (request.ItemId is { } itemId)
        {
            var list = await AtHomeOrchestrator.DefaultListAsync(database, me, cancellationToken);
            var owner = list is null ? me : (int?)null;
            var name = await ReadyRowsOf(list, owner).Where(item => item.Id == itemId).Select(item => item.Name).FirstOrDefaultAsync(cancellationToken);
            if (name is null)
                return DayEntryResult.NotFound;

            if (request.Count is not { } count || count < 1 || count > await LeftAsync(list, owner, name, null, cancellationToken))
                return DayEntryResult.Invalid("count");

            (row.Text, row.Count, row.ListGroupId, row.ListOwnerId) = (name, count, list, owner);
        }
        else
        {
            if (DayEntryRules.TextProblem(request.Text) is not null || request.Count is not null)
                return DayEntryResult.Invalid("text");

            row.Text = GroupRules.Clean(request.Text);
        }

        if (await PlanOf(me, request.GroupId).CountAsync(cancellationToken) >= DayEntryRules.PlanMax)
            return DayEntryResult.Full;

        database.DayEntries.Add(row);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Day entry {EntryId} created by user {UserId}", row.Id, me);
        return new DayEntryResult(WeekOutcome.Created, ToEntry(row));
    }

    /// <summary>
    /// Changes the day and a note's text, or the day and the number of a ready-to-eat item. A higher number, or a move
    /// from a past day to today or later, needs that many to be left; the number of an eaten item stays.
    /// </summary>
    public async Task<DayEntryResult> UpdateAsync(int id, int me, DayEntryChange change, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var row = await FindAsync(id, me, cancellationToken);
        if (row is null)
            return DayEntryResult.NotFound;

        if (!DayEntryRules.AllowsDay(change.Day, Today()))
            return DayEntryResult.Invalid("day");

        if (row.Count is { } current)
        {
            if (change.Count is not { } count || count < 1 || count != current && row.Taken is not null)
                return DayEntryResult.Invalid("count");

            // A past day's entry counts for nothing, so a move to today or later takes from what is left, as a higher number does.
            var today = Today();
            var takesMore = count > current || row.Taken is null && row.Day < today && change.Day >= today;
            if (takesMore && count > await LeftAsync(row.ListGroupId, row.ListOwnerId, row.Text, row.Id, cancellationToken))
                return DayEntryResult.Invalid("count");

            row.Count = count;
        }
        else
        {
            if (DayEntryRules.TextProblem(change.Text) is not null || change.Count is not null)
                return DayEntryResult.Invalid("text");

            row.Text = GroupRules.Clean(change.Text);
        }

        row.Day = change.Day;
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Day entry {EntryId} edited by user {UserId}", id, me);
        return new DayEntryResult(WeekOutcome.Ok, ToEntry(row));
    }

    /// <summary>Removes an entry. What "Eaten" took stays off At home.</summary>
    public async Task<WeekOutcome> DeleteAsync(int id, int me, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var row = await FindAsync(id, me, cancellationToken);
        if (row is null)
            return WeekOutcome.NotFound;

        database.DayEntries.Remove(row);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        removals.Add(row);
        logger.LogInformation("Day entry {EntryId} deleted by user {UserId}", id, me);
        return WeekOutcome.Ok;
    }

    /// <summary>Puts back an entry that was just removed, as it was. The answer carries a new id.</summary>
    public async Task<DayEntryResult> RestoreAsync(int id, int me, CancellationToken cancellationToken)
    {
        if (removals.Find(id) is not { } held || !await ReachesAsync(held, me, cancellationToken) || !removals.Take(id))
            return DayEntryResult.NotFound;

        // A save that fails holds the entry again, so a next try finds it.
        try
        {
            // The list it came from may be gone by now.
            var listGroup = held.ListGroupId is { } group && await database.Groups.AnyAsync(row => row.Id == group, cancellationToken) ? group : (int?)null;
            var listOwner = held.ListOwnerId is { } owner && await database.Users.AnyAsync(user => user.Id == owner && user.LeftAt == null, cancellationToken) ? owner : (int?)null;
            var row = new DayEntryRow
            {
                GroupId = held.GroupId,
                OwnerId = held.OwnerId,
                Day = held.Day,
                Text = held.Text,
                Count = held.Count,
                ListGroupId = listGroup,
                ListOwnerId = listOwner,
                Taken = held.Taken,
                CreatedAt = held.CreatedAt,
            };
            database.DayEntries.Add(row);
            await database.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Day entry {EntryId} put back as {NewId} by user {UserId}", id, row.Id, me);
            return new DayEntryResult(WeekOutcome.Ok, ToEntry(row));
        }
        catch
        {
            removals.Add(held);
            throw;
        }
    }

    /// <summary>
    /// Marks a ready-to-eat item as eaten, on its day and the 6 after it, and takes its number off the list it came from,
    /// at most what is there. An item that is eaten already is answered as it is, so two members take it off once.
    /// </summary>
    public async Task<DayEntryResult> EatAsync(int id, int me, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var row = await FindAsync(id, me, cancellationToken);
        if (row is null)
            return DayEntryResult.NotFound;

        if (row.Count is not { } need)
            return DayEntryResult.Invalid("item");

        if (row.Taken is not null)
            return new DayEntryResult(WeekOutcome.Ok, ToEntry(row));

        // One day of room at each end, as for Cooked: a device's today can differ from the server's.
        if (!CookedRules.Allows(row.Day, Today()))
            return DayEntryResult.Invalid("day");

        var taken = 0;
        foreach (var item in await NamedAsync(row.ListGroupId, row.ListOwnerId, row.Text, cancellationToken))
        {
            var count = Math.Min(need - taken, item.Count);
            if (count == 0)
                break;

            taken += count;
            if (count == item.Count)
            {
                database.AtHomeItems.Remove(item);
            }
            else
            {
                item.Count -= count;
            }
        }

        row.Taken = taken;
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Day entry {EntryId} eaten, by user {UserId}", id, me);
        return new DayEntryResult(WeekOutcome.Ok, ToEntry(row));
    }

    /// <summary>
    /// Undo of "Eaten": puts back exactly what it took, on the list it came from, also when the item is off that list.
    /// The list's row limit and count limit do not stop it.
    /// </summary>
    public async Task<DayEntryResult> UneatAsync(int id, int me, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var row = await FindAsync(id, me, cancellationToken);
        if (row is null)
            return DayEntryResult.NotFound;

        if (row.Taken is not { } taken)
            return new DayEntryResult(WeekOutcome.Ok, ToEntry(row));

        if (taken > 0 && (row.ListGroupId is not null || row.ListOwnerId is not null))
        {
            var items = await NamedAsync(row.ListGroupId, row.ListOwnerId, row.Text, cancellationToken);
            if (items.Count > 0)
            {
                items[0].Count += taken;
            }
            else
            {
                database.AtHomeItems.Add(new AtHomeRow { GroupId = row.ListGroupId, OwnerId = row.ListOwnerId, Name = row.Text, Count = taken, CreatedAt = clock.GetUtcNow().UtcDateTime });
            }
        }

        row.Taken = null;
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Day entry {EntryId} not eaten after all, by user {UserId}", id, me);
        return new DayEntryResult(WeekOutcome.Ok, ToEntry(row));
    }

    /// <summary>
    /// For a member who leaves the app: deletes their own plan's entries, and takes their own list off the entries of
    /// other plans, so no Undo puts anything back on it. Their row stays, so the database's cascade does not do it.
    /// </summary>
    internal static async Task LeaveAsync(RSipeDbContext database, int userId, CancellationToken cancellationToken)
    {
        await database.DayEntries.Where(row => row.OwnerId == userId).ExecuteDeleteAsync(cancellationToken);
        await database.DayEntries.Where(row => row.ListOwnerId == userId)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.ListOwnerId, (int?)null), cancellationToken);
    }

    private DateOnly Today() => AmsterdamTime.Today(clock);

    private IQueryable<DayEntryRow> PlanOf(int me, int? groupId) =>
        database.DayEntries.Where(row => groupId == null ? row.OwnerId == me : row.GroupId == groupId);

    private Task<DayEntryRow?> FindAsync(int id, int me, CancellationToken cancellationToken) =>
        database.DayEntries.FirstOrDefaultAsync(row => row.Id == id && (row.OwnerId == me
            || database.GroupMembers.Any(member => member.GroupId == row.GroupId && member.UserId == me && member.AcceptedAt != null)), cancellationToken);

    private async Task<bool> ReachesAsync(DayEntryRow row, int me, CancellationToken cancellationToken) =>
        row.OwnerId == me || row.GroupId is { } group && await GroupOrchestrator.IsMemberAsync(database, group, me, cancellationToken);

    // The ready-to-eat rows of one At home list; a list that is gone has none.
    private IQueryable<AtHomeRow> ReadyRowsOf(int? listGroup, int? listOwner) =>
        database.AtHomeItems.Where(row => row.IngredientId == null
            && (listGroup != null ? row.GroupId == listGroup : listOwner != null && row.OwnerId == listOwner));

    // The rows of one name, capitals aside, oldest first. A list holds at most 100 rows, so the comparison runs in memory.
    private async Task<List<AtHomeRow>> NamedAsync(int? listGroup, int? listOwner, string name, CancellationToken cancellationToken) =>
        [.. (await ReadyRowsOf(listGroup, listOwner).OrderBy(row => row.CreatedAt).ThenBy(row => row.Id).ToListAsync(cancellationToken))
            .Where(row => string.Equals(row.Name, name, StringComparison.OrdinalIgnoreCase))];

    // What the list has of the name, less what is planned from today on and not eaten, on any plan.
    private async Task<int> LeftAsync(int? listGroup, int? listOwner, string name, int? except, CancellationToken cancellationToken)
    {
        var total = (await NamedAsync(listGroup, listOwner, name, cancellationToken)).Sum(row => row.Count);
        return total - (await PlannedAsync(listGroup, listOwner, except, cancellationToken)).GetValueOrDefault(name);
    }

    private async Task<Dictionary<string, int>> PlannedAsync(int? listGroup, int? listOwner, int? except, CancellationToken cancellationToken)
    {
        var today = Today();
        var planned = await database.DayEntries.AsNoTracking()
            .Where(row => (listGroup != null ? row.ListGroupId == listGroup : listOwner != null && row.ListOwnerId == listOwner)
                && row.Day >= today && row.Taken == null && row.Count != null && row.Id != except)
            .Select(row => new { row.Text, row.Count })
            .ToListAsync(cancellationToken);
        return planned.GroupBy(row => row.Text, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(named => named.Key, named => named.Sum(row => row.Count!.Value), StringComparer.OrdinalIgnoreCase);
    }

    private static DayEntry ToEntry(DayEntryRow row) => new(row.Id, row.GroupId, row.Day, row.Text, row.Count, row.Taken is not null);
}
