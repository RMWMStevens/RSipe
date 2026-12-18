using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib;
using RSipe.Lib.Accounts;

namespace RSipe.App.Tests;

/// <summary>
/// Who is signed in is asked again after a failure, on the shared schedule, until the answer settles it
/// (docs/features/accounts.md). The wait and the answers are fakes, so no test sleeps.
/// </summary>
public sealed class AccountRefreshTests
{
    private static readonly Me Ann = new(7, "Ann", "ann@example.com", UserRole.Member);

    private readonly FakeStorage _storage = new();
    private readonly Handler _handler = new();
    private readonly Status _status = new();
    private readonly List<TimeSpan> _waits = [];
    private readonly AccountStore _account;
    private readonly AccountRefresh _refresh;

    public AccountRefreshTests()
    {
        _account = Account(_storage);
        _refresh = new AccountRefresh(Api(_handler), _account, _status, NullLogger<AccountRefresh>.Instance) { Delay = Wait };
    }

    [Fact]
    public async Task StartAsync_ServerErrorsThenAnswer_AsksAgainOnTheSchedule()
    {
        _handler.Answers(HttpStatusCode.InternalServerError, HttpStatusCode.ServiceUnavailable, HttpStatusCode.BadGateway,
            HttpStatusCode.InternalServerError, HttpStatusCode.InternalServerError, HttpStatusCode.InternalServerError, HttpStatusCode.OK);

        await _refresh.StartAsync();

        Assert.Equal(7, _handler.Calls);
        Assert.Equal([2, 5, 15, 30, 60, 60], _waits.Select(wait => (int)wait.TotalSeconds));
        Assert.Equal(7, _account.Me!.Id);
        Assert.False(_refresh.Failed);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task StartAsync_401Or404AfterAFailure_SettlesAndStops(HttpStatusCode status)
    {
        _account.SignedIn(Ann);
        _handler.Answers(HttpStatusCode.InternalServerError, status, HttpStatusCode.InternalServerError);

        await _refresh.StartAsync();

        Assert.Equal(2, _handler.Calls);
        Assert.Equal(status == HttpStatusCode.Unauthorized ? AccountState.SignedOut : AccountState.Off, _account.State);
        Assert.False(_refresh.Failed);
    }

    [Fact]
    public async Task StartAsync_ABodyThatCannotBeRead_IsAFailure()
    {
        _handler.Answers(HttpStatusCode.OK);
        _handler.BadBodyCalls = 1;

        await _refresh.StartAsync();

        Assert.Equal(2, _handler.Calls);
        Assert.Single(_waits);
        Assert.Equal(7, _account.Me!.Id);
    }

    [Fact]
    public async Task StartAsync_TheApiIsUnreachableAfterAWait_PausesWithoutAsking()
    {
        _handler.Answers(HttpStatusCode.InternalServerError);
        _status.OnWait = () => _status.Unreachable = true;

        await _refresh.StartAsync();

        Assert.Equal(1, _handler.Calls);
        Assert.True(_refresh.Failed);
    }

    [Fact]
    public async Task ApiChanged_AfterAPause_AsksAgainAndStartsTheScheduleFromTheTop()
    {
        _handler.Answers(HttpStatusCode.InternalServerError);
        _status.OnWait = () => _status.Unreachable = true;
        await _refresh.StartAsync();
        _waits.Clear();
        _status.Unreachable = false;
        _status.OnWait = null;
        _handler.Answers(HttpStatusCode.InternalServerError, HttpStatusCode.OK);

        _status.Raise();
        await Until(() => _account.Me is not null);

        Assert.Equal([2], _waits.Select(wait => (int)wait.TotalSeconds));
        Assert.False(_refresh.Failed);
    }

    [Fact]
    public async Task ApiChanged_WhileTheAppKnowsWhoIsSignedIn_AsksNothing()
    {
        _handler.Answers(HttpStatusCode.OK);
        await _refresh.StartAsync();
        Assert.Equal(1, _handler.Calls);

        _status.Raise();
        await Task.Delay(30, TestContext.Current.CancellationToken);

        Assert.Equal(1, _handler.Calls);
    }

    [Fact]
    public async Task StartAsync_A429_WaitsForItsRetryAfterWhenThatIsLongerThanTheNextStep()
    {
        _handler.Answers(HttpStatusCode.TooManyRequests, HttpStatusCode.TooManyRequests, HttpStatusCode.OK);
        _handler.RetryAfter = TimeSpan.FromSeconds(45);

        await _refresh.StartAsync();

        // Each answer says 45 s, which is longer than the schedule's 2 s and 5 s.
        Assert.Equal([45, 45], _waits.Select(wait => (int)wait.TotalSeconds));
    }

    [Fact]
    public async Task StartAsync_A429WithAShortRetryAfter_KeepsTheSchedule()
    {
        _handler.Answers(HttpStatusCode.TooManyRequests, HttpStatusCode.OK);
        _handler.RetryAfter = TimeSpan.FromSeconds(1);

        await _refresh.StartAsync();

        Assert.Equal([2], _waits.Select(wait => (int)wait.TotalSeconds));
    }

    [Fact]
    public async Task MeAsync_NoAnswerInTime_IsFailed()
    {
        var silent = new Handler { Silent = true };

        var result = await Api(silent, TimeSpan.FromMilliseconds(100)).MeAsync();

        Assert.Equal(ApiOutcome.Failed, result.Outcome);
        Assert.Equal(1, silent.Calls);
    }

    [Fact]
    public void MeTimeout_Default_IsTheHealthChecksTenSeconds()
    {
        Assert.Equal(ApiStatus.RequestTimeout, Api(_handler).MeTimeout);
        Assert.Equal(TimeSpan.FromSeconds(10), Api(_handler).MeTimeout);
    }

    [Fact]
    public async Task StartAsync_AGoodHealthAnswerBeforeAFailedMe_StillLeadsToARetry()
    {
        // The health check answers first: its Changed comes while the first /me call is on its way.
        var gate = new TaskCompletionSource();
        _handler.Gate = gate.Task;
        _handler.Answers(HttpStatusCode.InternalServerError, HttpStatusCode.OK);
        var start = _refresh.StartAsync();
        await Until(() => _handler.Calls == 1);
        _status.Raise();

        gate.SetResult();
        await start;

        Assert.Equal(2, _handler.Calls);
        Assert.Equal(7, _account.Me!.Id);
    }

    [Fact]
    public async Task StartAsync_ALateAnswerAfterASignIn_IsDropped()
    {
        var gate = new TaskCompletionSource();
        _handler.Gate = gate.Task;
        _handler.Answers(HttpStatusCode.Unauthorized);
        var start = _refresh.StartAsync();
        await Until(() => _handler.Calls == 1);

        // The member signs in while the call is on its way: the 401 is older than the sign-in.
        _account.SignedIn(Ann);
        gate.SetResult();
        await start;

        Assert.True(_account.IsSignedIn);
        Assert.Equal(7, _account.Me!.Id);
        Assert.False(_refresh.Failed);
    }

    [Fact]
    public async Task StartAsync_ALateAnswerAfterASignOut_IsDropped()
    {
        _account.SignedIn(Ann);
        var gate = new TaskCompletionSource();
        _handler.Gate = gate.Task;
        _handler.Answers(HttpStatusCode.OK);
        var start = _refresh.StartAsync();
        await Until(() => _handler.Calls == 1);

        await _account.SignedOutAsync();
        gate.SetResult();
        await start;

        Assert.Equal(AccountState.SignedOut, _account.State);
        Assert.Null(_account.Me);
    }

    [Fact]
    public async Task StartAsync_AFirstAnswerThatWorks_AsksOnceAndWaitsForNothing()
    {
        _handler.Answers(HttpStatusCode.OK);

        await _refresh.StartAsync();

        Assert.Equal(1, _handler.Calls);
        Assert.Empty(_waits);
    }

    [Fact]
    public async Task StartAsync_ANewerRun_DropsTheAnswerOfTheOlderOne()
    {
        var gate = new TaskCompletionSource();
        _handler.Gate = gate.Task;
        _handler.Answers(HttpStatusCode.InternalServerError);
        var first = _refresh.StartAsync();
        await Until(() => _handler.Calls == 1);

        _handler.Answers(HttpStatusCode.OK);
        var second = _refresh.StartAsync();
        await Until(() => _handler.Calls == 2);
        gate.SetResult();
        await Task.WhenAll(first, second);

        // The older run's 500 is not a failure to act on: the newer run has its 200.
        Assert.False(_refresh.Failed);
        Assert.Equal(7, _account.Me!.Id);
        Assert.Equal(2, _handler.Calls);
    }

    private Task Wait(TimeSpan wait, CancellationToken cancellation)
    {
        _waits.Add(wait);
        _status.OnWait?.Invoke();
        cancellation.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    private static async Task Until(Func<bool> condition)
    {
        var until = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < until, "The condition did not come true in 5 seconds.");
            await Task.Delay(5);
        }
    }

    internal static AccountStore Account(FakeStorage storage)
    {
        var list = new RecipeListStore(storage);
        var food = new FoodRulesStore();
        var search = new RecipeSearchState();
        var find = new FindSearchState();
        return new AccountStore(storage, list, new RecipeEditor(), new StepTimerService(storage, NullLogger<StepTimerService>.Instance),
            new CookingStore(storage), search, find, food, new ShoppingStore(storage),
            new RecipeCopyStore(new FakeRecipeCopies(), NullLogger<RecipeCopyStore>.Instance), new RecipeMemory(),
            new EatingChoice(storage, food, list, search, find));
    }

    private static AccountApi Api(Handler handler, TimeSpan? timeout = null)
    {
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost") };
        return new AccountApi(http, NullLogger<AccountApi>.Instance, RecipeKit.Eating(http)) { MeTimeout = timeout ?? ApiStatus.RequestTimeout };
    }

    private sealed class Status() : ApiStatus(null!, null!, null!, NullLogger<ApiStatus>.Instance)
    {
        public bool Unreachable { get; set; }

        /// <summary>Runs inside each wait of the retry loop.</summary>
        public Action? OnWait { get; set; }

        public override bool IsUnreachable => Unreachable;

        public void Raise() => RaiseChanged();
    }

    // Answers /api/v1/me with the next status of the list; the last one repeats.
    private sealed class Handler : HttpMessageHandler
    {
        private HttpStatusCode[] _answers = [HttpStatusCode.OK];
        private int _next;

        public int Calls { get; private set; }

        public Task? Gate { get; set; }

        public bool Silent { get; init; }

        public TimeSpan? RetryAfter { get; set; }

        /// <summary>The first calls answer 200 with a body that is not JSON.</summary>
        public int BadBodyCalls { get; set; }

        public void Answers(params HttpStatusCode[] answers)
        {
            _answers = answers;
            _next = 0;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            if (Silent)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            var status = _answers[Math.Min(_next++, _answers.Length - 1)];
            if (Gate is { } gate && Calls == 1)
            {
                await gate;
            }

            var response = new HttpResponseMessage(status);
            if (status == HttpStatusCode.OK)
            {
                response.Content = Calls <= BadBodyCalls
                    ? new StringContent("not json", System.Text.Encoding.UTF8, "application/json")
                    : JsonContent.Create(new Me(7, "Ann", "ann@example.com", UserRole.Member), RSipeJsonContext.Default.Me);
            }
            if (RetryAfter is { } after)
            {
                response.Headers.RetryAfter = new RetryConditionHeaderValue(after);
            }

            return response;
        }
    }
}
