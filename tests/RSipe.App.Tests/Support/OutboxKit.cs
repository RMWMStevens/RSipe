using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.Client.Scanning;
using RSipe.Client.Services;
using RSipe.Lib;
using RSipe.Lib.Accounts;
using RSipe.Lib.Photos;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests.Support;

/// <summary>An outbox over fake storage and a recipe API in memory that records each create and save.</summary>
internal sealed class OutboxKit
{
    public OutboxKit(bool signedIn = true)
    {
        var http = FakeFetch.Client(Server);
        var memory = new RecipeMemory();
        var copyStore = new RecipeCopyStore(new FakeRecipeCopies(), NullLogger<RecipeCopyStore>.Instance);
        var list = new RecipeListStore(Storage);
        Photos = new PendingPhotoStore(Storage, Files);
        Account = RecipeKit.Account(Storage, photos: Photos);
        if (signedIn)
        {
            Account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        }
        Store = RecipeKit.Device(Storage);
        Shopping = new ShoppingStore(Storage);
        Cooking = new CookingStore(Storage);
        Timers = new StepTimerService(Storage, NullLogger<StepTimerService>.Instance);
        Kept = new KeptIngredients(Storage, Clock);
        var recipes = Recipes = new RecipeApi(http, NullLogger<RecipeApi>.Instance, memory, RecipeKit.Eating(http), RecipeKit.Status(), Kept);
        var copies = Copies = new RecipeCopies(recipes, copyStore, list, Status, memory, Account, Store);
        Products = new ProductApi(http, NullLogger<ProductApi>.Instance, memory, Status);
        Outbox = new Outbox(
            Store,
            recipes,
            new ImportJobApi(http, NullLogger<ImportJobApi>.Instance, RecipeKit.Status()),
            new ImportApi(http, NullLogger<ImportApi>.Instance, RecipeKit.Status(), Kept),
            Kept,
            Status,
            Account,
            Editor,
            list,
            copies,
            Shopping,
            Cooking,
            GuestRules,
            Timers,
            Photos,
            Files,
            Clock);
    }

    public FakePhotoFiles Files { get; } = new();

    public PendingPhotoStore Photos { get; }

    public FakeStorage Storage { get; } = new();

    public FakeServer Server { get; } = new();

    public FakeStatus Status { get; } = new();

    public ManualClock Clock { get; } = new();

    public RecipeEditor Editor { get; } = new();

    public AccountStore Account { get; }

    public DeviceRecipeStore Store { get; }

    public ShoppingStore Shopping { get; }

    public CookingStore Cooking { get; }

    public GuestRulesStore GuestRules { get; } = new();

    public StepTimerService Timers { get; }

    public KeptIngredients Kept { get; }

    public Outbox Outbox { get; }

    public RecipeCopies Copies { get; }

    public RecipeApi Recipes { get; }

    public ProductApi Products { get; }

    /// <summary>Types a recipe with the name <paramref name="name"/> in the editor and saves it to the device, as the editor does.</summary>
    public int Keep(string name, int? id = null, int version = 0)
    {
        if (id is null || !Editor.Holds(id))
        {
            Editor.StartNew();
        }
        Editor.Draft!.Name = name;
        var (save, _) = Editor.ToSave();
        return Outbox.Keep(id, save, StoredForm.Of(Editor.Draft), version, isPublished: false, importJobId: null);
    }

    /// <summary>Waits for work the outbox does in the background.</summary>
    public static async Task WaitFor(Func<bool> done)
    {
        for (var tries = 0; !done() && tries < 1000; tries++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
        Assert.True(done());
    }

    public sealed class FakeStatus() : ApiStatus(null!, null!, null!, NullLogger<ApiStatus>.Instance)
    {
        public bool Unreachable { get; set; }

        public override bool IsUnreachable => Unreachable;

        /// <summary>Changes the state and tells those who follow it, as the health check does.</summary>
        public void Set(bool unreachable)
        {
            Unreachable = unreachable;
            RaiseChanged();
        }
    }

    /// <summary>A clock whose timers run only when a test moves it.</summary>
    public sealed class ManualClock : TimeProvider
    {
        private readonly List<ManualTimer> _timers = [];
        private DateTimeOffset _now = new(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new ManualTimer(callback, state, _now + dueTime);
            lock (_timers)
                _timers.Add(timer);
            return timer;
        }

        /// <summary>Moves the clock and runs each timer that is due then.</summary>
        public void Advance(TimeSpan time)
        {
            _now += time;
            ManualTimer[] due;
            lock (_timers)
            {
                due = [.. _timers.Where(timer => timer.Due <= _now)];
                _timers.RemoveAll(timer => timer.Due <= _now);
            }
            foreach (var timer in due)
            {
                timer.Run();
            }
        }

        private sealed class ManualTimer(TimerCallback callback, object? state, DateTimeOffset due) : ITimer
        {
            private bool _stopped;

            public DateTimeOffset Due => due;

            public void Run()
            {
                if (!_stopped)
                {
                    callback(state);
                }
            }

            public bool Change(TimeSpan dueTime, TimeSpan period) => true;

            public void Dispose() => _stopped = true;

            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }

    /// <summary>Answers a create with the id 41 and a save with the next version. <see cref="Answers"/> overrides the next calls.</summary>
    public sealed class FakeServer : HttpMessageHandler
    {
        public const int NewId = 41;

        private readonly List<string> _reads = [];

        public List<(HttpMethod Method, string Path, RecipeSave Save)> Sent { get; } = [];

        /// <summary>The status of each next call; null is no answer at all.</summary>
        public Queue<HttpStatusCode?> Answers { get; } = new();

        /// <summary>The version each create and save answers with; null is the next one after the save's.</summary>
        public int? AnswerVersion { get; set; }

        /// <summary>The Retry-After of each 429 in <see cref="Answers"/>, or none.</summary>
        public TimeSpan? RetryAfter { get; set; }

        /// <summary>Runs while a create or save is on its way.</summary>
        public Action? DuringCall { get; set; }

        /// <summary>Reads stay on their way until the test completes it.</summary>
        public TaskCompletionSource? HeldReads { get; set; }

        /// <summary>A product-photo call that stays on its way until the test answers it.</summary>
        public TaskCompletionSource<HttpResponseMessage>? HeldProductPhoto { get; set; }

        public List<string> ProductPhotoPaths { get; } = [];

        /// <summary>What a call without a body answers.</summary>
        public HttpStatusCode ReadStatus { get; set; } = HttpStatusCode.NotFound;

        /// <summary>The recipe a read of its own address answers with, over <see cref="ReadStatus"/>.</summary>
        public RecipeDetails? Recipe { get; set; }

        /// <summary>True when a call without a body went to <paramref name="path"/>.</summary>
        public bool HasRead(string path)
        {
            lock (_reads)
                return _reads.Contains(path);
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (request.Method == HttpMethod.Post && path.EndsWith($"/photos/{PhotoPaths.FromProductSegment}", StringComparison.Ordinal))
            {
                ProductPhotoPaths.Add(path);
                if (HeldProductPhoto is { } held)
                    return await held.Task;
            }

            // The calls that follow a landed save (the list, the copy of the recipe) get nothing.
            if (request.Content is null)
            {
                lock (_reads)
                    _reads.Add(request.RequestUri!.AbsolutePath);
                if (HeldReads is { } held)
                {
                    await held.Task;
                }
                if (Recipe is { } recipe && request.RequestUri!.AbsolutePath.EndsWith($"/recipes/{recipe.Id}", StringComparison.Ordinal))
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(recipe, RSipeJsonContext.Default.RecipeDetails) };
                return new HttpResponseMessage(ReadStatus);
            }

            var save = (await request.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeSave, cancellationToken))!;
            Sent.Add((request.Method, request.RequestUri!.AbsolutePath, save));
            var during = DuringCall;
            DuringCall = null;
            during?.Invoke();

            var status = Answers.Count > 0 ? Answers.Dequeue() : HttpStatusCode.OK;
            if (status is null)
                throw new HttpRequestException("No connection.");
            if (status == HttpStatusCode.TooManyRequests && RetryAfter is { } wait)
                return new HttpResponseMessage(status.Value) { Headers = { RetryAfter = new(wait) } };
            if (status != HttpStatusCode.OK)
                return new HttpResponseMessage(status.Value);

            var id = request.Method == HttpMethod.Post ? NewId : int.Parse(request.RequestUri.Segments[^1], System.Globalization.CultureInfo.InvariantCulture);
            var answer = RecipeKit.Details(id, AnswerVersion ?? save.Version + 1, save.Name) with { IsDraft = true };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(answer, RSipeJsonContext.Default.RecipeDetails) };
        }
    }
}
