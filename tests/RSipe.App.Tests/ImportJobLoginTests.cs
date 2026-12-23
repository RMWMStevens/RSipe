using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Push;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Accounts;
using RSipe.Lib.Import;
using RSipe.Lib.Push;
using static RSipe.App.Tests.Support.PushKit;

namespace RSipe.App.Tests;

// What a photo import job needs a signed-in member for: the push when the read ends, and the deletion of the member's jobs
// when they leave. The push is sent in the background, so a test waits for the pushes it expects.
public sealed class ImportJobLoginTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Bas = "bas@example.com";

    private readonly FakeRecipeReader _reader = new();
    private readonly AppFactory _app;
    private readonly Dictionary<string, int> _mails = [];
    private HttpClient _mia = null!;
    private HttpClient _bas = null!;
    private int _basId;

    public ImportJobLoginTests() => _app = new AppFactory { LoginEnabled = true, RecipeReader = _reader };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        await _app.AddMemberAsync("Mia", Mia);
        _basId = await _app.AddMemberAsync("Bas", Bas);
        _mia = await SessionAsync(Mia);
        _bas = await SessionAsync(Bas);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    // One device of a member: a session of its own.
    private async Task<HttpClient> SessionAsync(string email)
    {
        _app.Clock.Advance(TimeSpan.FromMinutes(2));
        _mails[email] = _mails.GetValueOrDefault(email) + 1;
        return _app.ClientWithSession(await _app.SignInAsync(email, _mails[email]));
    }

    private Task WaitForPushesAsync(int count) =>
        ImportJobKit.WaitUntilAsync(() => _app.Push.Sent.Count >= count, $"{count} pushes");

    [Fact]
    public async Task Done_SendsOnePushToEveryDeviceWithPushOn_InItsLanguage_AndOpensHome()
    {
        var tablet = await SessionAsync(Bas);
        var noPush = await SessionAsync(Bas);
        await _bas.SubscribeAsync(Subscription(Endpoint + "-phone"));
        await tablet.SubscribeAsync(InviteSubscription(Endpoint + "-tablet", language: "nl"));
        await _mia.SubscribeAsync(Subscription(Endpoint + "-mia"));

        var id = await _bas.StartJobAsync(2);
        await WaitForPushesAsync(2);
        await _bas.WaitForJobAsync(id);

        var sent = _app.Push.Sent.Snapshot();
        Assert.Equal([Endpoint + "-phone", Endpoint + "-tablet"], sent.Select(push => push.Target.Endpoint).Order());
        var english = sent.Single(push => push.Target.Endpoint == Endpoint + "-phone");
        var dutch = sent.Single(push => push.Target.Endpoint == Endpoint + "-tablet");
        Assert.Equal(("Recipe ready to check", "Tomato soup", ImportNoticeOrchestrator.TimeToLive), (english.Title, english.Body, english.TimeToLive));
        Assert.Equal(("Recept klaar om te controleren", "Tomato soup"), (dutch.Title, dutch.Body));
        using var message = JsonDocument.Parse(english.Json);
        Assert.Equal($"rsipe-import-{id}", message.RootElement.GetProperty("tag").GetString());
        Assert.Equal("/app/", message.RootElement.GetProperty("opens").GetString());
        Assert.False(message.RootElement.TryGetProperty("invite", out _));
        _ = noPush;
    }

    [Theory]
    [InlineData(RecipeReadFailure.Unavailable)]
    [InlineData(RecipeReadFailure.CreditUsedUp)]
    [InlineData(RecipeReadFailure.Unauthorized)]
    public async Task Failed_SendsTheSameImportFailedPush_WhateverTheReason(RecipeReadFailure failure)
    {
        _reader.Failure = new RecipeReadException(failure, "failed");
        await _bas.SubscribeAsync(Subscription(Endpoint + "-phone"));
        var tablet = await SessionAsync(Bas);
        await tablet.SubscribeAsync(Subscription(Endpoint + "-tablet", language: "nl"));

        await _bas.StartJobAsync();
        await WaitForPushesAsync(2);

        var sent = _app.Push.Sent.Snapshot();
        Assert.Equal(
            [("Import failed", "Open RSipe to see why."), ("Import mislukt", "Open RSipe om te zien waarom.")],
            sent.Select(push => (push.Title, push.Body)).Order());
    }

    [Fact]
    public async Task Failed_AnUnexpectedExceptionFromTheReader_EndsTheJobFailedAndStillPushes()
    {
        _reader.Throws = new InvalidOperationException("Synthetic bug in the reader");
        await _bas.SubscribeAsync(Subscription(Endpoint + "-phone"));

        var job = await _bas.WaitForJobAsync(await _bas.StartJobAsync());
        await WaitForPushesAsync(1);

        Assert.Equal((ImportJobStatus.Failed, AiImportReason.Failed), (job.Status, job.Reason));
        var push = Assert.Single(_app.Push.Sent.Snapshot());
        Assert.Equal(("Import failed", "Open RSipe to see why."), (push.Title, push.Body));
    }

    [Fact]
    public async Task Done_AReadWithoutAName_SaysImportedRecipe()
    {
        _reader.Result = new RecipeReadResult(FakeRecipeReader.Soup with { Name = "" }, 2100, 410);
        await _bas.SubscribeAsync(Subscription(Endpoint + "-phone"));
        var tablet = await SessionAsync(Bas);
        await tablet.SubscribeAsync(Subscription(Endpoint + "-tablet", language: "nl"));

        await _bas.StartJobAsync();
        await WaitForPushesAsync(2);

        var sent = _app.Push.Sent.Snapshot();
        Assert.Equal(
            [("Geïmporteerd recept", "Recept klaar om te controleren"), ("Imported recipe", "Recipe ready to check")],
            sent.Select(push => (push.Body, push.Title)).Order());
    }

    [Fact]
    public async Task Done_ATextJobWhoseReadFailed_SendsTheDonePushWithTheParserName()
    {
        _reader.Failure = new RecipeReadException(RecipeReadFailure.RateLimited, "busy");
        await _bas.SubscribeAsync(Subscription(Endpoint + "-phone"));

        var job = await _bas.WaitForJobAsync(await _bas.StartTextJobAsync(ImportJobKit.ParsedText));
        await WaitForPushesAsync(1);

        Assert.Equal((ImportJobStatus.Done, AiImportReason.Busy), (job.Status, job.Reason));
        var push = Assert.Single(_app.Push.Sent.Snapshot());
        Assert.Equal(("Recipe ready to check", "Parser soup"), (push.Title, push.Body));
    }

    [Fact]
    public async Task Failed_ATextJobTheParserFoundNothingIn_SendsTheImportFailedPush()
    {
        _reader.Failure = new RecipeReadException(RecipeReadFailure.RateLimited, "busy");
        await _bas.SubscribeAsync(Subscription(Endpoint + "-phone"));

        var job = await _bas.WaitForJobAsync(await _bas.StartTextJobAsync(ImportJobKit.UnparsedText));
        await WaitForPushesAsync(1);

        Assert.Equal((ImportJobStatus.Failed, AiImportReason.NoRecipe), (job.Status, job.Reason));
        var push = Assert.Single(_app.Push.Sent.Snapshot());
        Assert.Equal(("Import failed", "Open RSipe to see why."), (push.Title, push.Body));
    }

    [Fact]
    public async Task Done_ForADeviceWhoseSessionEnded_OrWhoseSessionIsOld_SendsNoPush()
    {
        var signedOut = await SessionAsync(Bas);
        var old = await SessionAsync(Bas);
        await signedOut.SubscribeAsync(Subscription(Endpoint + "-signed-out"));
        await old.SubscribeAsync(Subscription(Endpoint + "-old"));
        await signedOut.PostAsync(AccountPaths.SignOut, content: null, Token);
        _app.Clock.Advance(RSipe.App.Login.Sessions.Lifetime + TimeSpan.FromDays(1));
        // Bas' current session opens the app now, so it is alive; the old device's session is of age.
        var current = (await _app.WithDatabaseAsync(database => database.Sessions.Where(session => session.UserId == _basId).OrderBy(session => session.Id).ToListAsync(Token)))[0];
        await _app.WithDatabaseAsync(database => database.Sessions.Where(session => session.Id == current.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(session => session.LastUsedAt, _app.Clock.GetUtcNow().UtcDateTime), Token));
        await _bas.SubscribeAsync(Subscription(Endpoint + "-now"));

        await _bas.StartJobAsync();
        await WaitForPushesAsync(1);
        await Task.Delay(100, Token);

        Assert.Equal(Endpoint + "-now", Assert.Single(_app.Push.Sent.Snapshot()).Target.Endpoint);
    }

    [Fact]
    public async Task Done_OneDeviceThatFails_DoesNotStopTheOthers_AndADroppedSubscriptionIsDeleted()
    {
        var tablet = await SessionAsync(Bas);
        await _bas.SubscribeAsync(Subscription(Endpoint + "-phone"));
        await tablet.SubscribeAsync(Subscription(Endpoint + "-tablet"));
        _app.Push.ThrowsFor = Endpoint + "-phone";
        _app.Push.Outcome = PushOutcome.Gone;

        var id = await _bas.StartJobAsync();
        await _bas.WaitForJobAsync(id);
        await WaitForPushesAsync(1);

        Assert.Equal(Endpoint + "-tablet", Assert.Single(_app.Push.Sent.Snapshot()).Target.Endpoint);
        await ImportJobKit.WaitUntilAsync(
            () => _app.WithDatabaseAsync(database => database.PushSubscriptions.CountAsync(Token)).Result == 1, "the dropped subscription to be deleted");
        Assert.Contains(_app.Logs.Lines, line => line.Contains($"Import notice for job {id}") && line.Contains("failed"));
    }

    [Fact]
    public async Task Done_TheJobStaysDone_WhenThePushFails()
    {
        await _bas.SubscribeAsync(Subscription(Endpoint + "-phone"));
        _app.Push.ThrowsFor = Endpoint + "-phone";

        var job = await _bas.WaitForJobAsync(await _bas.StartJobAsync());

        Assert.Equal(ImportJobStatus.Done, job.Status);
    }

    [Fact]
    public async Task Leave_DeletesTheMembersJobs_AndKeepsTheOthers()
    {
        var done = await _bas.StartJobAsync();
        await _bas.WaitForJobAsync(done);
        var other = await _mia.StartJobAsync();
        await _mia.WaitForJobAsync(other);

        Assert.Equal(HttpStatusCode.NoContent, (await _bas.DeleteAsync(AccountPaths.Me, Token)).StatusCode);

        await _app.WithDatabaseAsync(async database =>
        {
            Assert.Empty(await database.ImportJobs.Where(job => job.UserId == _basId).ToListAsync(Token));
            Assert.Single(await database.ImportJobs.ToListAsync(Token));
            return 0;
        });
        Assert.Single(await _mia.JobsAsync());
    }
}
