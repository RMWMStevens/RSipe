using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Groups;
using RSipe.App.Hosting;
using RSipe.App.Push;
using RSipe.App.Tests.Support;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Groups;

namespace RSipe.App.Tests;

/// <summary>
/// Two invites of the same person at the same moment: the second one reaches the unique index, which is not an error
/// (<c>SaveIgnoringConstraintAsync</c>). A test of the API can't make that moment, so these call the orchestrator.
/// </summary>
public sealed class GroupInviteRaceTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Bas = "bas@example.com";

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private int _miaId;
    private int _basId;
    private int _groupId;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _miaId = await _app.AddMemberAsync("Mia", Mia);
        _basId = await _app.AddMemberAsync("Bas", Bas);
        var mia = _app.ClientWithSession(await _app.SignInAsync(Mia));
        var created = await mia.PostAsJsonAsync(GroupPaths.Groups, new GroupRequest("Home"), RSipeJsonContext.Default.GroupRequest, Token);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        _groupId = (await created.Content.ReadFromJsonAsync(RSipeJsonContext.Default.GroupSummary, Token))!.Id;
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private static GroupOrchestrator Orchestrator(RSipeDbContext database, InviteNoticeQueue notices) =>
        new(database, TimeProvider.System, notices, new RequestLimits(TimeProvider.System), NullLogger<GroupOrchestrator>.Instance);

    [Fact]
    public async Task AddMember_AnotherCallInvitedTheSamePersonFirst_IsNotAnError_AndKeepsOneRow()
    {
        var other = new BeforeSave(() =>
        {
            using var second = _app.NewContext();
            second.GroupMembers.Add(new GroupMember { GroupId = _groupId, UserId = _basId, AddedAt = DateTime.UtcNow });
            second.SaveChanges();
        });
        await using var database = _app.NewContext(other);

        var notices = new InviteNoticeQueue();
        var result = await Orchestrator(database, notices)
            .AddMemberAsync(_groupId, _miaId, _basId, Token);

        Assert.Equal(GroupOutcome.Ok, result.Outcome);
        Assert.True(notices.IsEmpty);
        Assert.Equal(2, await _app.WithDatabaseAsync(verify => verify.GroupMembers.CountAsync(row => row.GroupId == _groupId, Token)));
        Assert.Equal(1, await _app.WithDatabaseAsync(verify => verify.GroupMembers.CountAsync(row => row.GroupId == _groupId && row.UserId == _basId, Token)));
    }

    [Fact]
    public async Task AddMember_TheSaveFailsForAnotherReason_ReachesTheCaller()
    {
        var failing = new BeforeSave(() => throw new DbUpdateException("The disk is full.", new IOException("disk full")));
        await using var database = _app.NewContext(failing);

        await Assert.ThrowsAsync<DbUpdateException>(async () =>
            await Orchestrator(database, new InviteNoticeQueue()).AddMemberAsync(_groupId, _miaId, _basId, Token));
        Assert.Equal(1, await _app.WithDatabaseAsync(verify => verify.GroupMembers.CountAsync(row => row.GroupId == _groupId, Token)));
    }
}
