using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Tests.Support;
using RSipe.App.Week;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.AtHome;
using RSipe.Lib.Week;
using static RSipe.App.Tests.Support.WeekKit;

namespace RSipe.App.Tests;

/// <summary>
/// The ready-to-eat items and notes on a day: what is left to plan (R26, R27), "Eaten" and its Undo (R28), notes (R29),
/// edit and removal (R30), and who may (R32). Mia and Bas share the group "Home", which is their default; Cleo is in no
/// group. The test clock stands at 8 December 2026.
/// </summary>
public sealed class DayEntryApiTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Bas = "bas@example.com";
    private const string Cleo = "cleo@example.com";
    private const string Pizza = "Frozen pizza";

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _mia = null!;
    private HttpClient _bas = null!;
    private HttpClient _cleo = null!;
    private int _miaId;
    private int _group;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _miaId = await _app.AddMemberAsync("Mia", Mia);
        var bas = await _app.AddMemberAsync("Bas", Bas);
        await _app.AddMemberAsync("Cleo", Cleo);
        _mia = _app.ClientWithSession(await _app.SignInAsync(Mia));
        _bas = _app.ClientWithSession(await _app.SignInAsync(Bas));
        _cleo = _app.ClientWithSession(await _app.SignInAsync(Cleo));
        _group = await CreateGroupAsync(_mia, "Home");
        await GroupKit.JoinAsync(_mia, _bas, _group, bas, Token);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    // Puts rows of one name on the group's list, or on a member's own.
    private Task SeedAsync(int count, string name = Pizza, int? owner = null) =>
        _app.WithDatabaseAsync(async database =>
        {
            database.AtHomeItems.Add(new AtHomeRow { GroupId = owner is null ? _group : null, OwnerId = owner, Name = name, Count = count, CreatedAt = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc) });
            await database.SaveChangesAsync(Token);
            return 0;
        });

    private Task<List<int>> CountsAsync() =>
        _app.WithDatabaseAsync(database => database.AtHomeItems.OrderBy(row => row.Id).Select(row => row.Count).ToListAsync(Token));

    private static async Task<ReadyItem[]> ReadyAsync(HttpClient client) =>
        (await client.GetFromJsonAsync(DayEntryPaths.Ready, RSipeJsonContext.Default.ReadyItemArray, Token))!;

    private Task<HttpResponseMessage> PostAsync(HttpClient client, DayEntryRequest request) =>
        client.PostAsJsonAsync(DayEntryPaths.Entries, request, RSipeJsonContext.Default.DayEntryRequest, Token);

    private static async Task<DayEntry> ReadAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.DayEntry, Token))!;

    private async Task<DayEntry> AddReadyAsync(int count, DateOnly? day = null)
    {
        var item = Assert.Single(await ReadyAsync(_mia));
        var response = await PostAsync(_mia, new DayEntryRequest(_group, day ?? Today, null, item.Id, count));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ReadAsync(response);
    }

    private async Task<DayEntry> AddNoteAsync(HttpClient client, int? group, string text = "Takeaway", DateOnly? day = null)
    {
        var response = await PostAsync(client, new DayEntryRequest(group, day ?? Today, text, null, null));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ReadAsync(response);
    }

    private async Task<DayEntry[]> ListAsync(HttpClient client, int? group, DateOnly? from = null) =>
        (await client.GetFromJsonAsync(DayEntryPaths.Range(group, from ?? Today, (from ?? Today).AddDays(6)), RSipeJsonContext.Default.DayEntryArray, Token))!;

    private Task<HttpResponseMessage> UpdateAsync(HttpClient client, int id, DayEntryChange change) =>
        client.PutAsJsonAsync(DayEntryPaths.Entry(id), change, RSipeJsonContext.Default.DayEntryChange, Token);

    private static Task<HttpResponseMessage> EatAsync(HttpClient client, int id) => client.PostAsync(DayEntryPaths.Eaten(id), null, Token);

    private static Task<HttpResponseMessage> UneatAsync(HttpClient client, int id) => client.DeleteAsync(DayEntryPaths.Eaten(id), Token);

    [Fact]
    public async Task Ready_IsWhatTheDefaultListHas_LessWhatIsPlannedFromTodayOn()
    {
        await SeedAsync(2);
        await SeedAsync(3);
        await SeedAsync(5, "Soup", _miaId);

        // One on a past day, which does not count, and two from today on.
        await AddReadyAsync(1, Today.AddDays(-1));
        await AddReadyAsync(2);

        var item = Assert.Single(await ReadyAsync(_bas));
        Assert.Equal((Pizza, 3), (item.Name, item.Left));
        // Cleo's own list is empty.
        Assert.Empty(await ReadyAsync(_cleo));
    }

    [Fact]
    public async Task Create_AReadyToEatItem_TakesAtMostWhatIsLeft()
    {
        await SeedAsync(2);
        var item = Assert.Single(await ReadyAsync(_mia));

        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(_mia, new DayEntryRequest(_group, Today, null, item.Id, 3))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(_mia, new DayEntryRequest(_group, Today, null, item.Id, 0))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(_cleo, new DayEntryRequest(null, Today, null, item.Id, 1))).StatusCode);

        var entry = await AddReadyAsync(2);

        Assert.Equal((Pizza, 2, false), (entry.Text, entry.Count, entry.Eaten));
        Assert.Empty(await ReadyAsync(_mia));
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(_mia, new DayEntryRequest(_group, Today.AddDays(1), null, item.Id, 1))).StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("See https://example.com")]
    [InlineData("Call 0612345678")]
    [InlineData("x@example.com")]
    [InlineData("A note that is far too long to fit, because a note has 60 chars")]
    [InlineData("Two\nlines")]
    public async Task Create_ANoteThatBreaksTheRule_Is400(string text) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(_mia, new DayEntryRequest(_group, Today, text, null, null))).StatusCode);

    [Fact]
    public async Task Create_ANote_NeedsNothingAtHome_AndShowsOnItsPlanAndDay()
    {
        var note = await AddNoteAsync(_mia, _group, "  Takeaway  ");

        Assert.Equal(("Takeaway", (int?)null), (note.Text, note.Count));
        Assert.Equal(note, Assert.Single(await ListAsync(_bas, _group)));
        Assert.Empty(await ListAsync(_mia, null));
        Assert.Empty(await ListAsync(_mia, _group, Today.AddDays(7)));
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(_mia, new DayEntryRequest(_group, Today.AddDays(WeekRules.WindowDays + 1), "Takeaway", null, null))).StatusCode);
    }

    [Fact]
    public async Task Undo_OfARemoval_ThatCouldNotSave_CanBeTriedAgain()
    {
        var note = await AddNoteAsync(_mia, null);
        await _mia.DeleteAsync(DayEntryPaths.Entry(note.Id), Token);
        await ExecuteAsync("CREATE TRIGGER NoEntries BEFORE INSERT ON DayEntries BEGIN SELECT RAISE(ABORT, 'no'); END");

        var failed = await Record.ExceptionAsync(async () =>
            (await _mia.PostAsync(DayEntryPaths.Restore(note.Id), null, Token)).EnsureSuccessStatusCode());
        await ExecuteAsync("DROP TRIGGER NoEntries");

        Assert.NotNull(failed);
        Assert.Equal(HttpStatusCode.OK, (await _mia.PostAsync(DayEntryPaths.Restore(note.Id), null, Token)).StatusCode);
    }

    private Task<int> ExecuteAsync(string sql) =>
        _app.WithDatabaseAsync(database => database.Database.ExecuteSqlRawAsync(sql, Token));

    [Fact]
    public async Task Edit_APastEntryMovedToTodayOn_TakesAtMostWhatIsLeft()
    {
        await SeedAsync(2);
        var past = await AddReadyAsync(2, Today.AddDays(-1));
        await AddReadyAsync(2);

        Assert.Equal(HttpStatusCode.BadRequest, (await UpdateAsync(_mia, past.Id, new DayEntryChange(Today.AddDays(1), null, 2))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await UpdateAsync(_mia, past.Id, new DayEntryChange(Today.AddDays(-2), null, 2))).StatusCode);
    }

    [Fact]
    public async Task AnInvitedMember_GetsNoEntries()
    {
        var note = await AddNoteAsync(_mia, _group);
        var ina = await _app.AddMemberAsync("Ina", "ina@example.com");
        await _app.WithDatabaseAsync(async database =>
        {
            database.GroupMembers.Add(new GroupMember { GroupId = _group, UserId = ina, AddedAt = DateTime.UtcNow });
            await database.SaveChangesAsync(Token);
            return 0;
        });
        var invited = _app.ClientWithSession(await _app.SignInAsync("ina@example.com"));

        Assert.Equal(HttpStatusCode.NotFound, (await invited.GetAsync(DayEntryPaths.Range(_group, Today, Today), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(invited, new DayEntryRequest(_group, Today, "Hi", null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await invited.DeleteAsync(DayEntryPaths.Entry(note.Id), Token)).StatusCode);
    }

    [Fact]
    public async Task WithoutASignIn_TheCallsAreRefused()
    {
        var anonymous = _app.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(DayEntryPaths.Ready, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(DayEntryPaths.Range(null, Today, Today), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostAsync(anonymous, new DayEntryRequest(null, Today, "Hi", null, null))).StatusCode);
    }

    [Fact]
    public async Task Entries_ForAPlanThatIsNotTheCallers_Are404()
    {
        var note = await AddNoteAsync(_mia, _group);
        var own = await AddNoteAsync(_mia, null, "Lunch out");

        Assert.Equal(HttpStatusCode.NotFound, (await _cleo.GetAsync(DayEntryPaths.Range(_group, Today, Today), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(_cleo, new DayEntryRequest(_group, Today, "Hi", null, null))).StatusCode);
        foreach (var (client, id) in new[] { (_cleo, note.Id), (_bas, own.Id) })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await UpdateAsync(client, id, new DayEntryChange(Today, "Mine", null))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync(DayEntryPaths.Entry(id), Token)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await EatAsync(client, id)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await UneatAsync(client, id)).StatusCode);
        }

        // Another member cannot put a removed entry of someone's own plan back.
        await _mia.DeleteAsync(DayEntryPaths.Entry(own.Id), Token);
        Assert.Equal(HttpStatusCode.NotFound, (await _bas.PostAsync(DayEntryPaths.Restore(own.Id), null, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _mia.PostAsync(DayEntryPaths.Restore(own.Id), null, Token)).StatusCode);
    }

    [Fact]
    public async Task Eaten_TakesTheNumberOffOnce_AndUndoPutsItBack()
    {
        await SeedAsync(3);
        var entry = await AddReadyAsync(2);

        // Two members at the same moment.
        var responses = await Task.WhenAll(EatAsync(_mia, entry.Id), EatAsync(_bas, entry.Id));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.True((await ReadAsync(responses[0])).Eaten);
        Assert.Equal([1], await CountsAsync());

        Assert.False((await ReadAsync(await UneatAsync(_bas, entry.Id))).Eaten);
        await UneatAsync(_mia, entry.Id);
        Assert.Equal([3], await CountsAsync());
    }

    [Fact]
    public async Task Eaten_WithFewerAtHomeThanPlanned_TakesWhatIsThere_AndUndoPutsBackThat()
    {
        await SeedAsync(3);
        var entry = await AddReadyAsync(3);
        await _app.WithDatabaseAsync(database => database.AtHomeItems.ExecuteUpdateAsync(set => set.SetProperty(row => row.Count, 1), Token));

        await EatAsync(_mia, entry.Id);

        // The row is used up, so it goes off the list.
        Assert.Empty(await CountsAsync());

        await UneatAsync(_mia, entry.Id);
        Assert.Equal([1], await CountsAsync());
    }

    [Fact]
    public async Task Eaten_WorksOnTheDayAndSixDaysAfter_AndOnlyForAReadyToEatItem()
    {
        await SeedAsync(3);
        var later = await AddReadyAsync(1, Today.AddDays(3));
        var past = await AddReadyAsync(1, Today.AddDays(-6));
        var old = await AddReadyAsync(1, Today.AddDays(-9));
        var note = await AddNoteAsync(_mia, _group);

        Assert.Equal(HttpStatusCode.BadRequest, (await EatAsync(_mia, later.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await EatAsync(_mia, old.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await EatAsync(_mia, note.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await EatAsync(_mia, past.Id)).StatusCode);
        Assert.Equal([2], await CountsAsync());
    }

    [Fact]
    public async Task Edit_ChangesTheDayAndTextOrNumber_WithinWhatIsLeft()
    {
        await SeedAsync(3);
        var entry = await AddReadyAsync(1);
        var note = await AddNoteAsync(_mia, _group);

        Assert.Equal(HttpStatusCode.BadRequest, (await UpdateAsync(_bas, entry.Id, new DayEntryChange(Today, null, 4))).StatusCode);
        var moved = await ReadAsync(await UpdateAsync(_bas, entry.Id, new DayEntryChange(Today.AddDays(1), null, 3)));
        var renamed = await ReadAsync(await UpdateAsync(_bas, note.Id, new DayEntryChange(Today.AddDays(2), "Eating at Kim's", null)));
        Assert.Equal((Today.AddDays(1), (int?)3), (moved.Day, moved.Count));
        Assert.Equal((Today.AddDays(2), "Eating at Kim's"), (renamed.Day, renamed.Text));

        // An eaten item's number stays; its day can change.
        Assert.Equal(HttpStatusCode.OK, (await UpdateAsync(_mia, entry.Id, new DayEntryChange(Today, null, 3))).StatusCode);
        await EatAsync(_mia, entry.Id);
        Assert.Equal(HttpStatusCode.BadRequest, (await UpdateAsync(_mia, entry.Id, new DayEntryChange(Today, null, 2))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await UpdateAsync(_mia, entry.Id, new DayEntryChange(Today.AddDays(-1), null, 3))).StatusCode);
    }

    [Fact]
    public async Task Remove_AnEatenEntry_PutsNothingBack_AndItsUndoBringsItBackAsEaten()
    {
        await SeedAsync(3);
        var entry = await AddReadyAsync(2);
        await EatAsync(_mia, entry.Id);

        Assert.Equal(HttpStatusCode.NoContent, (await _mia.DeleteAsync(DayEntryPaths.Entry(entry.Id), Token)).StatusCode);
        Assert.Empty(await ListAsync(_mia, _group));
        Assert.Equal([1], await CountsAsync());

        var back = await ReadAsync(await _bas.PostAsync(DayEntryPaths.Restore(entry.Id), null, Token));
        Assert.True(back.Eaten);
        Assert.Equal(HttpStatusCode.NotFound, (await _mia.PostAsync(DayEntryPaths.Restore(entry.Id), null, Token)).StatusCode);

        await UneatAsync(_mia, back.Id);
        Assert.Equal([3], await CountsAsync());
    }

    [Fact]
    public async Task APlan_HoldsAtMostItsMaximum()
    {
        await _app.WithDatabaseAsync(async database =>
        {
            for (var index = 0; index < DayEntryRules.PlanMax; index++)
            {
                database.DayEntries.Add(new DayEntryRow { GroupId = _group, Day = Today, Text = "Takeaway", CreatedAt = DateTime.UtcNow });
            }

            await database.SaveChangesAsync(Token);
            return 0;
        });

        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(_mia, new DayEntryRequest(_group, Today, "One more", null, null))).StatusCode);
    }

    [Fact]
    public async Task Sweep_DeletesTheEntriesOfADayMoreThan12MonthsBack()
    {
        await _app.WithDatabaseAsync(async database =>
        {
            foreach (var day in new[] { new DateOnly(2025, 12, 7), new DateOnly(2025, 12, 8) })
            {
                database.DayEntries.Add(new DayEntryRow { OwnerId = _miaId, Day = day, Text = "Takeaway", CreatedAt = DateTime.UtcNow });
            }

            await database.SaveChangesAsync(Token);
            return 0;
        });

        await _app.Services.GetRequiredService<WeekMealSweepService>().SweepOnceAsync(Token);

        var left = await _app.WithDatabaseAsync(database => database.DayEntries.Select(row => row.Day).ToListAsync(Token));
        Assert.Equal([new DateOnly(2025, 12, 8)], left);
    }

    [Fact]
    public async Task AGroupThatGoes_TakesItsEntries()
    {
        await AddNoteAsync(_mia, _group);
        await AddNoteAsync(_mia, null, "Mine");

        await _app.WithDatabaseAsync(database => database.Groups.Where(row => row.Id == _group).ExecuteDeleteAsync(Token));

        var left = await _app.WithDatabaseAsync(database => database.DayEntries.Select(row => row.Text).ToListAsync(Token));
        Assert.Equal(["Mine"], left);
    }

    [Fact]
    public async Task Calls_LogNothingOfTheTextOrTheNames()
    {
        await SeedAsync(3);
        var entry = await AddReadyAsync(1);
        var note = await AddNoteAsync(_mia, _group, "Takeaway from Kim");
        await ReadyAsync(_mia);
        await ListAsync(_mia, _group);
        await UpdateAsync(_mia, note.Id, new DayEntryChange(Today, "Dinner at Kim", null));
        await PostAsync(_mia, new DayEntryRequest(_group, Today, "Takeaway https://example.com", null, null));
        await EatAsync(_mia, entry.Id);
        await UneatAsync(_mia, entry.Id);
        await _mia.DeleteAsync(DayEntryPaths.Entry(note.Id), Token);
        await _mia.PostAsync(DayEntryPaths.Restore(note.Id), null, Token);

        foreach (var secret in new[] { "pizza", "Takeaway", "Kim" })
        {
            Assert.DoesNotContain(_app.Logs.Lines, line => line.Contains(secret, StringComparison.OrdinalIgnoreCase));
        }
    }
}
