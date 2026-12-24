using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.AtHome;
using RSipe.App.Tests.Support;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.AtHome;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>
/// At home writes when another member's edit lands in the middle (R5): a count must not land on a row that
/// does not match the request, and a row removed before it is read back is no failure.
/// </summary>
public sealed class AtHomeOrchestratorTests : IAsyncLifetime
{
    private readonly AppFactory _app = new() { LoginEnabled = true };
    private int _mia;
    private int _salmon;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _mia = await _app.AddMemberAsync("Mia", "mia@example.com");
        _salmon = await _app.IngredientIdAsync("zalmfilet");
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    // R5: the row's pack changes between the read and the raise. The add goes on as a new row with the
    // requested pack; the count does not land on the changed row.
    [Fact]
    public async Task Add_TheRowChangedPacksInBetween_GoesOnAsANewRow()
    {
        var seeded = await SeedRowAsync(count: 1, packAmount: 250);
        await using var database = NewContext(new EditBeforeRaise(() => ChangePackAsync(seeded.Id, 500)));

        var result = await AddAsync(database, count: 2);

        Assert.Equal(AtHomeOutcome.Created, result.Outcome);
        var rows = await RowsAsync();
        Assert.Equal(2, rows.Count);
        Assert.Equal(1, rows[0].Count);
        Assert.Equal(500, rows[0].PackAmount);
        Assert.Equal(2, rows[1].Count);
        Assert.Equal(250, rows[1].PackAmount);
    }

    // R5: the count would pass the maximum on the row as read, but the row changed packs in between. The add
    // goes on as a new row instead of answering TooMany for a row that does not match the request.
    [Fact]
    public async Task Add_TheRowChangedPacksAtTheCountMax_GoesOnAsANewRow()
    {
        var seeded = await SeedRowAsync(count: 98, packAmount: 250);
        await using var database = NewContext(new EditBeforeRaise(() => ChangePackAsync(seeded.Id, 500)));

        var result = await AddAsync(database, count: 3);

        Assert.Equal(AtHomeOutcome.Created, result.Outcome);
        var rows = await RowsAsync();
        Assert.Equal(2, rows.Count);
        Assert.Equal(98, rows[0].Count);
        Assert.Equal(3, rows[1].Count);
        Assert.Equal(250, rows[1].PackAmount);
    }

    // R5: the row still matches the request and only the count stands in the way: TooMany.
    [Fact]
    public async Task Add_TheRowStillMatchesAtTheCountMax_IsTooMany()
    {
        await SeedRowAsync(count: 98, packAmount: 250);
        await using var database = NewContext();

        var result = await AddAsync(database, count: 3);

        Assert.Equal(AtHomeOutcome.Invalid, result.Outcome);
        Assert.Equal(new RuleError("count", RecipeRule.TooMany), result.Rule);
        Assert.Single(await RowsAsync());
    }

    // R5: a change merges a row into the row it now equals, and that row changes packs between the read and the
    // merge. Nothing is merged: the count does not land on a row with another pack.
    [Fact]
    public async Task Update_TheTwinChangedPacksInBetween_MergesNothing()
    {
        var changed = await SeedRowAsync(count: 2, packAmount: 250);
        var twin = await SeedRowAsync(count: 1, packAmount: 500);
        await using var database = NewContext(new EditBeforeTransaction(() => ChangePackAsync(twin.Id, 750)));

        var result = await Orchestrator(database).UpdateAsync(_mia, null, changed.Id, new AtHomeUpdateRequest(500, Unit.Gram, true), Token);

        Assert.Equal(AtHomeOutcome.Invalid, result.Outcome);
        var rows = await RowsAsync();
        Assert.Equal(["2 of 250", "1 of 750"], rows.Select(row => $"{row.Count} of {row.PackAmount}"));
    }

    // Another member removes the row right after the write and before it is read back: no such item, not a failure.
    [Theory]
    [InlineData("add")]
    [InlineData("step")]
    [InlineData("change")]
    [InlineData("merge")]
    public async Task Write_TheRowRemovedBeforeItIsReadBack_IsNotFound(string action)
    {
        var seeded = await SeedRowAsync(count: 2, packAmount: 250);
        var twin = action == "merge" ? await SeedRowAsync(count: 1, packAmount: 500) : null;
        var written = twin?.Id ?? seeded.Id;
        await using var database = NewContext(new RemoveBeforeReadBack(() => RemoveRowAsync(written)));
        var orchestrator = Orchestrator(database);

        var result = action switch
        {
            "add" => await AddAsync(database, count: 1),
            "step" => await orchestrator.StepAsync(_mia, null, seeded.Id, new AtHomeStepRequest(1), Token),
            _ => await orchestrator.UpdateAsync(_mia, null, seeded.Id, new AtHomeUpdateRequest(500, Unit.Gram, true), Token),
        };

        Assert.Equal(AtHomeOutcome.NotFound, result.Outcome);
    }

    private RSipeDbContext NewContext(params IInterceptor[] interceptors) => _app.NewContext(interceptors);

    private AtHomeOrchestrator Orchestrator(RSipeDbContext database) =>
        new(database, TimeProvider.System, new AtHomeRemovals(TimeProvider.System), NullLogger<AtHomeOrchestrator>.Instance);

    private Task<AtHomeResult> AddAsync(RSipeDbContext database, int count) =>
        Orchestrator(database)
            .AddAsync(_mia, null, new AtHomeAddRequest(_salmon, null, 250, Unit.Gram, true, count), Token);

    private Task<AtHomeRow> SeedRowAsync(int count, int packAmount) =>
        _app.WithDatabaseAsync(async database =>
        {
            var row = new AtHomeRow
            {
                OwnerId = _mia,
                IngredientId = _salmon,
                Count = count,
                PackAmount = packAmount,
                PackUnit = Unit.Gram,
                InFreezer = true,
                CreatedAt = new DateTime(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc),
            };
            database.AtHomeItems.Add(row);
            await database.SaveChangesAsync(Token);
            return row;
        });

    private Task<List<AtHomeRow>> RowsAsync() =>
        _app.WithDatabaseAsync(async database => await database.AtHomeItems.OrderBy(row => row.Id).ToListAsync(Token));

    // The other member's edit: the row's pack changes while the add is on its way.
    private Task ChangePackAsync(int rowId, int packAmount) =>
        _app.WithDatabaseAsync(async database =>
        {
            await database.AtHomeItems.Where(row => row.Id == rowId)
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.PackAmount, packAmount), Token);
            return 0;
        });

    private Task RemoveRowAsync(int rowId) =>
        _app.WithDatabaseAsync(async database =>
        {
            await database.AtHomeItems.Where(row => row.Id == rowId).ExecuteDeleteAsync(Token);
            return 0;
        });

    // Runs the other member's edit right before the merge's transaction starts: once it holds the write lock,
    // nothing else can write.
    private sealed class EditBeforeTransaction(Func<Task> edit) : DbTransactionInterceptor
    {
        public override async ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(
            DbConnection connection, TransactionStartingEventData eventData, InterceptionResult<DbTransaction> result, CancellationToken cancellationToken = default)
        {
            await edit();
            return result;
        }
    }

    // Runs the other member's removal after the write, right before the first SELECT that follows it.
    private sealed class RemoveBeforeReadBack(Func<Task> remove) : DbCommandInterceptor
    {
        private bool _wrote;
        private bool _done;

        public override ValueTask<int> NonQueryExecutedAsync(
            DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            _wrote |= command.CommandText.StartsWith("UPDATE", StringComparison.Ordinal);
            return ValueTask.FromResult(result);
        }

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            // Not inside the merge's transaction, which holds the write lock.
            if (_wrote && !_done && command.Transaction is null)
            {
                _done = true;
                await remove();
            }

            return result;
        }
    }

    // Runs the other member's edit right before the raise's UPDATE reaches the database, so the row changes
    // between the add's read and its raise.
    private sealed class EditBeforeRaise(Func<Task> edit) : DbCommandInterceptor
    {
        private bool _done;

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!_done && command.CommandText.StartsWith("UPDATE", StringComparison.Ordinal))
            {
                _done = true;
                await edit();
            }

            return result;
        }
    }
}
