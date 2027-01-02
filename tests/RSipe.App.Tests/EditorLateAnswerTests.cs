using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Tests.Support;
using RSipe.Client.Pages.Editor;
using RSipe.Client.Resources;
using RSipe.Client.Services;
using RSipe.Lib;
using RSipe.Lib.Photos;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>
/// Delayed photo calls prove that an old answer cannot change a newer draft or pick, while the same draft keeps going
/// when its recipe id moves (docs/features/recipe-editor.md).
/// </summary>
public sealed class EditorLateAnswerTests
{
    private static readonly PhotoInfo SentPhoto = new("new.avif", 800, 600, 400, 300);

    [Fact]
    public async Task SaveAsync_KeepThenFollowSent_KeepsThePhotoAndSendsItOnce()
    {
        await using var fixture = await Fixture.CreateAsync();
        var (kit, page) = fixture;
        kit.Editor.StartNew();
        kit.Editor.Draft!.Name = "Soup";
        kit.Editor.Dish.Pick("dish", "blob:dish", 800, 600);
        kit.Files.SlowKeep = new TaskCompletionSource<bool>();
        kit.Files.Slow = new TaskCompletionSource<string>();
        var save = page.Save();
        await OutboxKit.WaitFor(() => kit.Files.KeepHandles.Count == 1);
        var localId = kit.Editor.Id!.Value;

        try
        {
            kit.Store.MarkSent(localId, OutboxKit.FakeServer.NewId);
            kit.Editor.FollowSent(kit.Store.SentAs);
            kit.Files.SlowKeep.SetResult(true);
            await OutboxKit.WaitFor(() => kit.Server.Sent.Count == 1 && kit.Files.Uploaded.Count >= 1);

            Assert.Equal(OutboxKit.FakeServer.NewId, kit.Editor.Id);
            Assert.Null(kit.Editor.Dish.PickedHandle);
            Assert.Single(kit.Files.Uploaded);
            Assert.Single(kit.Photos.All);
            Assert.Null(page.PhotoText);
        }
        finally
        {
            kit.Files.SlowKeep.TrySetResult(true);
            kit.Files.Slow.TrySetResult(kit.Files.Answer);
        }

        Assert.True(await save);
        await OutboxKit.WaitFor(() => kit.Photos.All.Count == 0);
        Assert.Equal(PhotoPaths.Upload(OutboxKit.FakeServer.NewId, PhotoKind.Dish), Assert.Single(kit.Files.Uploaded));
    }

    [Fact]
    public async Task SaveAsync_NewerPickDuringKeep_LeavesTheNewPickAndSendsNothing()
    {
        await using var fixture = await Fixture.CreateAsync();
        var (kit, page) = fixture;
        kit.Editor.StartNew();
        kit.Editor.Draft!.Name = "Soup";
        kit.Editor.Dish.Pick("old", "blob:old", 800, 600);
        kit.Files.SlowKeep = new TaskCompletionSource<bool>();
        var save = page.Save();
        await OutboxKit.WaitFor(() => kit.Files.KeepHandles.Count == 1);

        kit.Editor.Dish.Pick("new", "blob:new", 800, 600);
        kit.Files.SlowKeep.SetResult(true);

        Assert.False(await save);
        Assert.Equal("new", kit.Editor.Dish.PickedHandle);
        Assert.Single(kit.Photos.All);
        Assert.Empty(kit.Server.Sent);
        Assert.Empty(kit.Files.Uploaded);
        Assert.Null(page.PhotoText);
    }

    [Fact]
    public async Task RetryPhotosAsync_SameDraftGetsANewId_SendsTheNextPhotoAndRefreshesTheNewId()
    {
        await using var fixture = await Fixture.CreateAsync();
        var (kit, page) = fixture;
        Load(kit, 7);
        kit.Editor.Draft!.Source = SourceKind.Product;
        kit.Editor.Dish.Pick("dish", "blob:dish", 800, 600);
        kit.Editor.Box.Pick("box", "blob:box", 800, 600);
        kit.Files.Slow = new TaskCompletionSource<string>();
        var retry = page.Retry();
        await OutboxKit.WaitFor(() => kit.Files.Uploaded.Count == 1);
        var slow = kit.Files.Slow;

        try
        {
            kit.Editor.Saved(RecipeKit.Details(OutboxKit.FakeServer.NewId));
            ReleaseUpload(kit, slow);
            await retry;
            await Refreshed(kit, OutboxKit.FakeServer.NewId);

            Assert.Null(kit.Editor.Dish.PickedHandle);
            Assert.Null(kit.Editor.Box.PickedHandle);
            Assert.Equal(SentPhoto, kit.Editor.Dish.Current);
            Assert.Equal(SentPhoto, kit.Editor.Box.Current);
            Assert.Equal(
                new[]
                {
                    PhotoPaths.Upload(7, PhotoKind.Dish),
                    PhotoPaths.Upload(OutboxKit.FakeServer.NewId, PhotoKind.Box),
                },
                kit.Files.Uploaded);
            Assert.Null(page.PhotoText);
        }
        finally
        {
            slow.TrySetResult(kit.Files.Answer);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RetryPhotosAsync_AnotherDraftOpened_DropsTheOldAnswer(bool succeeds)
    {
        await using var fixture = await Fixture.CreateAsync();
        var (kit, page) = fixture;
        Load(kit, 7);
        kit.Editor.Dish.Pick("old-dish", "blob:old-dish", 800, 600);
        kit.Editor.Box.Pick("old-box", "blob:old-box", 800, 600);
        kit.Files.Slow = new TaskCompletionSource<string>();
        if (!succeeds)
        {
            kit.Files.Answer = "500\t";
        }
        var retry = page.Retry();
        await OutboxKit.WaitFor(() => kit.Files.Uploaded.Count == 1);
        var slow = kit.Files.Slow;

        try
        {
            Load(kit, 8);
            kit.Editor.Dish.Pick("new-dish", "blob:new-dish", 800, 600);
            kit.Editor.Box.Pick("new-box", "blob:new-box", 800, 600);
            ReleaseUpload(kit, slow);
            await retry;
            await NoRefresh(kit, 8);

            Assert.Equal("new-dish", kit.Editor.Dish.PickedHandle);
            Assert.Equal("new-box", kit.Editor.Box.PickedHandle);
            Assert.Equal(PhotoPaths.Upload(7, PhotoKind.Dish), Assert.Single(kit.Files.Uploaded));
            Assert.Empty(kit.Server.ProductPhotoPaths);
            Assert.Null(page.PhotoText);
        }
        finally
        {
            slow.TrySetResult(kit.Files.Answer);
        }
    }

    [Fact]
    public async Task RetryPhotosAsync_CurrentFailure_KeepsThePickShowsTheMessageAndRefreshes()
    {
        await using var fixture = await Fixture.CreateAsync();
        var (kit, page) = fixture;
        Load(kit, 7);
        kit.Editor.Dish.Pick("dish", "blob:dish", 800, 600);
        kit.Files.Answer = "500\t";
        kit.Files.Slow = new TaskCompletionSource<string>();
        var retry = page.Retry();
        await OutboxKit.WaitFor(() => kit.Files.Uploaded.Count == 1);
        var slow = kit.Files.Slow;

        try
        {
            ReleaseUpload(kit, slow);
            await retry;
            await Refreshed(kit, 7);

            Assert.Equal("dish", kit.Editor.Dish.PickedHandle);
            Assert.Equal(new EnglishWords()["PhotoNotSent"].Value, page.PhotoText);
            Assert.Single(kit.Files.Uploaded);
        }
        finally
        {
            slow.TrySetResult(kit.Files.Answer);
        }
    }

    [Fact]
    public async Task RetryPhotosAsync_ProductPhotoSameDraftGetsANewId_TakesThePhotoAndRefreshesTheNewId()
    {
        await using var fixture = await Fixture.CreateAsync();
        var (kit, page) = fixture;
        LoadProduct(kit, 7);
        kit.Server.HeldProductPhoto = new TaskCompletionSource<HttpResponseMessage>();
        var retry = page.Retry();
        await OutboxKit.WaitFor(() => kit.Server.ProductPhotoPaths.Count == 1);
        var slow = kit.Server.HeldProductPhoto;

        try
        {
            kit.Editor.Saved(RecipeKit.Details(OutboxKit.FakeServer.NewId));
            slow.SetResult(ProductAnswer(HttpStatusCode.OK));
            await retry;
            await Refreshed(kit, OutboxKit.FakeServer.NewId);

            Assert.Equal(SentPhoto, kit.Editor.Box.Current);
            Assert.Equal(PhotoPaths.BoxFromProduct(7), Assert.Single(kit.Server.ProductPhotoPaths));
            Assert.Null(page.PhotoText);
        }
        finally
        {
            slow.TrySetResult(ProductAnswer(HttpStatusCode.OK));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RetryPhotosAsync_ProductPhotoAnotherDraftOpened_DropsTheOldAnswer(bool succeeds)
    {
        await using var fixture = await Fixture.CreateAsync();
        var (kit, page) = fixture;
        LoadProduct(kit, 7);
        kit.Server.HeldProductPhoto = new TaskCompletionSource<HttpResponseMessage>();
        var retry = page.Retry();
        await OutboxKit.WaitFor(() => kit.Server.ProductPhotoPaths.Count == 1);
        var slow = kit.Server.HeldProductPhoto;

        try
        {
            Load(kit, 8);
            kit.Editor.Box.Pick("new-box", "blob:new-box", 800, 600);
            slow.SetResult(ProductAnswer(succeeds ? HttpStatusCode.OK : HttpStatusCode.TooManyRequests));
            await retry;
            await NoRefresh(kit, 8);

            Assert.Equal("new-box", kit.Editor.Box.PickedHandle);
            Assert.Null(kit.Editor.Box.Current);
            Assert.Equal(PhotoPaths.BoxFromProduct(7), Assert.Single(kit.Server.ProductPhotoPaths));
            Assert.Null(page.PhotoText);
        }
        finally
        {
            slow.TrySetResult(ProductAnswer(HttpStatusCode.OK));
        }
    }

    [Fact]
    public async Task RetryPhotosAsync_ProductPhotoCurrentLimit_ShowsTheMessageAndRefreshes()
    {
        await using var fixture = await Fixture.CreateAsync();
        var (kit, page) = fixture;
        LoadProduct(kit, 7);
        kit.Server.HeldProductPhoto = new TaskCompletionSource<HttpResponseMessage>();
        var retry = page.Retry();
        await OutboxKit.WaitFor(() => kit.Server.ProductPhotoPaths.Count == 1);
        var slow = kit.Server.HeldProductPhoto;

        try
        {
            slow.SetResult(ProductAnswer(HttpStatusCode.TooManyRequests));
            await retry;
            await Refreshed(kit, 7);

            Assert.Null(kit.Editor.Box.Current);
            Assert.Equal(new EnglishWords()["PhotoTooMany"].Value, page.PhotoText);
        }
        finally
        {
            slow.TrySetResult(ProductAnswer(HttpStatusCode.OK));
        }
    }

    private static void Load(OutboxKit kit, int id)
    {
        kit.Editor.Load(RecipeKit.Details(id));
        kit.Editor.Draft!.Name = "Soup";
    }

    private static void LoadProduct(OutboxKit kit, int id)
    {
        Load(kit, id);
        kit.Editor.Draft!.Source = SourceKind.Product;
        kit.Editor.Draft.SourceBarcode = "123456";
        kit.Editor.Draft.BoxPhotoFromProduct = true;
    }

    private static void ReleaseUpload(OutboxKit kit, TaskCompletionSource<string> slow)
    {
        kit.Files.Slow = null;
        slow.SetResult(kit.Files.Answer);
    }

    private static HttpResponseMessage ProductAnswer(HttpStatusCode status) =>
        new(status)
        {
            Content = status == HttpStatusCode.OK ? JsonContent.Create(SentPhoto, RSipeJsonContext.Default.PhotoInfo) : null,
        };

    private static Task Refreshed(OutboxKit kit, int id) =>
        OutboxKit.WaitFor(() => kit.Server.HasRead(RecipePaths.Recipe(id)));

    private static async Task NoRefresh(OutboxKit kit, int id)
    {
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.False(kit.Server.HasRead(RecipePaths.Recipe(id)));
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly ServiceProvider _services;
        private readonly HtmlRenderer _renderer;

        private Fixture(OutboxKit kit, TestPage page, ServiceProvider services, HtmlRenderer renderer)
        {
            Kit = kit;
            Page = page;
            _services = services;
            _renderer = renderer;
        }

        public OutboxKit Kit { get; }

        public TestPage Page { get; }

        public void Deconstruct(out OutboxKit kit, out TestPage page)
        {
            kit = Kit;
            page = Page;
        }

        public static async Task<Fixture> CreateAsync()
        {
            var kit = new OutboxKit();
            var holder = new PageHolder();
            var services = new ServiceCollection()
                .AddSingleton(kit.Editor)
                .AddSingleton(kit.Recipes)
                .AddSingleton(kit.Copies)
                .AddSingleton(kit.Products)
                .AddSingleton(new StartTimeStore(kit.Storage))
                .AddSingleton<IStringLocalizer<Strings>>(new EnglishWords())
                .AddSingleton<NavigationManager>(new FakeNavigation([], ""))
                .AddSingleton(kit.Account)
                .AddSingleton<ApiStatus>(kit.Status)
                .AddSingleton(kit.Store)
                .AddSingleton(kit.Outbox)
                .AddSingleton(kit.Photos)
                .AddSingleton<IPhotoFiles>(kit.Files)
                .AddSingleton(kit.GuestRules)
                .AddSingleton(holder)
                .BuildServiceProvider();
            var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);
            holder.Dispatcher = renderer.Dispatcher;
            await renderer.Dispatcher.InvokeAsync(() => renderer.RenderComponentAsync<TestPage>());
            return new Fixture(kit, holder.Page!, services, renderer);
        }

        public async ValueTask DisposeAsync()
        {
            await _renderer.DisposeAsync();
            _services.Dispose();
            Kit.Outbox.Dispose();
        }
    }

    public sealed class PageHolder
    {
        public TestPage? Page { get; set; }

        public Dispatcher Dispatcher { get; set; } = default!;
    }

    public sealed class TestPage : EditorPage
    {
        [Inject]
        public PageHolder Holder { get; set; } = default!;

        public string? PhotoText => PhotoMessage;

        public Task<bool> Save() => Holder.Dispatcher.InvokeAsync(() => SaveAsync(toPublish: false));

        public Task Retry() => Holder.Dispatcher.InvokeAsync(() => RetryPhotosAsync());

        protected override bool ShowsField(string field) => false;

        protected override void OnInitialized() => Holder.Page = this;

        protected override void OnParametersSet()
        {
        }

        protected override Task OnAfterRenderAsync(bool firstRender) => Task.CompletedTask;

        public override void Dispose()
        {
        }
    }
}
