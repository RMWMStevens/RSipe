using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.Client.Services;
using RSipe.Lib;
using RSipe.Lib.Food;
using RSipe.Lib.Swaps;

namespace RSipe.App.Tests;

/// <summary>
/// The client's copy of the catalogue's swaps (loaded once, a failure noted once) and the two ways a recipe shows without
/// swaps in <see cref="FoodRulesStore"/>: the pick of the original, and cooking mode's "Show original".
/// </summary>
public sealed class SwapStoreTests
{
    [Fact]
    public async Task EnsureLoadedAsync_LoadsOnce_AndRaisesChanged()
    {
        var handler = new Handler(HttpStatusCode.OK);
        var store = new SwapStore();
        var changed = 0;
        store.Changed += () => changed++;

        await store.EnsureLoadedAsync(Api(handler));
        await store.EnsureLoadedAsync(Api(handler));

        Assert.True(store.Loaded);
        Assert.False(store.LoadFailed);
        Assert.Empty(store.Swaps);
        Assert.Equal((1, 1), (handler.Calls, changed));
    }

    [Fact]
    public async Task EnsureLoadedAsync_AFailure_SetsLoadFailedOnce_AndTheNextCallTriesAgain()
    {
        var handler = new Handler(HttpStatusCode.InternalServerError);
        var store = new SwapStore();
        var changed = 0;
        store.Changed += () => changed++;

        await store.EnsureLoadedAsync(Api(handler));
        await store.EnsureLoadedAsync(Api(handler));

        Assert.True(store.LoadFailed);
        Assert.False(store.Loaded);
        Assert.Equal((2, 1), (handler.Calls, changed));

        handler.Status = HttpStatusCode.OK;
        await store.EnsureLoadedAsync(Api(handler));

        Assert.True(store.Loaded);
        Assert.False(store.LoadFailed);
        Assert.Equal(2, changed);
    }

    [Fact]
    public async Task EnsureLoadedAsync_ASignedOutAnswer_IsNoFailure()
    {
        var store = new SwapStore();

        await store.EnsureLoadedAsync(Api(new Handler(HttpStatusCode.Unauthorized)));

        Assert.False(store.LoadFailed);
        Assert.False(store.Loaded);
    }

    [Fact]
    public async Task Set_ClearsALoadFailure_AndRaisesChanged()
    {
        var store = new SwapStore();
        await store.EnsureLoadedAsync(Api(new Handler(HttpStatusCode.InternalServerError)));
        var changed = 0;
        store.Changed += () => changed++;

        store.Set([]);

        Assert.True(store.Loaded);
        Assert.False(store.LoadFailed);
        Assert.Equal(1, changed);
    }

    [Fact]
    public void SwapsTurnedOff_IsApartFromThePickOfTheOriginal_AndIsOffForEither()
    {
        var food = new FoodRulesStore();

        food.TurnSwapsOff(7);
        Assert.True(food.SwapsTurnedOff(7));
        Assert.False(food.PickedOriginal(7));
        Assert.True(SwapView.IsOff(7, food));
        Assert.False(SwapView.IsOff(8, food));

        food.TurnSwapsOn(7);
        food.PickOriginal(7);
        Assert.False(food.SwapsTurnedOff(7));
        Assert.True(SwapView.IsOff(7, food));
    }

    [Fact]
    public void SwapsTurnedOff_GoesWhenTheRulesAreSetOrForgotten()
    {
        var food = new FoodRulesStore();
        food.TurnSwapsOff(7);

        food.Set(CheckedFoodRules.None);
        Assert.False(food.SwapsTurnedOff(7));

        food.TurnSwapsOff(7);
        food.Forget();
        Assert.False(food.SwapsTurnedOff(7));
    }

    private static SwapApi Api(Handler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://localhost") }, NullLogger<SwapApi>.Instance, Support.RecipeKit.Status(), Support.RecipeKit.Kept());

    private sealed class Handler(HttpStatusCode status) : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; } = status;

        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(Status == HttpStatusCode.OK
                ? new HttpResponseMessage(Status) { Content = JsonContent.Create(Array.Empty<CatalogueSwap>(), RSipeJsonContext.Default.CatalogueSwapArray) }
                : new HttpResponseMessage(Status));
        }
    }
}
