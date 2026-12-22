using System.Net;
using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib.Shopping;

namespace RSipe.App.Tests;

/// <summary>A save kept on the device (docs/features/offline-drafts.md): what is sent, and what the device keeps.</summary>
public sealed class OutboxTests
{
    private readonly OutboxKit _kit = new();

    [Fact]
    public async Task SendAsync_NewRecipe_GoesOnUnderTheServersId()
    {
        var id = _kit.Keep("Soup");
        _kit.Shopping.Set(id, 4);
        (int Old, int New)? created = null;
        _kit.Outbox.Created += (old, sent) => created = (old, sent);

        var result = await _kit.Outbox.SendAsync(id);

        Assert.True(id < 0);
        Assert.True(result.IsOk);
        var (method, _, save) = Assert.Single(_kit.Server.Sent);
        Assert.Equal(HttpMethod.Post, method);
        Assert.NotNull(save.CreateKey);
        Assert.Empty(_kit.Store.All);
        Assert.Equal(OutboxKit.FakeServer.NewId, _kit.Store.SentAs(id));
        Assert.Equal((id, OutboxKit.FakeServer.NewId), created);
        Assert.Equal(OutboxKit.FakeServer.NewId, Assert.Single(_kit.Shopping.Picks).RecipeId);
    }

    [Fact]
    public async Task SendAsync_NoAnswer_SendsTheSameCreateAgain()
    {
        var id = _kit.Keep("Soup");
        _kit.Server.Answers.Enqueue(null);

        var first = await _kit.Outbox.SendAsync(id);
        var second = await _kit.Outbox.SendAsync(id);

        Assert.False(first.IsOk);
        Assert.True(second.IsOk);
        Assert.Equal(2, _kit.Server.Sent.Count);
        Assert.Equal(_kit.Server.Sent[0].Save.CreateKey, _kit.Server.Sent[1].Save.CreateKey);
    }

    [Fact]
    public async Task SendAsync_SavedAgainAfterNoAnswer_SendsTheOldBodyFirst_ThenTheNewOnTheFirstVersion()
    {
        var id = _kit.Keep("Soup");
        _kit.Server.Answers.Enqueue(null);
        await _kit.Outbox.SendAsync(id);
        _kit.Keep("Tomato soup", id);

        await _kit.Outbox.SendAsync(id);

        Assert.Equal(["Soup", "Soup", "Tomato soup"], _kit.Server.Sent.Select(sent => sent.Save.Name));
        Assert.Equal(HttpMethod.Put, _kit.Server.Sent[2].Method);
        Assert.Equal(1, _kit.Server.Sent[2].Save.Version);
        Assert.Empty(_kit.Store.All);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, DeviceProblem.Refused)]
    [InlineData(HttpStatusCode.RequestEntityTooLarge, DeviceProblem.TooLarge)]
    [InlineData(HttpStatusCode.Conflict, DeviceProblem.Changed)]
    [InlineData(HttpStatusCode.NotFound, DeviceProblem.Gone)]
    public async Task SendAsync_Refused_KeepsTheSaveAndSendsItNoMore(HttpStatusCode status, DeviceProblem problem)
    {
        var id = _kit.Keep("Soup", id: 7, version: 3);
        _kit.Server.Answers.Enqueue(status);

        await _kit.Outbox.SendAsync(id);
        await _kit.Outbox.SendAllAsync();

        Assert.Single(_kit.Server.Sent);
        var kept = Assert.Single(_kit.Store.All);
        Assert.Equal(problem, kept.Problem);
        Assert.Equal("Soup", kept.Queued?.Name);
        Assert.False(kept.IsWaiting);
    }

    [Fact]
    public async Task SendAsync_SavedDuringTheCall_SendsTheNewerOneToo()
    {
        var id = _kit.Keep("Soup", id: 7, version: 3);
        _kit.Server.DuringCall = () => _kit.Keep("Tomato soup", id, version: 3);

        await _kit.Outbox.SendAsync(id);

        Assert.Equal(["Soup", "Tomato soup"], _kit.Server.Sent.Select(sent => sent.Save.Name));
        Assert.Equal([3, 4], _kit.Server.Sent.Select(sent => sent.Save.Version));
        Assert.Empty(_kit.Store.All);
    }

    [Fact]
    public async Task SendAsync_Unreachable_CallsNothing()
    {
        var id = _kit.Keep("Soup");
        _kit.Status.Unreachable = true;

        var result = await _kit.Outbox.SendAsync(id);

        Assert.False(result.IsOk);
        Assert.Empty(_kit.Server.Sent);
        Assert.True(Assert.Single(_kit.Store.All).IsWaiting);
    }

    [Fact]
    public async Task SendAllAsync_SendsTheOldestFirst()
    {
        _kit.Keep("First", id: 7, version: 1);
        _kit.Keep("Second", id: 8, version: 1);

        await _kit.Outbox.SendAllAsync();

        Assert.Equal(["First", "Second"], _kit.Server.Sent.Select(sent => sent.Save.Name));
    }

    [Fact]
    public void KeepTyping_SurvivesAReload_AndDiscardDropsIt()
    {
        _kit.Editor.StartNew();
        _kit.Editor.Draft!.Name = "Half a soup";

        _kit.Outbox.KeepTyping();
        var reloaded = RecipeKit.Device(_kit.Storage);

        Assert.Equal("Half a soup", reloaded.Find(DeviceRecipe.Typing)?.Form.Name);
        _kit.Outbox.Discard(id: null);
        Assert.Empty(_kit.Store.All);
    }

    [Fact]
    public void Keep_AfterTyping_TakesTheTypedRecipesPlace()
    {
        _kit.Editor.StartNew();
        _kit.Editor.Draft!.Name = "Soup";
        _kit.Outbox.KeepTyping();
        var key = _kit.Store.Find(DeviceRecipe.Typing)!.CreateKey;

        var id = _kit.Keep("Soup");

        var kept = Assert.Single(_kit.Store.All);
        Assert.Equal(id, kept.Id);
        Assert.Equal(key, kept.CreateKey);
    }
}
